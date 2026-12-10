using System.Text.Json;

namespace DevPath.Core.Domain;

public static class JsonHelpers
{
    public static readonly JsonSerializerOptions DefaultOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static List<string> DeserializeStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, DefaultOptions) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public static List<int> DeserializeIntList(string? json, IEnumerable<int> fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback.ToList();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<int>>(json, DefaultOptions);
            return parsed is { Count: > 0 } ? parsed.Where(x => x > 0).ToList() : fallback.ToList();
        }
        catch
        {
            return fallback.ToList();
        }
    }

    public static List<Guid> DeserializeGuidList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<Guid>();
        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json, DefaultOptions) ?? new List<Guid>();
        }
        catch
        {
            return new List<Guid>();
        }
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, DefaultOptions);
}
