using System.Text.Json.Serialization;

namespace Starcloud.KernelCore.Bootstrap.enums;

[JsonConverter(typeof(JsonStringEnumConverter<UpdateComponent>))]
public enum UpdateComponent
{
    Kernel,
    Zygote
}
