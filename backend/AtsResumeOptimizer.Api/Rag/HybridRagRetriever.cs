using System.Collections.Concurrent;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AtsResumeOptimizer.Api.Config;

namespace AtsResumeOptimizer.Api.Rag;

public sealed record RagChunk(
    string ChunkId,
    string Index,
    string Content,
    string? SessionId,
    Dictionary<string, string> Metadata,
    double Score = 0.0
);

/// <summary>
/// TL-03 (`rag_retriever`) sobre Redis Stack (RediSearch + Vector Similarity):
/// - [RAG-01] Exige `@session_id:{session_id}` em toda operação de `idx:session_vault` (lança SecurityException se vazio).
/// - [RAG-02] Busca híbrida (Cosseno + BM25) via Reciprocal Rank Fusion (RRF) usando `hybrid_alpha` e `rrf_k` da spec.
/// - [RAG-03] Gravação com `EX` atômico (TTL <= 72h) na mesma transação Redis.
/// </summary>
public sealed class HybridRagRetriever
{
    private static readonly Regex TokenRegex = new(@"[a-zA-Z0-9\.\+#\-_]{2,}", RegexOptions.Compiled);
    private static readonly Regex ValidSessionRegex = new(@"^[A-Za-z0-9\-_]{1,128}$", RegexOptions.Compiled);

    private readonly SpecLoader _specLoader;
    private readonly RedisStackClient? _redis;
    private readonly double _hybridAlpha;
    private readonly int _rrfK;
    private readonly int _topKGlobal;
    private readonly int _topKSession;
    private readonly int _defaultTtlSeconds;
    private readonly int _maxTtlSeconds;
    private readonly int _vectorDim;

    private readonly ConcurrentDictionary<string, (RagChunk Chunk, double[] Embedding)> _globalStore = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, (RagChunk Chunk, double[] Embedding, DateTimeOffset ExpiresAt)>> _sessionStore = new();

    public double MinMatchScore { get; }

    public HybridRagRetriever(SpecLoader specLoader, RedisStackClient? redis = null, int vectorDim = 128)
    {
        _specLoader = specLoader;
        _redis = redis;
        _vectorDim = vectorDim;

        var spec = specLoader.LoadToolSpec("tool_rag_retriever.md");
        _hybridAlpha = SpecLoader.GetDouble(spec, "hybrid_alpha", 0.6);
        _rrfK = SpecLoader.GetInt(spec, "rrf_k", 60);
        _topKGlobal = SpecLoader.GetInt(spec, "top_k_global", 3);
        _topKSession = SpecLoader.GetInt(spec, "top_k_session", 3);
        MinMatchScore = SpecLoader.GetDouble(spec, "min_match_score", 45.0);
        _maxTtlSeconds = SpecLoader.GetInt(spec, "max_ttl_hours", 72) * 3600;
        _defaultTtlSeconds = Math.Min(SpecLoader.GetInt(spec, "session_ttl_hours", 24) * 3600, _maxTtlSeconds);
    }

    public int IngestGlobalKnowledgeBase()
    {
        if (!Directory.Exists(_specLoader.KnowledgeBaseDir)) return 0;
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(_specLoader.KnowledgeBaseDir, "*.md", SearchOption.AllDirectories).OrderBy(p => p))
        {
            var raw = File.ReadAllText(file, Encoding.UTF8);
            Dictionary<string, object?> meta;
            try { meta = SpecLoader.ParseFrontmatter(file); }
            catch { meta = []; }

            var docId = meta.TryGetValue("doc_id", out var d) && d is not null ? d.ToString()! : Path.GetFileNameWithoutExtension(file);
            var category = meta.TryGetValue("category", out var c) && c is not null ? c.ToString()! : Path.GetFileName(Path.GetDirectoryName(file) ?? "general");

            UpsertGlobalChunk(new RagChunk(
                ChunkId: docId,
                Index: "idx:global_ats",
                Content: raw,
                SessionId: null,
                Metadata: new Dictionary<string, string> { ["doc_id"] = docId, ["category"] = category }
            ));
            count++;
        }
        return count;
    }

    public void UpsertGlobalChunk(RagChunk chunk)
    {
        var emb = ComputeEmbedding(chunk.Content, _vectorDim);
        _globalStore[chunk.ChunkId] = (chunk, emb);
        _redis?.SetWithTtl($"global_ats:{chunk.ChunkId}", chunk.Content, _maxTtlSeconds);
    }

    public int UpsertSessionChunk(string? sessionId, RagChunk chunk, int? ttlHours = null)
    {
        var sid = ValidateSessionId(sessionId);
        var ttlSeconds = ValidateTtlSeconds(ttlHours);
        var scoped = chunk with { SessionId = sid, Index = "idx:session_vault" };
        var emb = ComputeEmbedding(scoped.Content, _vectorDim);

        var bucket = _sessionStore.GetOrAdd(sid, _ => new());
        bucket[scoped.ChunkId] = (scoped, emb, DateTimeOffset.UtcNow.AddSeconds(ttlSeconds));

        _redis?.HSetWithAtomicTtl(
            $"session_vault:{sid}:{scoped.ChunkId}",
            new Dictionary<string, string>
            {
                ["session_id"] = sid,
                ["chunk_id"] = scoped.ChunkId,
                ["content"] = scoped.Content
            },
            ttlSeconds);

        return ttlSeconds;
    }

    public List<RagChunk> SearchGlobal(string query, int? topK = null)
        => HybridRank(query, _globalStore.Values.ToList(), topK ?? _topKGlobal);

    public List<RagChunk> SearchSession(string? sessionId, string query, int? topK = null)
    {
        var sid = ValidateSessionId(sessionId);
        if (!_sessionStore.TryGetValue(sid, out var bucket)) return [];

        var now = DateTimeOffset.UtcNow;
        var active = bucket.Values
            .Where(x => x.ExpiresAt > now && string.Equals(x.Chunk.SessionId, sid, StringComparison.Ordinal))
            .Select(x => (x.Chunk, x.Embedding))
            .ToList();

        return HybridRank(query, active, topK ?? _topKSession);
    }

    public double ComputeMatchScore(string candidateText, string jobText)
    {
        var cEmb = ComputeEmbedding(candidateText, _vectorDim);
        var jEmb = ComputeEmbedding(jobText, _vectorDim);
        var cos = CosineSimilarity(cEmb, jEmb);

        var cTokens = Tokenize(candidateText).ToHashSet();
        var jTokens = Tokenize(jobText).ToHashSet();
        var overlap = jTokens.Count == 0 ? 0.0 : (double)cTokens.Intersect(jTokens).Count() / jTokens.Count;

        var combined = (_hybridAlpha * cos) + ((1.0 - _hybridAlpha) * overlap);
        return Math.Round(Math.Min(100.0, combined * 100.0), 2);
    }

    private string ValidateSessionId(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            throw new SecurityException("RAG-01: session_id obrigatório e não vazio para acessar idx:session_vault.");
        var cleaned = sessionId.Trim();
        if (!ValidSessionRegex.IsMatch(cleaned))
            throw new SecurityException("RAG-01: session_id contém caracteres inválidos.");
        return cleaned;
    }

    private int ValidateTtlSeconds(int? ttlHours)
    {
        if (ttlHours is null) return _defaultTtlSeconds;
        var sec = ttlHours.Value * 3600;
        if (sec <= 0 || sec > _maxTtlSeconds)
            throw new SecurityException($"SEC-03/RAG-03: TTL deve estar entre 1h e {_maxTtlSeconds / 3600}h.");
        return sec;
    }

    private List<RagChunk> HybridRank(string query, List<(RagChunk Chunk, double[] Embedding)> candidates, int topK)
    {
        if (candidates.Count == 0) return [];

        var qEmb = ComputeEmbedding(query, _vectorDim);
        var qTokens = Tokenize(query);
        var docTokensList = candidates.Select(c => Tokenize(c.Chunk.Content)).ToList();
        var avgLen = docTokensList.Average(t => t.Count);

        var vecOrder = candidates
            .Select((c, idx) => (Score: CosineSimilarity(qEmb, c.Embedding), Idx: idx))
            .OrderByDescending(x => x.Score)
            .Select((x, rank) => (x.Idx, Rank: rank + 1))
            .ToDictionary(x => x.Idx, x => x.Rank);

        var bm25Order = docTokensList
            .Select((tokens, idx) => (Score: Bm25Score(qTokens, tokens, avgLen), Idx: idx))
            .OrderByDescending(x => x.Score)
            .Select((x, rank) => (x.Idx, Rank: rank + 1))
            .ToDictionary(x => x.Idx, x => x.Rank);

        var maxRrf = (_hybridAlpha / (_rrfK + 1)) + ((1.0 - _hybridAlpha) / (_rrfK + 1));

        return candidates
            .Select((c, idx) =>
            {
                var rrf = (_hybridAlpha / (_rrfK + vecOrder[idx])) + ((1.0 - _hybridAlpha) / (_rrfK + bm25Order[idx]));
                var norm = maxRrf > 0 ? Math.Min(1.0, Math.Round(rrf / maxRrf, 4)) : 0.0;
                return c.Chunk with { Score = norm };
            })
            .OrderByDescending(c => c.Score)
            .Take(topK)
            .ToList();
    }

    private static List<string> Tokenize(string text)
        => TokenRegex.Matches(text.ToLowerInvariant()).Select(m => m.Value).ToList();

    private static double[] ComputeEmbedding(string text, int dim)
    {
        var vec = new double[dim];
        var tokens = Tokenize(text);
        if (tokens.Count == 0) return vec;

        foreach (var tok in tokens)
        {
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(tok));
            var idx = (int)(BitConverter.ToUInt32(digest, 0) % (uint)dim);
            var sign = (digest[4] & 1) == 0 ? 1.0 : -1.0;
            vec[idx] += sign;
        }
        var norm = Math.Sqrt(vec.Sum(v => v * v));
        if (norm > 0)
        {
            for (var i = 0; i < dim; i++) vec[i] /= norm;
        }
        return vec;
    }

    private static double CosineSimilarity(double[] a, double[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return Math.Clamp(sum, 0.0, 1.0);
    }

    private static double Bm25Score(List<string> queryTokens, List<string> docTokens, double avgLen, double k1 = 1.5, double b = 0.75)
    {
        if (queryTokens.Count == 0 || docTokens.Count == 0) return 0.0;
        var tf = docTokens.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        var dl = docTokens.Count;
        double score = 0.0;
        foreach (var q in queryTokens.Distinct())
        {
            if (tf.TryGetValue(q, out var freq) && freq > 0)
            {
                var denom = freq + k1 * (1.0 - b + b * (dl / Math.Max(avgLen, 1.0)));
                score += (freq * (k1 + 1.0)) / denom;
            }
        }
        return score;
    }
}
