using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;

namespace AtsResumeOptimizer.Api.Tools;

/// <summary>
/// TL-01 (`document_parser`) + AG-01 (`Leitor & Guardião LGPD`):
/// Extração integral sem chunking (RAG-05), sanitização LGPD/Anti-Injection (SEC-01/SEC-02).
/// </summary>
public sealed class DocumentParser
{
    private readonly SecurityGuard _guard;
    private readonly int _maxResumeChars;
    private readonly int _maxMemoryChars;

    private static readonly string[] KnownSkills =
    [
        "C#", ".NET", "ASP.NET Core 8", "ASP.NET Core", "Python", "FastAPI", "SQL Server",
        "PostgreSQL", "SQL", "Redis", "Redis Stack", "Docker", "Kubernetes", "Vue.js",
        "TypeScript", "JavaScript", "React", "AWS", "Azure", "Git", "CI/CD", "SOLID", "Clean Architecture"
    ];

    public DocumentParser(SpecLoader specLoader, SecurityGuard guard)
    {
        _guard = guard;
        var spec = specLoader.LoadToolSpec("tool_document_parser.md");
        _maxResumeChars = SpecLoader.GetInt(spec, "max_chars_resume", 10000);
        _maxMemoryChars = SpecLoader.GetInt(spec, "max_chars_memory", 3000);
    }

    public SanitizationResult ParseRawOrFile(string? filePath, string rawText = "", string userMemory = "")
    {
        var extracted = rawText;
        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            extracted = filePath.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)
                ? ExtractDocxXmlText(filePath)
                : File.ReadAllText(filePath, Encoding.UTF8);
        }

        var result = _guard.SanitizeUntrustedText(extracted, "raw_resume_input", _maxResumeChars);
        var warnings = new List<string>(result.Warnings);
        var combined = result.CleanText;

        if (!string.IsNullOrWhiteSpace(userMemory))
        {
            var mem = _guard.SanitizeUntrustedText(userMemory, "user_memory", _maxMemoryChars);
            warnings.AddRange(mem.Warnings);
            combined = $"{combined}\n\n[MEMORIA_PERFIL_USUARIO]\n{mem.CleanText}".Trim();
        }

        return new SanitizationResult(combined, warnings, true);
    }

    public CandidateProfile ExtractCandidateProfile(
        SanitizationResult sanitized,
        List<CareerVaultProject>? careerVaultProjects = null)
    {
        var lines = sanitized.CleanText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();

        var nome = lines.FirstOrDefault() ?? "Candidato";
        if (nome.Length > 80) nome = nome[..80];

        var contato = lines.Skip(1).Take(2).ToList();
        var lower = sanitized.CleanText.ToLowerInvariant();
        var skills = KnownSkills.Where(s => lower.Contains(s.ToLowerInvariant())).Distinct().ToList();
        var sufficient = sanitized.CleanText.Length >= 40;

        var experiences = sufficient
            ? new List<ExperienceItem>
            {
                new("Experiência Profissional", "Atuação Técnica", "Recente", lines.Skip(2).Take(4).ToList())
            }
            : new List<ExperienceItem>();

        return new CandidateProfile(
            Nome: nome,
            Contato: contato,
            ResumoAtual: string.Join(" ", lines.Skip(1).Take(4)),
            HardSkills: skills.Count > 0 ? skills : (sufficient ? ["Arquitetura de Software", "APIs REST"] : []),
            Experiencias: experiences,
            Formacao: [],
            Idiomas: [],
            CareerVaultProjects: careerVaultProjects ?? [],
            AlertasSeguranca: sanitized.Warnings,
            DadosSuficientes: sufficient,
            LgpdSanitized: sanitized.LgpdSanitized
        );
    }

    public static string ExtractDocxXmlText(string docxPath)
    {
        using var zip = ZipFile.OpenRead(docxPath);
        var entry = zip.GetEntry("word/document.xml")
            ?? throw new InvalidDataException("Arquivo .docx inválido: word/document.xml ausente.");
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var paragraphs = doc.Descendants(w + "p")
            .Select(p => string.Concat(p.Descendants(w + "t").Select(t => t.Value)))
            .Where(t => !string.IsNullOrWhiteSpace(t));
        return string.Join(Environment.NewLine, paragraphs);
    }
}
