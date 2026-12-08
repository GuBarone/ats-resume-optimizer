using System.Text;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;
using AtsResumeOptimizer.Api.Rag;
using AtsResumeOptimizer.Api.Tools;

namespace AtsResumeOptimizer.Api.Agents;

/// <summary>
/// AG-00 — Orquestrador Central (Blackboard State Machine em ASP.NET Core 8):
/// Coordena `AG-01/TL-01` -> `AG-02/TL-02` -> `AG-03/TL-03` (1:N) -> `AG-04/TL-04` -> `AG-05/TL-05`.
/// </summary>
public sealed class OrchestratorAgent
{
    private static readonly string[] ForbiddenObjectiveCliches =
    [
        "crescer profissionalmente",
        "contribuir para o sucesso da empresa",
        "buscar novos desafios",
        "em busca de uma oportunidade",
        "me desenvolver profissionalmente",
        "agregar valor à empresa"
    ];

    private readonly SpecLoader _specLoader;
    private readonly DocumentParser _parser;
    private readonly JobAggregator _jobAggregator;
    private readonly RagMatcherAgent _matcher;
    private readonly DocxValidator _docxValidator;
    private readonly TempVaultStore _vault;
    private readonly int _maxTokenBudget;
    private readonly int _objectiveMaxLines;
    private readonly bool _forbidObjectiveCliches;

    public OrchestratorAgent(
        SpecLoader specLoader,
        DocumentParser parser,
        JobAggregator jobAggregator,
        HybridRagRetriever retriever,
        RagMatcherAgent matcher,
        DocxValidator docxValidator,
        TempVaultStore vault)
    {
        _specLoader = specLoader;
        _parser = parser;
        _jobAggregator = jobAggregator;
        _matcher = matcher;
        _docxValidator = docxValidator;
        _vault = vault;

        var orchSpec = specLoader.LoadAgentSpec("00_orquestrador.md");
        _maxTokenBudget = SpecLoader.GetInt(orchSpec, "max_token_budget", 12000);

        var writerSpec = specLoader.LoadAgentSpec("04_redator_ats.md");
        _objectiveMaxLines = SpecLoader.GetInt(writerSpec, "objective_max_lines", 3);
        _forbidObjectiveCliches = SpecLoader.GetBool(writerSpec, "forbid_objective_cliches", true);

        retriever.IngestGlobalKnowledgeBase();
    }

    public async Task<Dictionary<string, object>> ExecuteBatch1NAsync(OptimizeBatchRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TargetRole))
            throw new ArgumentException("Cargo alvo (target_role) é obrigatório e nunca deve ser deduzido.");

        var traceId = Guid.NewGuid().ToString();
        var sessionId = string.IsNullOrWhiteSpace(req.SessionId) ? Guid.NewGuid().ToString() : req.SessionId.Trim();

        // Ramo A: TL-01 + AG-01 (Extração integral, LGPD e Anti-Injection)
        var sanitized = _parser.ParseRawOrFile(null, req.RawResumeText);
        var profile = _parser.ExtractCandidateProfile(sanitized, req.CareerVaultProjects);

        // Ramo B: TL-02 + AG-02 (Coleta, filtro 30 dias, dedup e sanitização)
        var (jobList, jobWarnings) = _jobAggregator.Aggregate(req.TargetRole, req.ExternalJobs);
        var allWarnings = new List<string>(sanitized.Warnings);
        allWarnings.AddRange(jobWarnings);

        // AG-03 + TL-03 (RAG Híbrido 1:N)
        var matches = _matcher.MatchManyJobs(traceId, sessionId, profile, jobList.Jobs);
        var artifacts = new List<ValidatedDocxArtifact>();
        var plans = new List<AdaptationPlan>();

        foreach (var (envelope, plan) in matches)
        {
            plans.Add(plan);
            allWarnings.AddRange(plan.RealGaps);
            if (envelope.Status != EnvelopeStatus.Ok) continue;

            // AG-04 + TL-04 (Redação linear ATS com [OBJ-01] + Exportação e validação 1 página)
            var md = BuildLinearAtsMarkdown(profile, plan);
            var nota = $"Palavras-chave incorporadas para {plan.CargoAlvo}: {string.Join(", ", plan.IncorporatedKeywords.Take(5))}.";
            var slug = SecurityGuard.SanitizeFilenameComponent($"{plan.CargoAlvo}_{plan.JobId}");
            var targetPath = Path.Combine(_specLoader.RepoRoot, "output", $"Curriculo_ATS_{slug}.docx");

            var validation = await _docxValidator.ExportAndValidateSinglePageAsync(
                candidate: profile,
                targetRole: plan.CargoAlvo,
                markdownBody: md,
                outputPath: targetPath);

            artifacts.Add(new ValidatedDocxArtifact(
                JobId: plan.JobId,
                CargoAlvo: plan.CargoAlvo,
                CurriculoMarkdownAts: md,
                NotaEstrategicaKeywords: nota,
                KeywordsIncorporadas: plan.IncorporatedKeywords,
                MissingKeywords: plan.MissingKeywords,
                ScoreAderenciaEstimado: (int)Math.Round(plan.MatchScore),
                DocxPath: validation.DocxPath,
                CompactionProfileUsed: validation.CompactionProfileUsed,
                RetryCount: 0,
                PdfProof: validation.PdfProof
            ));
        }

        // AG-05 + TL-05 (Cofre Temporário com TTL <= 72h)
        var downloadKit = _vault.StoreKit(sessionId, profile, artifacts, req.TtlHours);

        return new Dictionary<string, object>
        {
            ["trace_id"] = traceId,
            ["session_id"] = sessionId,
            ["status"] = EnvelopeStatus.Ok,
            ["target_role"] = req.TargetRole,
            ["total_jobs_collected"] = jobList.Jobs.Count,
            ["jobs_passed_prefilter"] = matches.Count(m => m.Envelope.Status == EnvelopeStatus.Ok),
            ["jobs_exported"] = artifacts.Count,
            ["token_budget"] = new Dictionary<string, int>
            {
                ["max_budget_tokens"] = _maxTokenBudget,
                ["total_prompt_tokens"] = 0,
                ["total_completion_tokens"] = 0,
                ["total_tokens_spent"] = 0
            },
            ["plans"] = plans,
            ["download_kit"] = downloadKit,
            ["warnings"] = allWarnings
        };
    }

    /// <summary>
    /// [OBJ-01] Objetivo Orientado a Metas: título exato da vaga em negrito seguido de 1 frase objetiva
    /// (máx. 2–3 linhas) declarando metas técnicas e impacto de negócio, sem clichês e sem repetir a lista de ferramentas.
    /// </summary>
    public static string BuildGoalOrientedObjective(string targetRole, AdaptationPlan plan)
    {
        var role = targetRole.Trim();
        var focus = plan.SelectedVaultProjects.Count > 0
            ? "elevar confiabilidade arquitetural, performance de serviços críticos e previsibilidade nas entregas de produto"
            : "entregar soluções escaláveis com alta confiabilidade técnica, eficiência operacional e impacto mensurável no negócio";

        return $"**{role}** — Foco em {focus}, alinhando decisões de engenharia às prioridades estratégicas da área.";
    }

    public static (bool IsValid, List<string> Violations) ValidateObjectiveRule(
        string objectiveLine,
        string targetRole,
        IReadOnlyCollection<string> summarySkills,
        int maxLines = 3,
        bool forbidCliches = true)
    {
        var violations = new List<string>();
        var trimmed = (objectiveLine ?? string.Empty).Trim();
        var expectedBoldPrefix = $"**{targetRole.Trim()}**";

        if (!trimmed.StartsWith(expectedBoldPrefix, StringComparison.Ordinal))
            violations.Add("OBJ-01: A seção OBJETIVO deve abrir com o título exato da vaga em negrito (**Cargo Alvo**).");

        var rest = trimmed.Length > expectedBoldPrefix.Length
            ? trimmed[expectedBoldPrefix.Length..].TrimStart(' ', '—', '-', ':', '.')
            : string.Empty;

        if (string.IsNullOrWhiteSpace(rest))
            violations.Add("OBJ-01: Falta a frase objetiva declarando metas técnicas e de impacto de negócio após o cargo.");

        // Estima máximo de ~95 caracteres por linha em A4 10.5-11pt
        var maxChars = Math.Max(1, maxLines) * 95;
        if (trimmed.Length > maxChars)
            violations.Add($"OBJ-01: Texto do objetivo excede o limite estimado de {maxLines} linhas ({trimmed.Length} chars).");

        if (forbidCliches)
        {
            var lower = trimmed.ToLowerInvariant();
            foreach (var cliche in ForbiddenObjectiveCliches)
            {
                if (lower.Contains(cliche, StringComparison.Ordinal))
                    violations.Add($"OBJ-01: Clichê genérico proibido detectado ('{cliche}').");
            }
        }

        if (summarySkills.Count >= 3)
        {
            var lower = trimmed.ToLowerInvariant();
            var repeatedAll = summarySkills.All(s => lower.Contains(s.ToLowerInvariant(), StringComparison.Ordinal));
            if (repeatedAll)
                violations.Add("OBJ-01: O objetivo não deve repetir integralmente a lista de ferramentas do Resumo de Qualificações.");
        }

        return (violations.Count == 0, violations);
    }

    private string BuildLinearAtsMarkdown(CandidateProfile profile, AdaptationPlan plan)
    {
        var sb = new StringBuilder();
        var skills = profile.HardSkills.Concat(plan.IncorporatedKeywords).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var summarySkills = skills.Take(5).ToList();
        var objectiveLine = BuildGoalOrientedObjective(plan.CargoAlvo, plan);

        var (objValid, objViolations) = ValidateObjectiveRule(
            objectiveLine,
            plan.CargoAlvo,
            summarySkills,
            _objectiveMaxLines,
            _forbidObjectiveCliches);

        if (!objValid)
            throw new InvalidOperationException($"Violação de [OBJ-01]: {string.Join("; ", objViolations)}");

        sb.AppendLine("## OBJETIVO");
        sb.AppendLine(objectiveLine);
        sb.AppendLine();
        sb.AppendLine("## Resumo de Qualificações");
        sb.AppendLine($"Profissional com forte atuação em {string.Join(", ", summarySkills)} orientada a resultados para {plan.CargoAlvo}.");
        sb.AppendLine();
        sb.AppendLine("## Competências Técnicas");
        sb.AppendLine($"- {string.Join(", ", skills)}");
        sb.AppendLine();

        if (plan.SelectedVaultProjects.Count > 0)
        {
            sb.AppendLine("## Projetos Relevantes (Career Vault)");
            foreach (var p in plan.SelectedVaultProjects)
                sb.AppendLine($"- Desenvolveu {p.Titulo} ({p.Justification})");
            sb.AppendLine();
        }

        sb.AppendLine("## Experiência Profissional");
        foreach (var exp in profile.Experiencias)
        {
            sb.AppendLine($"### {exp.Cargo} | {exp.Empresa} ({exp.Periodo})");
            foreach (var c in exp.Conquistas)
                sb.AppendLine($"- Implementou e otimizou: {c}");
        }

        return sb.ToString();
    }
}
