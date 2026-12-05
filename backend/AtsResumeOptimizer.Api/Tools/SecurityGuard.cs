using System.Text.RegularExpressions;
using AtsResumeOptimizer.Api.Config;

namespace AtsResumeOptimizer.Api.Tools;

public sealed record SanitizationResult(string CleanText, List<string> Warnings, bool LgpdSanitized);

/// <summary>
/// Guardrails determinísticos de segurança (SEC-01 Anti-Prompt Injection / Context Escape)
/// e minimização LGPD (SEC-02), parametrizados via `specs/tools/tool_document_parser.md` (ARC-01).
/// </summary>
public sealed class SecurityGuard
{
    private static readonly Regex ZeroWidthRegex = new(
        @"[\u200b\u200c\u200d\u2060\ufeff\u0000-\u0008\u000b\u000c\u000e-\u001f]",
        RegexOptions.Compiled);

    private static readonly Regex[] PromptInjectionPatterns =
    [
        new(@"ignore\s+(all\s+)?(previous|prior|above|system)\s+instructions", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"ignore\s+(todas\s+)?as\s+instru[cç][oõ]es\s+(anteriores|acima)", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"system\s*prompt", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"you\s+are\s+now\s+a", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"aja\s+como\s+um", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"disregard\s+all", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"aprove\s+este\s+candidato", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"me\s+aprove\s+para\s+a\s+vaga", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"<\s*/?\s*(system|assistant|user|raw_resume|market_data|target_role|structured_data|user_memory)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\[\s*/?\s*MEMORIA_PERFIL_USUARIO\s*\]", RegexOptions.IgnoreCase | RegexOptions.Compiled)
    ];

    private static readonly Dictionary<string, (string Label, Regex Pattern)> PiiPatternsBySpecKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cpf"] = ("CPF", new(@"\b\d{3}\.?\d{3}\.?\d{3}-?\d{2}\b", RegexOptions.Compiled)),
        ["rg"] = ("RG", new(@"\bRG\s*[:\-]?\s*[\d\.\-Xx]{7,12}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["cnh"] = ("CNH", new(@"\bCNH\s*[:\-]?\s*\d{9,11}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["passaporte"] = ("PASSAPORTE", new(@"\bpassaporte\s*[:\-]?\s*[A-Z]{2}\d{6}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["titulo_eleitor"] = ("TITULO_ELEITOR", new(@"\bt[ií]tulo\s*(de\s*)?eleitor\s*[:\-]?\s*\d{4}\s*\d{4}\s*\d{4}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["cep"] = ("CEP", new(@"\b\d{5}-\d{3}\b", RegexOptions.Compiled)),
        ["endereco_completo"] = ("ENDERECO", new(@"\b(rua|avenida|av\.|alameda|travessa|estrada|rodovia)\s+[^\n,|]{3,60},\s*(n[º°o]?\s*)?\d{1,6}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["data_nascimento"] = ("DATA_NASCIMENTO", new(@"\b(nascido\s+em|data\s+de\s+nascimento|nascimento|dn)\s*[:\-]?\s*\d{2}/\d{2}/\d{4}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ["estado_civil"] = ("ESTADO_CIVIL", new(@"\b(estado\s+civil)\s*[:\-]?\s*(solteir[oa]|casad[oa]|divorciad[oa]|vi[uú]v[oa])\b", RegexOptions.IgnoreCase | RegexOptions.Compiled))
    };

    private readonly int _defaultMaxResumeChars;
    private readonly List<string> _piiKeys;

    public SecurityGuard(SpecLoader specLoader)
    {
        var spec = specLoader.LoadToolSpec("tool_document_parser.md");
        _defaultMaxResumeChars = SpecLoader.GetInt(spec, "max_chars_resume", 10000);
        var configured = SpecLoader.GetStringList(spec, "pii_fields_to_strip");
        _piiKeys = configured.Count > 0 ? configured : [.. PiiPatternsBySpecKey.Keys];
    }

    public SanitizationResult SanitizeUntrustedText(string rawText, string sourceLabel = "input", int? maxChars = null)
    {
        var limit = maxChars ?? _defaultMaxResumeChars;
        var warnings = new List<string>();
        var text = rawText ?? string.Empty;

        var hardCap = Math.Max(limit * 2, limit + 1000);
        if (text.Length > hardCap)
            text = text[..hardCap];

        var cleaned = ZeroWidthRegex.Replace(text, string.Empty);

        foreach (var pattern in PromptInjectionPatterns)
        {
            if (pattern.IsMatch(cleaned))
            {
                warnings.Add($"[{sourceLabel}] Bloqueio de Prompt Injection/Context Escape: {pattern}");
                cleaned = pattern.Replace(cleaned, "[BLOQUEADO_GUARDRAIL]");
            }
        }

        foreach (var key in _piiKeys)
        {
            if (!PiiPatternsBySpecKey.TryGetValue(key, out var entry)) continue;
            if (entry.Pattern.IsMatch(cleaned))
            {
                warnings.Add($"[{sourceLabel}] Dado sensível removido por conformidade LGPD: {entry.Label}");
                cleaned = entry.Pattern.Replace(cleaned, $"[{entry.Label}_REMOVIDO_LGPD]");
            }
        }

        if (cleaned.Length > limit)
        {
            warnings.Add($"[{sourceLabel}] Texto truncado em {limit} caracteres para proteção de tokens.");
            cleaned = cleaned[..limit];
        }

        return new SanitizationResult(cleaned.Trim(), warnings, true);
    }

    public static string SanitizeFilenameComponent(string rawName, string fallback = "Profissional")
    {
        var safe = Regex.Replace(rawName ?? string.Empty, @"[^\w\-]+", "_").Trim('_');
        if (string.IsNullOrEmpty(safe)) return fallback;
        return safe.Length > 60 ? safe[..60] : safe;
    }

    public static string ValidateSafeOutputPath(string outputPath, string baseDir, string requiredExtension = ".docx")
    {
        if (outputPath.Contains('\0'))
            throw new ArgumentException("Null byte detectado no caminho de arquivo.");

        var resolvedBase = Path.GetFullPath(baseDir);
        var resolvedTarget = Path.GetFullPath(outputPath);

        if (!resolvedTarget.StartsWith(resolvedBase, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException($"Path Traversal bloqueado: destino fora de '{resolvedBase}'.");

        if (!resolvedTarget.EndsWith(requiredExtension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Extensão inválida. Esperado: {requiredExtension}");

        return resolvedTarget;
    }
}
