using System.Text.RegularExpressions;

namespace Devlane.Application.Integrations.GitHub;

public static partial class RefParse
{
    private static readonly HashSet<string> Closing =
    [
        "close", "closes", "closed", "fix", "fixes", "fixed", "resolve", "resolves", "resolved", "complete", "completes", "completed",
    ];

    [GeneratedRegex(@"\b([A-Z][A-Z0-9]{0,6})-(\d{1,9})\b", RegexOptions.IgnoreCase)] private static partial Regex RefRx();
    [GeneratedRegex(@"(?:^|[/_-])([A-Z][A-Z0-9]{0,6})-(\d{1,9})(?:[/_-]|$)", RegexOptions.IgnoreCase)] private static partial Regex BranchRx();

    public static List<IssueRef> ExtractRefs(string? text)
    {
        var o = new List<IssueRef>();
        if (string.IsNullOrEmpty(text)) return o;
        var seen = new Dictionary<string, int>();
        foreach (Match m in RefRx().Matches(text))
        {
            var ident = m.Groups[1].Value.ToUpperInvariant();
            if (!int.TryParse(m.Groups[2].Value, out var num) || num <= 0) continue;
            var identStart = m.Groups[1].Index;
            var back = Math.Max(0, identStart - 16);
            var closes = ClosingBefore(text[back..identStart].ToLowerInvariant());
            var key = ident + "-" + num;
            if (seen.TryGetValue(key, out var idx))
            {
                if (closes && !o[idx].Closes) o[idx] = o[idx] with { Closes = true };
                continue;
            }
            seen[key] = o.Count;
            o.Add(new IssueRef(ident, num, closes));
        }
        return o;
    }

    private static bool ClosingBefore(string s)
    {
        var end = s.Length;
        while (end > 0 && !IsLetter(s[end - 1])) end--;
        if (end == 0) return false;
        var start = end;
        while (start > 0 && IsLetter(s[start - 1])) start--;
        return Closing.Contains(s[start..end]);
    }

    private static bool IsLetter(char b) => (b >= 'a' && b <= 'z') || (b >= 'A' && b <= 'Z');

    public static List<IssueRef> ExtractRefsFromBranch(string? branch)
    {
        var o = new List<IssueRef>();
        if (string.IsNullOrEmpty(branch)) return o;
        var seen = new HashSet<string>();
        foreach (Match m in BranchRx().Matches(branch))
        {
            var ident = m.Groups[1].Value.ToUpperInvariant();
            if (!int.TryParse(m.Groups[2].Value, out var num) || num <= 0) continue;
            if (seen.Add(ident + "-" + num)) o.Add(new IssueRef(ident, num, false));
        }
        return o;
    }

    public static List<IssueRef> MergeRefs(params IEnumerable<IssueRef>[] lists)
    {
        var o = new List<IssueRef>();
        var seen = new Dictionary<string, int>();
        foreach (var l in lists)
            foreach (var r in l)
            {
                var key = r.Identifier + "-" + r.Number;
                if (seen.TryGetValue(key, out var idx))
                {
                    if (r.Closes && !o[idx].Closes) o[idx] = o[idx] with { Closes = true };
                    continue;
                }
                seen[key] = o.Count;
                o.Add(r);
            }
        return o;
    }
}
