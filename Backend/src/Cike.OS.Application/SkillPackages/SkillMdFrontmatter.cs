using System.Text.RegularExpressions;

namespace Cike.OS.Application.SkillPackages;

/// <summary>SKILL.md 的 YAML 前置元数据（Agent Skills 开放规范：name 与 description 必填）。</summary>
public sealed record SkillMdFrontmatter(string Name, string Description)
{
    /// <summary>规范要求：最多 64 字符，仅小写字母、数字、连字符，不以连字符开头或结尾，无连续连字符。</summary>
    public const int MaxNameLength = 64;

    public const int MaxDescriptionLength = 1024;

    private static readonly Regex NamePattern = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

    private static readonly Regex KeyPattern = new(@"^([A-Za-z0-9_-]+):\s*(.*)$", RegexOptions.Compiled);

    /// <summary>
    /// 解析文件开头到第一个 <c>---</c> 之间的前置元数据，只取顶层的 name / description。
    /// 值支持单行标量、引号包裹与多行（块标量 / 缩进续行按空格拼接）；其他顶层字段忽略。
    /// 缺失或格式不合法抛 <see cref="UserFriendlyException"/>。
    /// </summary>
    public static SkillMdFrontmatter Parse(string content)
    {
        var lines = content.Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != "---")
        {
            throw new UserFriendlyException("SKILL.md 必须以 YAML 前置元数据开头（--- 与 --- 之间声明 name、description）。");
        }

        var end = Array.FindIndex(lines, 1, x => x.Trim() is "---" or "...");
        if (end < 0)
        {
            throw new UserFriendlyException("SKILL.md 的前置元数据没有闭合的 ---。");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i < end; i++)
        {
            var match = KeyPattern.Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }

            var first = Unquote(match.Groups[2].Value);
            // 块标量指示符（> / | 及其修饰）不是值的一部分
            if (first is ">" or "|" or ">-" or ">+" or "|-" or "|+")
            {
                first = string.Empty;
            }

            var parts = new List<string> { first };
            while (i + 1 < end && (lines[i + 1].Length == 0 || char.IsWhiteSpace(lines[i + 1][0])))
            {
                parts.Add(Unquote(lines[++i].Trim()));
            }

            // 同一字段出现多次时取第一个有效值
            values.TryAdd(match.Groups[1].Value, string.Join(' ', parts.Where(x => x.Length > 0)));
        }

        if (!values.TryGetValue("name", out var name) || name.Length == 0)
        {
            throw new UserFriendlyException("SKILL.md 的前置元数据缺少 name。");
        }

        if (name.Length > MaxNameLength || !NamePattern.IsMatch(name))
        {
            throw new UserFriendlyException($"SKILL.md 的 name「{name}」不合法：最多 {MaxNameLength} 个字符，仅小写字母、数字和连字符，不能以连字符开头或结尾，也不能有连续连字符。");
        }

        if (!values.TryGetValue("description", out var description) || description.Length == 0)
        {
            throw new UserFriendlyException("SKILL.md 的前置元数据缺少 description。");
        }

        if (description.Length > MaxDescriptionLength)
        {
            throw new UserFriendlyException($"SKILL.md 的 description 超过 {MaxDescriptionLength} 个字符。");
        }

        return new SkillMdFrontmatter(name, description);
    }

    private static string Unquote(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length >= 2 && (trimmed[0] == '\'' && trimmed[^1] == '\'' || trimmed[0] == '"' && trimmed[^1] == '"'))
        {
            return trimmed[1..^1];
        }

        // 行内注释不是值的一部分
        return trimmed.Split(" #")[0].Trim();
    }
}
