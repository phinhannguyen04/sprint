using System.Text.RegularExpressions;

namespace Devlane.Application.Issues;

public static partial class Mentions
{
    /// <summary>Biểu thức chính quy tìm thẻ span nhắc người dùng.</summary>
    [GeneratedRegex(@"<span\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex SpanRx();
    /// <summary>Biểu thức chính quy tìm kiểu của thẻ nhắc.</summary>
    [GeneratedRegex("""data-type\s*=\s*(?:"([^"]*)"|'([^']*)')""", RegexOptions.IgnoreCase)] private static partial Regex TypeRx();
    /// <summary>Biểu thức chính quy tìm id trong thẻ nhắc.</summary>
    [GeneratedRegex("""data-id\s*=\s*(?:"([^"]*)"|'([^']*)')""", RegexOptions.IgnoreCase)] private static partial Regex IdRx();

    /// <summary>Port of text.ParseMentionUserIDs: deduplicated user ids from &lt;span data-type="mention" data-id="UUID"&gt;.</summary>
    public static List<Guid> Parse(string? html)
    {
        var res = new List<Guid>();
        if (string.IsNullOrWhiteSpace(html))
        {
            return res;
        }
        foreach (Match m in SpanRx().Matches(html))
        {
            var t = TypeRx().Match(m.Value);
            var i = IdRx().Match(m.Value);
            if (!t.Success || !i.Success)
            {
                continue;
            }
            if ((t.Groups[1].Success ? t.Groups[1].Value : t.Groups[2].Value) != "mention")
            {
                continue;
            }
            var raw = i.Groups[1].Success ? i.Groups[1].Value : i.Groups[2].Value;
            if (Guid.TryParse(raw, out var g) && g != Guid.Empty && !res.Contains(g))
            {
                res.Add(g);
            }
        }
        return res;
    }
}
