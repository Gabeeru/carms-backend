using System.Text.Json.Serialization;

namespace CARMS.Core.Enums;

/// <summary>Lifecycle of a CAR case. Serialized as its name string in JSON and the OpenAPI schema.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CarCaseStatus
{
    Open = 0,
    Monitoring = 1,
    Closed = 2,
    Transferred = 3
}
