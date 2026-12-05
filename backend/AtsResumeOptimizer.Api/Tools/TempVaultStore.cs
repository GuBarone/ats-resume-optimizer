using System.Collections.Concurrent;
using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;
using AtsResumeOptimizer.Api.Rag;

namespace AtsResumeOptimizer.Api.Tools;

public sealed record StoredVaultRecord(
    [property: JsonPropertyName("session_id")] string SessionId,
    [property: JsonPropertyName("job_id")] string JobId,
    [property: JsonPropertyName("docx_path")] string DocxPath,
    [property: JsonPropertyName("artifact")] ValidatedDocxArtifact Artifact,
    [property: JsonPropertyName("autofill_payload")] Dictionary<string, object> AutofillPayload,
    [property: JsonPropertyName("expires_at")] string ExpiresAt
);

/// <summary>
/// TL-05 (`temp_vault`) & AG-05 (`Cofre Temporário & Envio`):
/// - [SEC-03] Expiração automática obrigatória entre `1h` e `72h` (lida de `specs/tools/tool_temp_vault.md`).
/// - Isolamento estrito por `session_id` na leitura/download.
/// - Payload de candidatura assistida com `human_in_the_loop_required: true`.
/// </summary>
public sealed class TempVaultStore
{
    private readonly int _defaultTtlHours;
    private readonly int _maxTtlHours;
    private readonly int _presignedExpiryMinutes;
    private readonly string _baseDownloadUrl;
    private readonly RedisStackClient? _redis;
    private readonly ConcurrentDictionary<string, (StoredVaultRecord Record, DateTimeOffset ExpiresAt)> _memory = new();

    public TempVaultStore(SpecLoader specLoader, RedisStackClient? redis = null, string baseDownloadUrl = "http://localhost:5000")
    {
        var spec = specLoader.LoadToolSpec("tool_temp_vault.md");
        _defaultTtlHours = SpecLoader.GetInt(spec, "default_ttl_hours", 24);
        _maxTtlHours = SpecLoader.GetInt(spec, "max_ttl_hours", 72);
        _presignedExpiryMinutes = SpecLoader.GetInt(spec, "presigned_url_expiry_minutes", 30);
        _baseDownloadUrl = baseDownloadUrl.TrimEnd('/');
        _redis = redis;
    }

    public Dictionary<string, object> StoreKit(
        string sessionId,
        CandidateProfile candidate,
        List<ValidatedDocxArtifact> artifacts,
        int? ttlHours = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            throw new SecurityException("SEC-03/RAG-01: session_id obrigatório para gravação no TempVault.");

        var ttlH = ttlHours ?? _defaultTtlHours;
        if (ttlH < 1 || ttlH > _maxTtlHours)
            throw new ArgumentOutOfRangeException(nameof(ttlHours), $"SEC-03: TTL inválido ({ttlH}h). Permitido entre 1h e {_maxTtlHours}h.");

        var ttlSeconds = ttlH * 3600;
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddHours(ttlH);
        var presignedExp = now.AddMinutes(_presignedExpiryMinutes);
        var kitArtifacts = new List<Dictionary<string, object>>();

        foreach (var art in artifacts)
        {
            var autofill = new Dictionary<string, object>
            {
                ["nome"] = candidate.Nome,
                ["contato"] = candidate.Contato,
                ["cargo_alvo"] = art.CargoAlvo,
                ["resumo_ats"] = art.NotaEstrategicaKeywords,
                ["keywords_incorporadas"] = art.KeywordsIncorporadas,
                ["human_in_the_loop_required"] = true
            };

            var record = new StoredVaultRecord(
                SessionId: sessionId,
                JobId: art.JobId,
                DocxPath: art.DocxPath,
                Artifact: art,
                AutofillPayload: autofill,
                ExpiresAt: expiresAt.ToString("O")
            );

            var key = BuildKey(sessionId, art.JobId);
            _memory[key] = (record, expiresAt);
            _redis?.SetWithTtl(key, JsonSerializer.Serialize(record), ttlSeconds);

            kitArtifacts.Add(new Dictionary<string, object>
            {
                ["job_id"] = art.JobId,
                ["docx_download_url"] = $"{_baseDownloadUrl}/api/v1/sessions/{sessionId}/artifacts/{art.JobId}",
                ["presigned_expires_at"] = presignedExp.ToString("O"),
                ["autofill_payload"] = autofill
            });
        }

        return new Dictionary<string, object>
        {
            ["session_id"] = sessionId,
            ["ttl_hours"] = ttlH,
            ["expires_at"] = expiresAt.ToString("O"),
            ["human_in_the_loop_required"] = true,
            ["artifacts"] = kitArtifacts
        };
    }

    public StoredVaultRecord? GetArtifact(string sessionId, string jobId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            throw new SecurityException("session_id obrigatório.");

        var key = BuildKey(sessionId, jobId);
        if (_memory.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt > DateTimeOffset.UtcNow && string.Equals(entry.Record.SessionId, sessionId, StringComparison.Ordinal))
                return entry.Record;
            _memory.TryRemove(key, out _);
            return null;
        }

        var raw = _redis?.Get(key);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var parsed = JsonSerializer.Deserialize<StoredVaultRecord>(raw);
            if (parsed is not null && string.Equals(parsed.SessionId, sessionId, StringComparison.Ordinal))
                return parsed;
        }

        return null;
    }

    private static string BuildKey(string sessionId, string jobId) => $"temp_vault:{sessionId}:{jobId}";
}
