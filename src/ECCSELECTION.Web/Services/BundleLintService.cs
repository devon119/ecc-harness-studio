using System.Text.Json;
using ECCSELECTION.Web.Services.Interfaces;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace ECCSELECTION.Web.Services;

public class BundleLintService : IBundleLintService
{
    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder().Build();

    public BundleLintReport ValidateBundleEntries(IReadOnlyDictionary<string, string> entries)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var checkedEntries = 0;

        if (entries is null || entries.Count == 0)
        {
            return new BundleLintReport
            {
                Passed = true,
                CheckedEntries = 0,
                Errors = errors,
                Warnings = warnings,
                CheckedAtUtc = DateTime.UtcNow
            };
        }

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in entries)
        {
            var key = (kvp.Key ?? string.Empty).Replace('\\', '/').TrimStart('/');
            if (!string.IsNullOrEmpty(key))
            {
                normalized[key] = kvp.Value ?? string.Empty;
            }
        }

        if (normalized.TryGetValue(".claude/settings.json", out var claudeSettingsJson))
        {
            checkedEntries++;
            ValidateClaudeSettings(claudeSettingsJson, errors);
        }

        foreach (var kvp in normalized)
        {
            if (IsSkillMarkdownPath(kvp.Key))
            {
                checkedEntries++;
                ValidateSkillFrontmatter(kvp.Key, kvp.Value, warnings);
            }
        }

        checkedEntries += ValidateHookScripts(normalized, errors);

        return new BundleLintReport
        {
            Passed = errors.Count == 0,
            CheckedEntries = checkedEntries,
            Errors = errors,
            Warnings = warnings,
            CheckedAtUtc = DateTime.UtcNow
        };
    }

    private static bool IsSkillMarkdownPath(string path) =>
        path.EndsWith("/SKILL.md", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "SKILL.md", StringComparison.OrdinalIgnoreCase);

    private static void ValidateClaudeSettings(string json, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            errors.Add(".claude/settings.json 內容不可為空。");
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                errors.Add(".claude/settings.json 根節點必須為 JSON 物件。");
                return;
            }

            if (!root.TryGetProperty("permissions", out var permissions) ||
                permissions.ValueKind != JsonValueKind.Object)
            {
                errors.Add(".claude/settings.json 缺少 permissions 物件。");
                return;
            }

            if (!permissions.TryGetProperty("deny", out var deny) ||
                deny.ValueKind != JsonValueKind.Array ||
                deny.GetArrayLength() == 0)
            {
                errors.Add(".claude/settings.json 的 permissions.deny 必須為非空陣列。");
            }
        }
        catch (JsonException ex)
        {
            errors.Add($".claude/settings.json JSON 解析失敗：{ex.Message}");
        }
    }

    private static void ValidateSkillFrontmatter(string path, string content, List<string> warnings)
    {
        var frontmatter = ExtractFrontmatter(content);
        if (frontmatter is null)
        {
            warnings.Add($"{path}: 缺少開頭 YAML frontmatter（--- ... ---）。");
            return;
        }

        try
        {
            var parsed = YamlDeserializer.Deserialize<Dictionary<object, object?>>(frontmatter);
            if (parsed is null)
            {
                warnings.Add($"{path}: YAML frontmatter 為空，缺少 name 與 description 欄位。");
                return;
            }

            var hasName = TryGetNonEmptyYamlValue(parsed, "name");
            var hasDescription = TryGetNonEmptyYamlValue(parsed, "description");
            if (!hasName || !hasDescription)
            {
                var missing = new List<string>();
                if (!hasName) missing.Add("name");
                if (!hasDescription) missing.Add("description");
                warnings.Add($"{path}: YAML frontmatter 缺少非空欄位：{string.Join("、", missing)}。");
            }
        }
        catch (YamlException ex)
        {
            warnings.Add($"{path}: YAML frontmatter 解析失敗（{ex.Message}）。");
        }
    }

    private static string? ExtractFrontmatter(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal).TrimStart('\uFEFF');
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal))
        {
            return null;
        }

        var closingIndex = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (closingIndex < 0)
        {
            return null;
        }

        return normalized[4..closingIndex];
    }

    private static bool TryGetNonEmptyYamlValue(Dictionary<object, object?> map, string key)
    {
        foreach (var kvp in map)
        {
            if (string.Equals(kvp.Key?.ToString(), key, StringComparison.OrdinalIgnoreCase))
            {
                return !string.IsNullOrWhiteSpace(kvp.Value?.ToString());
            }
        }

        return false;
    }

    private static int ValidateHookScripts(Dictionary<string, string> normalized, List<string> errors)
    {
        var checkedCount = 0;
        var hasClaudeOrHooks = normalized.ContainsKey(".claude/settings.json") ||
            normalized.Keys.Any(k =>
                k.StartsWith(".githooks/", StringComparison.OrdinalIgnoreCase) ||
                k.StartsWith("scripts/install-hooks.", StringComparison.OrdinalIgnoreCase));

        if (!hasClaudeOrHooks)
        {
            return 0;
        }

        string[] hookScripts = ["scripts/install-hooks.ps1", "scripts/install-hooks.sh"];
        foreach (var scriptPath in hookScripts)
        {
            if (normalized.TryGetValue(scriptPath, out var content))
            {
                checkedCount++;
                if (string.IsNullOrWhiteSpace(content))
                {
                    errors.Add($"{scriptPath} 內容不可為空。");
                }
            }
        }

        return checkedCount;
    }
}
