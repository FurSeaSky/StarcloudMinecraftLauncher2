using System.Text.Json.Serialization;

namespace Starcloud.KernelCore.Bootstrap.enums;

[JsonConverter(typeof(JsonStringEnumConverter<UpdateSeverity>))]
public enum UpdateSeverity
{
    Optional,
    Recommended,
    Required,
    Hotfix
}
