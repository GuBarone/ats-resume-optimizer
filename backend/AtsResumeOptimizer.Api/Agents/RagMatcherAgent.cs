using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;
using AtsResumeOptimizer.Api.Rag;

namespace AtsResumeOptimizer.Api.Agents;

/// <summary>
/// AG-03 (`rag_matcher`):
/// - Executa adaptação 1:N (1 perfil mestre para N vagas) com isolamento `@session_id`.
/// - Descarta vagas < `min_match_score` com status `LOW_FIT_SKIPPED`.
/// - Seleciona Top-K projetos do Career Vault via RAG Híbrido (`TL-03`).
/// - Registra requisitos ausentes estritamente como `GAP_REAL:` sem alucinação (`[SEC-04]`).
/// </summary>
public sealed class RagMatcherAgent
{
    private readonly HybridRagRetriever _retriever;
    private readonly double _minMatchScore;
    private readonly int _topKVault;
    private readonly int _topKAts;

    public RagMatcherAgent(SpecLoader specLoader, HybridRagRetriever retriever)
    {
        _retriever = retriever;
        var spec = specLoader.LoadAgentSpec("03_rag_matcher.md");
        _minMatchScore = SpecLoader.GetDouble(spec, "min_match_score", 45.0);
        _topKVault = SpecLoader.GetInt(spec, "top_k_vault_projects", 3);
        _topKAts = SpecLoader.GetInt(spec, "top_k_ats_rules", 3);
    }

    public void IndexCareerVault(string sessionId, CandidateProfile candidate)
    {
        foreach (var proj in candidate.CareerVaultProjects)
        {
            var content = $"{proj.Titulo}. {proj.Descricao}. Tecnologias: {string.Join(", ", proj.Tecnologias)}. Resultados: {string.Join(", ", proj.Resultados)}";
            _retriever.UpsertSessionChunk(
                sessionId,
                new RagChunk(
                    ChunkId: proj.ProjectId,
                    Index: "idx:session_vault",
                    Content: content,
                    SessionId: sessionId,
                    Metadata: new Dictionary<string, string>
                    {
                        ["kind"] = "vault_project",
                        ["titulo"] = proj.Titulo
                    }
                ));
        }
    }

    public List<(PipelineEnvelope<AdaptationPlan> Envelope, AdaptationPlan Plan)> MatchManyJobs(
        string traceId,
        string sessionId,
        CandidateProfile candidate,
        List<JobItem> jobs)
    {
        IndexCareerVault(sessionId, candidate);
        return jobs.Select(j => MatchSingleJob(traceId, sessionId, candidate, j)).ToList();
    }

    public (PipelineEnvelope<AdaptationPlan> Envelope, AdaptationPlan Plan) MatchSingleJob(
        string traceId,
        string sessionId,
        CandidateProfile candidate,
        JobItem job)
    {
        var candidateCorpus = string.Join(" ", [
            candidate.ResumoAtual,
            string.Join(" ", candidate.HardSkills),
            string.Join(" ", candidate.Experiencias.Select(e => $"{e.Cargo} {string.Join(" ", e.Conquistas)}")),
            string.Join(" ", candidate.CareerVaultProjects.Select(p => $"{p.Titulo} {p.Descricao} {string.Join(" ", p.Tecnologias)}"))
        ]);

        var jobCorpus = string.Join(" ", [
            job.Title,
            string.Join(" ", job.Top5KeywordsLinkedin),
            string.Join(" ", job.HardSkillsObrigatorias),
            string.Join(" ", job.HardSkillsDiferenciais),
            job.RawDescriptionSanitized
        ]);

        var candLower = candidateCorpus.ToLowerInvariant();
        var required = job.HardSkillsObrigatorias.Count > 0 ? job.HardSkillsObrigatorias : job.Top5KeywordsLinkedin;

        var incorporated = new List<string>();
        var missing = new List<string>();
        var realGaps = new List<string>();

        foreach (var req in required)
        {
            if (candLower.Contains(req.ToLowerInvariant()))
                incorporated.Add(req);
            else
            {
                missing.Add(req);
                realGaps.Add($"GAP_REAL: Vaga exige {req} (não consta no perfil mestre nem no Career Vault).");
            }
        }

        var ragScore = _retriever.ComputeMatchScore(candidateCorpus, jobCorpus);
        var skillRatio = required.Count > 0 ? ((double)incorporated.Count / required.Count) * 100.0 : ragScore;
        var matchScore = Math.Round((0.5 * ragScore) + (0.5 * skillRatio), 2);
        var passed = matchScore >= _minMatchScore;

        var atsProfile = DetectAtsProfile(job);
        var selectedProjects = new List<SelectedVaultProject>();
        var ragRefs = new List<RagContextRef>();

        if (passed)
        {
            var vaultHits = _retriever.SearchSession(sessionId, jobCorpus, _topKVault);
            foreach (var hit in vaultHits)
            {
                var titulo = hit.Metadata.TryGetValue("titulo", out var t) ? t : hit.ChunkId;
                selectedProjects.Add(new SelectedVaultProject(
                    ProjectId: hit.ChunkId,
                    Titulo: titulo,
                    RelevanceScore: hit.Score,
                    Justification: $"Selecionado via RAG híbrido para {job.Title} ({job.Company})."
                ));
                ragRefs.Add(new RagContextRef("idx:session_vault", null, hit.ChunkId, hit.Score));
            }

            var globalHits = _retriever.SearchGlobal($"{atsProfile} {job.Title}", _topKAts);
            foreach (var hit in globalHits)
                ragRefs.Add(new RagContextRef("idx:global_ats", hit.ChunkId, null, hit.Score));
        }

        var plan = new AdaptationPlan(
            JobId: job.JobId,
            CargoAlvo: job.Title,
            MatchScore: matchScore,
            PassedPrefilter: passed,
            AtsParserProfile: atsProfile,
            SelectedVaultProjects: selectedProjects,
            IncorporatedKeywords: incorporated,
            MissingKeywords: missing,
            RealGaps: realGaps,
            ActionVerbsSuggested: job.VerbosAcaoRecomendados
        );

        var envelope = new PipelineEnvelope<AdaptationPlan>(
            TraceId: traceId,
            SessionId: sessionId,
            SourceAgent: "AG-03",
            TargetAgent: "AG-04",
            Status: passed ? EnvelopeStatus.Ok : EnvelopeStatus.LowFitSkipped,
            TokenUsage: new TokenUsage(0, 0, "hybrid_rag_prefilter"),
            RagContextRefs: ragRefs,
            Warnings: realGaps,
            Payload: plan
        );

        return (envelope, plan);
    }

    private static string DetectAtsProfile(JobItem job)
    {
        var probe = $"{job.Source} {job.Url} {job.RawDescriptionSanitized}".ToLowerInvariant();
        foreach (var name in new[] { "gupy", "workday", "greenhouse", "linkedin" })
        {
            if (probe.Contains(name)) return name;
        }
        return "generic";
    }
}
