using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lifepoint.Shared;

/// <summary>JSON settings shared by the API and its clients: web defaults, enums as their names.</summary>
public static class LifepointJson
{
    public static JsonSerializerOptions Options { get; } = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
