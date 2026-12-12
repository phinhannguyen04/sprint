namespace Devlane.Infrastructure.Persistence.CyclesModules;

public static class Sql
{
    public static readonly string[] Groups = ["backlog", "unstarted", "started", "completed", "cancelled"];
    /// <summary>Tạo bảng phân bố với mọi nhóm trạng thái bằng 0.</summary>
    public static Dictionary<string, int> NewDist() => Groups.ToDictionary(g => g, _ => 0);
    public sealed class DistRow { public Guid Owner { get; set; } public string? Grp { get; set; } public int Cnt { get; set; } }

    /// <summary>Gom các dòng đếm thành phân bố theo từng đối tượng.</summary>
    public static Dictionary<Guid, Dictionary<string, int>> Fold(IEnumerable<DistRow> rows)
    {
        var out_ = new Dictionary<Guid, Dictionary<string, int>>();
        foreach (var r in rows)
        {
            if (!out_.TryGetValue(r.Owner, out var m))
            {
                out_[r.Owner] = m = NewDist();
            }
            if (r.Grp is not null && m.ContainsKey(r.Grp))
            {
                m[r.Grp] += r.Cnt;
            }
            else
            {
                m["backlog"] += r.Cnt;
            }
        }
        return out_;
    }

    public sealed class CountRow { public Guid Owner { get; set; } public int Cnt { get; set; } }
}
