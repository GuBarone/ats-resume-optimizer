using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;

namespace AtsResumeOptimizer.Api.Tools;

public sealed record CompactionProfile(
    string Name,
    double FontSizePt,
    double MarginCm,
    double LineSpacing,
    double ParagraphSpaceAfterPt
);

public sealed record DocxValidationResult(
    string DocxPath,
    string CompactionProfileUsed,
    PdfProof PdfProof,
    bool RetryRequired,
    List<string> Violations
);

/// <summary>
/// TL-04 (`docx_validator`):
/// - Gera `.docx` OpenXML linear ATS (Calibri/Arial, preto sobre branco, sem tabelas/colunas/caixas de texto).
/// - Aplica progressivamente os 3 perfis de compactação lidos de `specs/tools/tool_docx_validator.md` (ARC-01).
/// - Inspeciona `word/document.xml` (FMT-02) e executa prova real de 1 página via Gotenberg / LibreOffice Headless (FMT-01).
/// </summary>
public sealed class DocxValidator
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private readonly SpecLoader _specLoader;
    private readonly int _targetPages;
    private readonly string _defaultFont;
    private readonly List<CompactionProfile> _profiles;

    public DocxValidator(SpecLoader specLoader)
    {
        _specLoader = specLoader;
        var spec = specLoader.LoadToolSpec("tool_docx_validator.md");
        _targetPages = SpecLoader.GetInt(spec, "target_pages", 1);
        var fonts = SpecLoader.GetStringList(spec, "allowed_fonts");
        _defaultFont = fonts.FirstOrDefault() ?? "Calibri";
        _profiles = LoadProfiles(spec);
    }

    private static List<CompactionProfile> LoadProfiles(Dictionary<string, object?> spec)
    {
        var list = new List<CompactionProfile>();
        if (spec.TryGetValue("compaction_profiles", out var raw) && raw is List<object?> items)
        {
            foreach (var item in items.OfType<Dictionary<string, object?>>())
            {
                list.Add(new CompactionProfile(
                    Name: item.TryGetValue("name", out var n) ? n?.ToString() ?? "standard" : "standard",
                    FontSizePt: SpecLoader.GetDouble(item, "font_size_pt", 10.5),
                    MarginCm: SpecLoader.GetDouble(item, "margin_cm", 1.5),
                    LineSpacing: SpecLoader.GetDouble(item, "line_spacing", 1.08),
                    ParagraphSpaceAfterPt: SpecLoader.GetDouble(item, "paragraph_space_after_pt", 3.0)
                ));
            }
        }
        return list.Count > 0
            ? list
            :
            [
                new("standard", 11.0, 1.8, 1.15, 4),
                new("compact", 10.5, 1.5, 1.08, 3),
                new("ultra_compact", 10.0, 1.25, 1.02, 2)
            ];
    }

    public string GenerateLinearDocx(
        CandidateProfile candidate,
        string targetRole,
        string markdownBody,
        string outputPath,
        CompactionProfile profile)
    {
        var outputRoot = Path.Combine(_specLoader.RepoRoot, "output");
        Directory.CreateDirectory(outputRoot);
        var safePath = SecurityGuard.ValidateSafeOutputPath(outputPath, outputRoot, ".docx");

        var halfPts = (int)Math.Round(profile.FontSizePt * 2);
        var titleHalfPts = (int)Math.Round((profile.FontSizePt + 3.0) * 2);
        var marginTwips = (int)Math.Round(profile.MarginCm * 566.929);
        var afterTwips = (int)Math.Round(profile.ParagraphSpaceAfterPt * 20);
        var lineTwips = (int)Math.Round(profile.LineSpacing * 240);

        var bodySb = new StringBuilder();
        AppendParagraph(bodySb, candidate.Nome.ToUpperInvariant(), titleHalfPts, true, afterTwips, lineTwips);
        if (candidate.Contato.Count > 0)
            AppendParagraph(bodySb, string.Join(" | ", candidate.Contato), halfPts, false, afterTwips, lineTwips);

        var hasObjectiveHeading = Regex.IsMatch(markdownBody, @"(?im)^\s*#{1,3}\s*objetivo\b");
        if (!hasObjectiveHeading)
        {
            AppendParagraph(bodySb, "OBJETIVO", halfPts + 2, true, afterTwips, lineTwips);
            AppendInlineMarkdownParagraph(
                bodySb,
                $"**{targetRole}** — Foco em entregar soluções técnicas escaláveis com alta confiabilidade e impacto mensurável nos resultados da área.",
                halfPts,
                afterTwips,
                lineTwips);
        }

        foreach (var rawLine in markdownBody.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith('#'))
                AppendParagraph(bodySb, line.TrimStart('#').Trim().ToUpperInvariant(), halfPts + 2, true, afterTwips, lineTwips);
            else if (line.StartsWith("- ") || line.StartsWith("* ") || line.StartsWith("• "))
                AppendInlineMarkdownParagraph(bodySb, $"• {line[2..].Trim()}", halfPts, Math.Max(20, afterTwips - 20), lineTwips);
            else
                AppendInlineMarkdownParagraph(bodySb, line, halfPts, afterTwips, lineTwips);
        }

        var sectPr = $"<w:sectPr><w:pgMar w:top=\"{marginTwips}\" w:right=\"{marginTwips}\" w:bottom=\"{marginTwips}\" w:left=\"{marginTwips}\"/></w:sectPr>";
        var documentXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
            $"<w:body>{bodySb}{sectPr}</w:body></w:document>";

        const string contentTypes =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
            "</Types>";

        const string rels =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
            "</Relationships>";

        using (var fs = new FileStream(safePath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false))
        {
            WriteZipEntry(zip, "[Content_Types].xml", contentTypes);
            WriteZipEntry(zip, "_rels/.rels", rels);
            WriteZipEntry(zip, "word/document.xml", documentXml);
        }

        return safePath;
    }

    private void AppendParagraph(StringBuilder sb, string text, int halfPts, bool bold, int afterTwips, int lineTwips)
    {
        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        var boldTag = bold ? "<w:b/>" : string.Empty;
        sb.Append(
            $"<w:p><w:pPr><w:spacing w:after=\"{afterTwips}\" w:line=\"{lineTwips}\" w:lineRule=\"auto\"/></w:pPr>" +
            $"<w:r><w:rPr><w:rFonts w:ascii=\"{_defaultFont}\" w:hAnsi=\"{_defaultFont}\"/>" +
            $"{boldTag}<w:color w:val=\"000000\"/><w:sz w:val=\"{halfPts}\"/></w:rPr>" +
            $"<w:t xml:space=\"preserve\">{escaped}</w:t></w:r></w:p>");
    }

    private void AppendInlineMarkdownParagraph(StringBuilder sb, string text, int halfPts, int afterTwips, int lineTwips)
    {
        sb.Append($"<w:p><w:pPr><w:spacing w:after=\"{afterTwips}\" w:line=\"{lineTwips}\" w:lineRule=\"auto\"/></w:pPr>");
        var parts = Regex.Split(text, @"(\*\*[^*]+\*\*)");
        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part)) continue;
            var isBold = part.Length > 4 && part.StartsWith("**", StringComparison.Ordinal) && part.EndsWith("**", StringComparison.Ordinal);
            var clean = isBold ? part[2..^2] : part.Replace("**", string.Empty);
            if (string.IsNullOrEmpty(clean)) continue;
            var escaped = SecurityElement.Escape(clean) ?? string.Empty;
            var boldTag = isBold ? "<w:b/>" : string.Empty;
            sb.Append(
                $"<w:r><w:rPr><w:rFonts w:ascii=\"{_defaultFont}\" w:hAnsi=\"{_defaultFont}\"/>" +
                $"{boldTag}<w:color w:val=\"000000\"/><w:sz w:val=\"{halfPts}\"/></w:rPr>" +
                $"<w:t xml:space=\"preserve\">{escaped}</w:t></w:r>");
        }
        sb.Append("</w:p>");
    }

    private static void WriteZipEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    public static (bool IsLinear, List<string> Violations) VerifyLinearAtsXml(string docxPath)
    {
        var violations = new List<string>();
        using var zip = ZipFile.OpenRead(docxPath);
        var entry = zip.GetEntry("word/document.xml")
            ?? throw new InvalidDataException("word/document.xml ausente no DOCX.");
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);

        if (doc.Descendants(W + "tbl").Any())
            violations.Add("FMT-02: Tabela (<w:tbl>) detectada no DOCX.");
        if (doc.Descendants(W + "txbxContent").Any())
            violations.Add("FMT-02: Caixa de texto (<w:txbxContent>) detectada no DOCX.");

        foreach (var cols in doc.Descendants(W + "cols"))
        {
            var numAttr = cols.Attribute(W + "num")?.Value;
            if (int.TryParse(numAttr, out var n) && n > 1)
                violations.Add($"FMT-02: Layout multi-coluna ({n} colunas) detectado no DOCX.");
        }

        foreach (var color in doc.Descendants(W + "color"))
        {
            var val = (color.Attribute(W + "val")?.Value ?? string.Empty).Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(val) && val is not ("000000" or "auto" or "ffffff"))
                violations.Add($"FMT-02: Cor não permitida (#{val}) detectada no DOCX.");
        }

        return (violations.Count == 0, violations);
    }

    public static int CountPdfPages(byte[] pdfBytes)
    {
        var latin1 = Encoding.Latin1.GetString(pdfBytes);
        var matches = Regex.Matches(latin1, @"/Type\s*/Page\b(?!s)");
        return Math.Max(1, matches.Count);
    }

    public async Task<(int PageCount, bool DeterministicRendererUsed)> RenderPdfAndCountPagesAsync(
        string docxPath,
        string? gotenbergUrl = null)
    {
        var endpoint = (gotenbergUrl ?? Environment.GetEnvironmentVariable("GOTENBERG_URL") ?? "http://localhost:3000").TrimEnd('/');
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var form = new MultipartFormDataContent();
            var bytes = await File.ReadAllBytesAsync(docxPath);
            var fileContent = new ByteArrayContent(bytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
            form.Add(fileContent, "files", Path.GetFileName(docxPath));

            var resp = await http.PostAsync($"{endpoint}/forms/libreoffice/convert", form);
            if (resp.IsSuccessStatusCode)
            {
                var pdfBytes = await resp.Content.ReadAsByteArrayAsync();
                if (pdfBytes.Length > 4 && Encoding.ASCII.GetString(pdfBytes, 0, 4) == "%PDF")
                    return (CountPdfPages(pdfBytes), true);
            }
        }
        catch
        {
            // Fallback para binário local `soffice`
        }

        foreach (var bin in new[] { "soffice", "libreoffice" })
        {
            try
            {
                var tmpDir = Path.Combine(Path.GetTempPath(), $"ats_pdf_{Guid.NewGuid():N}");
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var psi = new ProcessStartInfo(bin, $"--headless --convert-to pdf --outdir \"{tmpDir}\" \"{docxPath}\"")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false
                    };
                    using var proc = Process.Start(psi);
                    if (proc is not null && proc.WaitForExit(20000) && proc.ExitCode == 0)
                    {
                        var pdfPath = Path.Combine(tmpDir, $"{Path.GetFileNameWithoutExtension(docxPath)}.pdf");
                        if (File.Exists(pdfPath))
                            return (CountPdfPages(await File.ReadAllBytesAsync(pdfPath)), true);
                    }
                }
                finally
                {
                    if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
                }
            }
            catch
            {
                // Continua
            }
        }

        throw new InvalidOperationException("LibreOffice Headless indisponível (nem Gotenberg nem soffice local).");
    }

    public async Task<DocxValidationResult> ExportAndValidateSinglePageAsync(
        CandidateProfile candidate,
        string targetRole,
        string markdownBody,
        string outputPath,
        Func<string, Task<(int PageCount, bool DeterministicRendererUsed)>>? pageCounterOverride = null)
    {
        var counter = pageCounterOverride ?? (p => RenderPdfAndCountPagesAsync(p));
        var lastPath = outputPath;
        var lastProfile = _profiles[0].Name;
        var lastPages = 1;
        var lastLinear = true;
        var lastViolations = new List<string>();

        foreach (var profile in _profiles)
        {
            lastProfile = profile.Name;
            lastPath = GenerateLinearDocx(candidate, targetRole, markdownBody, outputPath, profile);
            (lastLinear, lastViolations) = VerifyLinearAtsXml(lastPath);

            try
            {
                var (pages, rendererUsed) = await counter(lastPath);
                lastPages = pages;
                if (lastLinear && rendererUsed && pages == _targetPages)
                {
                    return new DocxValidationResult(
                        DocxPath: lastPath,
                        CompactionProfileUsed: lastProfile,
                        PdfProof: new PdfProof(true, pages, "libreoffice_headless", "pdf_page_counter", true),
                        RetryRequired: false,
                        Violations: []
                    );
                }
            }
            catch (InvalidOperationException)
            {
                lastViolations.Add("FMT-01_WARN: LibreOffice Headless indisponível no ambiente atual.");
                return new DocxValidationResult(
                    DocxPath: lastPath,
                    CompactionProfileUsed: lastProfile,
                    PdfProof: new PdfProof(false, 1, "libreoffice_headless", "pdf_page_counter", lastLinear),
                    RetryRequired: false,
                    Violations: lastViolations
                );
            }
        }

        if (lastPages > _targetPages)
            lastViolations.Add($"FMT-01: Documento excedeu {_targetPages} página(s) ({lastPages} páginas).");

        return new DocxValidationResult(
            DocxPath: lastPath,
            CompactionProfileUsed: lastProfile,
            PdfProof: new PdfProof(false, Math.Max(1, lastPages), "libreoffice_headless", "pdf_page_counter", lastLinear),
            RetryRequired: lastPages > _targetPages,
            Violations: lastViolations
        );
    }
}
