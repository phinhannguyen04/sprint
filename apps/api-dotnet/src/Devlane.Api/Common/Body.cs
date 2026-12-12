using System.Text.Json;
using System.Text.Json.Nodes;

namespace Devlane.Api.Common;

/// <summary>Lenient JSON object reader mirroring Go's typed binding: absent/null -> null, wrong type -> BadBody.</summary>
public sealed class Body(JsonElement root)
{
    public JsonElement Root => root;
    public static async Task<Body?> ReadAsync(HttpContext c)
    {
        try
        {
            var el = await c.Request.ReadFromJsonAsync<JsonElement>(c.RequestAborted);
            return el.ValueKind == JsonValueKind.Object ? new Body(el) : null;
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private bool Has(string k, out JsonElement v) => root.TryGetProperty(k, out v) && v.ValueKind != JsonValueKind.Null;
    private static BadBody Bad(string k, string t) => new("Invalid request", $"json: cannot unmarshal into field {k} of type {t}");

    public string? Str(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.String ? v.GetString() : throw Bad(k, "string");
    public bool? Bool(string k) => !Has(k, out var v) ? null : v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw Bad(k, "bool");
    public int? Int(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : throw Bad(k, "int");
    public short? Short(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number && v.TryGetInt16(out var i) ? i : throw Bad(k, "int16");
    public double? Dbl(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Number ? v.GetDouble() : throw Bad(k, "float64");
    public JsonObject? Obj(string k) => !Has(k, out var v) ? null : v.ValueKind == JsonValueKind.Object ? JsonNode.Parse(v.GetRawText())!.AsObject() : throw Bad(k, "object");
    public bool Present(string k) => Has(k, out _);

    /// <summary>Lenient variant: wrong types are treated as absent (Go ignored the bind error).</summary>
    public T? Try<T>(Func<Body, T?> f) where T : struct { try { return f(this); } catch (BadBody) { return null; } }
    public string? TryStr(string k) { try { return Str(k); } catch (BadBody) { return null; } }
}
