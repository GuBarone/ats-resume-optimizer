using System.Text.Json.Serialization;

namespace AtsResumeOptimizer.Api.Models;

public static class EnvelopeStatus
{
    public const string Ok = "OK";
    public const string RetryRequired = "RETRY_REQUIRED";
    public const string LowFitSkipped = "LOW_FIT_SKIPPED";
    public const string BlockedSecurity = "BLOCKED_SECURITY";
    public const string NeedsClarification = "NEEDS_CLARIFICATION";
    public const string Failed = "FAILED";
}

public sealed record TokenUsage(
    [property: JsonPropertyName("input")] int Input,
    [property: JsonPropertyName("output")] int Output,
    [property: JsonPropertyName("model_used")] string ModelUsed = "deterministic",
    [property: JsonPropertyName("fallback_triggered")] bool FallbackTriggered = false
);

public sealed record RagContextRef(
    [property: JsonPropertyName("index")] string Index,
    [property: JsonPropertyName("doc_id")] string? DocId,
    [property: JsonPropertyName("chunk_id")] string? ChunkId,
    [property: JsonPropertyName("score")] double Score
);

public sealed record ExperienceItem(
    [property: JsonPropertyName("empresa")] string Empresa,
    [property: JsonPropertyName("cargo")] string Cargo,
    [property: JsonPropertyName("periodo")] string Periodo,
    [property: JsonPropertyName("conquistas")] List<string> Conquistas
);

public sealed record EducationItem(
    [property: JsonPropertyName("instituicao")] string Instituicao,
    [property: JsonPropertyName("curso")] string Curso,
    [property: JsonPropertyName("periodo")] string Periodo
);

public sealed record CareerVaultProject(
    [property: JsonPropertyName("project_id")] string ProjectId,
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("descricao")] string Descricao,
    [property: JsonPropertyName("tecnologias")] List<string> Tecnologias,
    [property: JsonPropertyName("resultados")] List<string> Resultados
);

public sealed record CandidateProfile(
    [property: JsonPropertyName("nome")] string Nome,
    [property: JsonPropertyName("contato")] List<string> Contato,
    [property: JsonPropertyName("resumo_atual")] string ResumoAtual,
    [property: JsonPropertyName("hard_skills")] List<string> HardSkills,
    [property: JsonPropertyName("experiencias")] List<ExperienceItem> Experiencias,
    [property: JsonPropertyName("formacao")] List<EducationItem> Formacao,
    [property: JsonPropertyName("idiomas")] List<string> Idiomas,
    [property: JsonPropertyName("career_vault_projects")] List<CareerVaultProject> CareerVaultProjects,
    [property: JsonPropertyName("alertas_seguranca")] List<string> AlertasSeguranca,
    [property: JsonPropertyName("dados_suficientes")] bool DadosSuficientes,
    [property: JsonPropertyName("lgpd_sanitized")] bool LgpdSanitized
);

public sealed record JobItem(
    [property: JsonPropertyName("job_id")] string JobId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("company")] string Company,
    [property: JsonPropertyName("location")] string Location,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("published_at")] string? PublishedAt,
    [property: JsonPropertyName("age_days")] int AgeDays,
    [property: JsonPropertyName("top_5_keywords_linkedin")] List<string> Top5KeywordsLinkedin,
    [property: JsonPropertyName("hard_skills_obrigatorias")] List<string> HardSkillsObrigatorias,
    [property: JsonPropertyName("hard_skills_diferenciais")] List<string> HardSkillsDiferenciais,
    [property: JsonPropertyName("verbos_acao_recomendados")] List<string> VerbosAcaoRecomendados,
    [property: JsonPropertyName("raw_description_sanitized")] string RawDescriptionSanitized
);

public sealed record JobList(
    [property: JsonPropertyName("cargo_alvo")] string CargoAlvo,
    [property: JsonPropertyName("jobs")] List<JobItem> Jobs,
    [property: JsonPropertyName("fontes_consultadas")] List<string> FontesConsultadas,
    [property: JsonPropertyName("fallback_used")] bool FallbackUsed
);

public sealed record SelectedVaultProject(
    [property: JsonPropertyName("project_id")] string ProjectId,
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("relevance_score")] double RelevanceScore,
    [property: JsonPropertyName("justification")] string Justification
);

public sealed record AdaptationPlan(
    [property: JsonPropertyName("job_id")] string JobId,
    [property: JsonPropertyName("cargo_alvo")] string CargoAlvo,
    [property: JsonPropertyName("match_score")] double MatchScore,
    [property: JsonPropertyName("passed_prefilter")] bool PassedPrefilter,
    [property: JsonPropertyName("ats_parser_profile")] string AtsParserProfile,
    [property: JsonPropertyName("selected_vault_projects")] List<SelectedVaultProject> SelectedVaultProjects,
    [property: JsonPropertyName("incorporated_keywords")] List<string> IncorporatedKeywords,
    [property: JsonPropertyName("missing_keywords")] List<string> MissingKeywords,
    [property: JsonPropertyName("real_gaps")] List<string> RealGaps,
    [property: JsonPropertyName("action_verbs_suggested")] List<string> ActionVerbsSuggested
);

public sealed record PdfProof(
    [property: JsonPropertyName("validated")] bool Validated,
    [property: JsonPropertyName("page_count")] int PageCount,
    [property: JsonPropertyName("renderer")] string Renderer,
    [property: JsonPropertyName("verifier")] string Verifier,
    [property: JsonPropertyName("layout_linear_verified")] bool LayoutLinearVerified
);

public sealed record ValidatedDocxArtifact(
    [property: JsonPropertyName("job_id")] string JobId,
    [property: JsonPropertyName("cargo_alvo")] string CargoAlvo,
    [property: JsonPropertyName("curriculo_markdown_ats")] string CurriculoMarkdownAts,
    [property: JsonPropertyName("nota_estrategica_keywords")] string NotaEstrategicaKeywords,
    [property: JsonPropertyName("keywords_incorporadas")] List<string> KeywordsIncorporadas,
    [property: JsonPropertyName("missing_keywords")] List<string> MissingKeywords,
    [property: JsonPropertyName("score_aderencia_estimado")] int ScoreAderenciaEstimado,
    [property: JsonPropertyName("docx_path")] string DocxPath,
    [property: JsonPropertyName("compaction_profile_used")] string CompactionProfileUsed,
    [property: JsonPropertyName("retry_count")] int RetryCount,
    [property: JsonPropertyName("pdf_proof")] PdfProof PdfProof
);

public sealed record PipelineEnvelope<TPayload>(
    [property: JsonPropertyName("trace_id")] string TraceId,
    [property: JsonPropertyName("session_id")] string SessionId,
    [property: JsonPropertyName("source_agent")] string SourceAgent,
    [property: JsonPropertyName("target_agent")] string TargetAgent,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("token_usage")] TokenUsage TokenUsage,
    [property: JsonPropertyName("rag_context_refs")] List<RagContextRef> RagContextRefs,
    [property: JsonPropertyName("warnings")] List<string> Warnings,
    [property: JsonPropertyName("payload")] TPayload Payload
);

public sealed record ExternalJobInput(
    [property: JsonPropertyName("job_id")] string? JobId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("company")] string Company,
    [property: JsonPropertyName("location")] string? Location,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("url")] string? Url,
    [property: JsonPropertyName("published_at")] string? PublishedAt,
    [property: JsonPropertyName("age_days")] int? AgeDays,
    [property: JsonPropertyName("hard_skills_obrigatorias")] List<string>? HardSkillsObrigatorias,
    [property: JsonPropertyName("hard_skills_diferenciais")] List<string>? HardSkillsDiferenciais,
    [property: JsonPropertyName("description")] string? Description
);

public sealed record OptimizeBatchRequest(
    [property: JsonPropertyName("target_role")] string TargetRole,
    [property: JsonPropertyName("raw_resume_text")] string RawResumeText,
    [property: JsonPropertyName("career_vault_projects")] List<CareerVaultProject>? CareerVaultProjects = null,
    [property: JsonPropertyName("external_jobs")] List<ExternalJobInput>? ExternalJobs = null,
    [property: JsonPropertyName("session_id")] string? SessionId = null,
    [property: JsonPropertyName("ttl_hours")] int? TtlHours = null
);
