using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;

namespace AtsResumeOptimizer.Api.Tools;

/// <summary>
/// TL-02 (`job_aggregator`):
/// - [JOB-01] Descarta vagas com idade > `max_job_age_days` (30 dias, lido da spec).
/// - [JOB-02] Deduplica por URL normalizada e par (empresa, título).
/// - [JOB-03] Sanitiza descrições contra Indirect Prompt Injection (<MARKET_DATA>).
/// - [JOB-04] Mantém cadeia de failover até baseline offline sem interromper o pipeline.
/// </summary>
public sealed class JobAggregator
{
    private readonly SecurityGuard _guard;
    private readonly int _maxAgeDays;
    private readonly int _maxResults;

    public JobAggregator(SpecLoader specLoader, SecurityGuard guard)
    {
        _guard = guard;
        var spec = specLoader.LoadToolSpec("tool_job_aggregator.md");
        _maxAgeDays = SpecLoader.GetInt(spec, "max_job_age_days", 30);
        _maxResults = SpecLoader.GetInt(spec, "max_results_per_query", 20);
    }

    public (JobList JobList, List<string> Warnings) Aggregate(
        string targetRole,
        List<ExternalJobInput>? externalJobs = null)
    {
        var warnings = new List<string>();
        var rawItems = externalJobs is { Count: > 0 } ? externalJobs : BuildOfflineFallback(targetRole);
        var fallbackUsed = externalJobs is not { Count: > 0 };

        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleanJobs = new List<JobItem>();

        foreach (var item in rawItems)
        {
            var age = item.AgeDays ?? ComputeAgeDays(item.PublishedAt);
            if (age > _maxAgeDays) continue;
            if (string.IsNullOrWhiteSpace(item.Title)) continue;

            var normUrl = NormalizeUrl(item.Url ?? string.Empty);
            var pairKey = $"{NormalizeText(item.Company)}|{NormalizeText(item.Title)}";
            if ((!string.IsNullOrEmpty(normUrl) && !seenUrls.Add(normUrl)) || !seenPairs.Add(pairKey))
                continue;

            var sanitized = _guard.SanitizeUntrustedText(item.Description ?? string.Empty, "market_data_job", 2500);
            warnings.AddRange(sanitized.Warnings);

            var jobId = string.IsNullOrWhiteSpace(item.JobId)
                ? Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{pairKey}|{normUrl}")))[..12].ToLowerInvariant()
                : item.JobId;

            var reqs = item.HardSkillsObrigatorias ?? [targetRole, "APIs REST", "SQL", "Git"];
            cleanJobs.Add(new JobItem(
                JobId: jobId,
                Title: item.Title.Trim(),
                Company: string.IsNullOrWhiteSpace(item.Company) ? "Empresa" : item.Company.Trim(),
                Location: item.Location ?? "Remoto / Brasil",
                Source: item.Source ?? (fallbackUsed ? "offline_baseline" : "external_input"),
                Url: item.Url ?? string.Empty,
                PublishedAt: item.PublishedAt,
                AgeDays: Math.Max(0, age),
                Top5KeywordsLinkedin: reqs.Take(5).ToList(),
                HardSkillsObrigatorias: reqs,
                HardSkillsDiferenciais: item.HardSkillsDiferenciais ?? [],
                VerbosAcaoRecomendados: ["Desenvolveu", "Otimizou", "Arquitetou", "Implementou", "Reduziu"],
                RawDescriptionSanitized: sanitized.CleanText
            ));

            if (cleanJobs.Count >= _maxResults) break;
        }

        return (
            new JobList(
                CargoAlvo: targetRole,
                Jobs: cleanJobs,
                FontesConsultadas: fallbackUsed ? ["fallback://market-baseline"] : ["external_input"],
                FallbackUsed: fallbackUsed
            ),
            warnings
        );
    }

    private static List<ExternalJobInput> BuildOfflineFallback(string targetRole) =>
    [
        new ExternalJobInput(
            JobId: "fallback_1",
            Title: targetRole,
            Company: "Mercado Consolidado",
            Location: "Remoto / Brasil",
            Source: "offline_baseline",
            Url: string.Empty,
            PublishedAt: DateTimeOffset.UtcNow.ToString("O"),
            AgeDays: 1,
            HardSkillsObrigatorias: [targetRole, "ASP.NET Core 8", "C#", "SQL Server", "Redis"],
            HardSkillsDiferenciais: ["Docker", "CI/CD", "Vue.js"],
            Description: $"Vaga referência para {targetRole} com foco em arquitetura limpa, APIs REST e testes automatizados."
        )
    ];

    private static int ComputeAgeDays(string? publishedAt)
    {
        if (string.IsNullOrWhiteSpace(publishedAt)) return 0;
        return DateTimeOffset.TryParse(publishedAt, out var dt)
            ? Math.Max(0, (int)(DateTimeOffset.UtcNow - dt).TotalDays)
            : 0;
    }

    private static string NormalizeText(string s) => Regex.Replace(s.Trim().ToLowerInvariant(), @"\s+", " ");
    private static string NormalizeUrl(string url) => url.Trim().ToLowerInvariant().Split('?')[0].TrimEnd('/');
}
