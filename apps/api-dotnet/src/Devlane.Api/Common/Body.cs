using System.Text.Json;
using System.Text.Json.Nodes;

namespace Devlane.Api.Common;

/// <summary>Lenient JSON object reader mirroring Go's typed binding: absent/null -> null, wrong type -> BadBody.</summary>
public sealed class Body(JsonElement root)
{
    public JsonElement Root => root;
    /// <summary>Đọc body JSON dạng object, null nếu không hợp lệ.</summary>
    public static async Task<Body?> ReadAsync(HttpContext c)
    {
        try
        {
            var el = await c.Request.ReadFromJsonAsync<JsonElement>(c.RequestAborted);
            return el.ValueKind == JsonValueKind.Object ? new Body(el) : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Kiểm tra khoá có giá trị khác null hay không.</summary>
    private bool Has(string k, out JsonElement v) => root.TryGetProperty(k, out v) && v.ValueKind != JsonValueKind.Null;
    /// <summary>Tạo lỗi sai kiểu dữ liệu cho một trường.</summary>
    private static BadBody Bad(string k, string t) => new("Invalid request", $"json: cannot unmarshal into field {k} of type {t}");

    /// <summary>Đọc trường dạng chuỗi.</summary>
    public string? Str(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.String ? v.GetString() : throw Bad(k, "string");
    /// <summary>Đọc trường dạng bool.</summary>
    public bool? Bool(string k) => !Has(k, out var v) ? null : v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw Bad(k, "bool");
    /// <summary>Đọc trường dạng số nguyên 32 bit.</summary>
    public int? Int(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : throw Bad(k, "int");
    /// <summary>Đọc trường dạng số nguyên 16 bit.</summary>
    public short? Short(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt16(out var i) ? i : throw Bad(k, "int16");
    /// <summary>Đọc trường dạng số thực.</summary>
    public double? Dbl(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number ? v.GetDouble() : throw Bad(k, "float64");
    /// <summary>Đọc trường dạng object.</summary>
    public JsonObject? Obj(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Object ? JsonNode.Parse(v.GetRawText())!.AsObject() : throw Bad(k, "object");
    /// <summary>Kiểm tra trường có được gửi lên hay không.</summary>
    public bool Present(string k) => Has(k, out _);

    /// <summary>Lenient variant: wrong types are treated as absent (Go ignored the bind error).</summary>
    public T? Try<T>(Func<Body, T?> f) where T : struct
    {
        try
        {
            return f(this);
        }
        catch (BadBody)
        {
            return null;
        }
    }
    /// <summary>Đọc trường dạng chuỗi, sai kiểu thì trả về null.</summary>
    public string? TryStr(string k)
    {
        try
        {
            return Str(k);
        }
        catch (BadBody)
        {
            return null;
        }
    }
}
