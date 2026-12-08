using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AtsResumeOptimizer.Api.Config;

/// <summary>
/// Carregador Config-as-Markdown (ARC-01): lê dinamicamente blocos YAML de `specs/agents/*.md`
/// e `specs/tools/*.md` e o contrato JSON em `specs/schemas/pipeline_contracts.json`.
/// </summary>
public sealed class SpecLoader
{
    public string RepoRoot { get; }
    public string SpecsDir => Path.Combine(RepoRoot, "specs");
    public string KnowledgeBaseDir => Path.Combine(RepoRoot, "knowledge_base");

    public SpecLoader(string? repoRoot = null)
    {
        RepoRoot = repoRoot ?? ResolveRepoRoot();
    }

    public static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SYSTEM_MANIFEST.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "specs")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    public Dictionary<string, object?> LoadToolSpec(string filename)
    {
        var name = filename.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? filename : $"{filename}.md";
        return ParseFrontmatter(Path.Combine(SpecsDir, "tools", name));
    }

    public Dictionary<string, object?> LoadAgentSpec(string filename)
    {
        var name = filename.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? filename : $"{filename}.md";
        return ParseFrontmatter(Path.Combine(SpecsDir, "agents", name));
    }

    public JsonDocument LoadPipelineContractsSchema()
    {
        var path = Path.Combine(SpecsDir, "schemas", "pipeline_contracts.json");
        return JsonDocument.Parse(File.ReadAllText(path));
    }

    public static Dictionary<string, object?> ParseFrontmatter(string markdownPath)
    {
        var text = File.ReadAllText(markdownPath);
        var match = Regex.Match(text, @"^---\s*\r?\n(.*?)\r?\n---", RegexOptions.Singleline);
        if (!match.Success)
            throw new InvalidOperationException($"Spec sem bloco YAML frontmatter válido: {markdownPath}");

        var lines = match.Groups[1].Value
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith('#'))
            .ToList();

        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        while (i < lines.Count)
        {
            var line = lines[i];
            var indent = CountLeadingSpaces(line);
            var colonIdx = line.IndexOf(':');
            if (indent == 0 && colonIdx > 0)
            {
                var key = line[..colonIdx].Trim();
                var rest = line[(colonIdx + 1)..].Trim();
                if (!string.IsNullOrEmpty(rest))
                {
                    result[key] = ParseScalar(rest);
                    i++;
                    continue;
                }

                var list = new List<object?>();
                i++;
                while (i < lines.Count)
                {
                    var sub = lines[i];
                    var subIndent = CountLeadingSpaces(sub);
                    if (subIndent == 0) break;

                    var trimmed = sub.TrimStart();
                    if (trimmed.StartsWith("- "))
                    {
                        var itemText = trimmed[2..].Trim();
                        var itemColon = itemText.IndexOf(':');
                        if (itemColon > 0 && !itemText.StartsWith('"') && !itemText.StartsWith('\''))
                        {
                            var obj = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                            {
                                [itemText[..itemColon].Trim()] = ParseScalar(itemText[(itemColon + 1)..].Trim())
                            };
                            i++;
                            while (i < lines.Count)
                            {
                                var nested = lines[i];
                                var nestedIndent = CountLeadingSpaces(nested);
                                var nestedTrimmed = nested.TrimStart();
                                if (nestedIndent <= subIndent || nestedTrimmed.StartsWith("- ")) break;
                                var nc = nestedTrimmed.IndexOf(':');
                                if (nc > 0)
                                    obj[nestedTrimmed[..nc].Trim()] = ParseScalar(nestedTrimmed[(nc + 1)..].Trim());
                                i++;
                            }
                            list.Add(obj);
                        }
                        else
                        {
                            list.Add(ParseScalar(itemText));
                            i++;
                        }
                    }
                    else
                    {
                        i++;
                    }
                }
                result[key] = list;
            }
            else
            {
                i++;
            }
        }

        return result;
    }

    public static int GetInt(Dictionary<string, object?> spec, string key, int fallback)
    {
        if (spec.TryGetValue(key, out var val) && val is not null)
        {
            if (val is int iv) return iv;
            if (val is double dv) return (int)dv;
            if (int.TryParse(val.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
        }
        return fallback;
    }

    public static double GetDouble(Dictionary<string, object?> spec, string key, double fallback)
    {
        if (spec.TryGetValue(key, out var val) && val is not null)
        {
            if (val is double dv) return dv;
            if (val is int iv) return iv;
            if (double.TryParse(val.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
        }
        return fallback;
    }

    public static bool GetBool(Dictionary<string, object?> spec, string key, bool fallback)
    {
        if (spec.TryGetValue(key, out var val) && val is not null)
        {
            if (val is bool bv) return bv;
            if (bool.TryParse(val.ToString(), out var parsed))
                return parsed;
        }
        return fallback;
    }

    public static List<string> GetStringList(Dictionary<string, object?> spec, string key)
    {
        if (spec.TryGetValue(key, out var val) && val is List<object?> items)
            return items.Where(x => x is not null).Select(x => x!.ToString()!).ToList();
        return [];
    }

    private static int CountLeadingSpaces(string s)
    {
        var count = 0;
        while (count < s.Length && s[count] == ' ') count++;
        return count;
    }

    private static object? ParseScalar(string raw)
    {
        var val = raw.Trim();
        if (val.Length >= 2 && ((val.StartsWith('"') && val.EndsWith('"')) || (val.StartsWith('\'') && val.EndsWith('\''))))
            return val[1..^1];
        if (bool.TryParse(val, out var b)) return b;
        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv)) return iv;
        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var dv)) return dv;
        return val;
    }
}
