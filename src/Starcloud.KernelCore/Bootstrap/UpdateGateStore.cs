using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starcloud.KernelCore.Bootstrap;

public sealed record PendingMandatoryUpdate(UpdateManifest Manifest, DateTimeOffset RecordedAt);

public sealed class UpdateGateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public UpdateGateStore(string dataRoot)
    {
        _path = Path.Combine(Path.GetFullPath(dataRoot), "update", "pending-mandatory.json");
    }

    public string GatePath => _path;

    public PendingMandatoryUpdate? Read()
    {
        if (!File.Exists(_path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PendingMandatoryUpdate>(File.ReadAllText(_path), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Write(PendingMandatoryUpdate pending)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(pending, JsonOptions));
        File.Move(tempPath, _path, overwrite: true);
    }

    public void Clear()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }
}
