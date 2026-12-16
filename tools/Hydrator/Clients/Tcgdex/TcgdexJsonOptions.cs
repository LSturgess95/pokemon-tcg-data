using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hydrator.Clients.Tcgdex;

/// <summary>The <see cref="JsonSerializerOptions"/> every TCGdex response is deserialized with.</summary>
internal static class TcgdexJsonOptions
{
    public static readonly JsonSerializerOptions Instance = Create();

    private static JsonSerializerOptions Create()
    {
        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
    }
}
