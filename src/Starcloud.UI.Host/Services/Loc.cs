using System.Globalization;

namespace Starcloud.UI.Host.Services;

public static class Loc
{
    public static string T(string key, params object?[] args) =>
        args.Length == 0 ? key : string.Format(CultureInfo.CurrentCulture, key, args);
}
