using Avalonia.Threading;

namespace Starcloud.UI.Host.Controls;

public enum ToastKind
{
    Normal,
    Error,
}

public static class Toast
{
    public static string? LastMessage { get; private set; }
    public static ToastKind LastKind { get; private set; }
    public static int ActiveCount => Host?.ActiveCount ?? 0;

    internal static ToastHost? Host { get; private set; }

    public static void Show(string? message, ToastKind kind = ToastKind.Normal, TimeSpan? duration = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Show(message, kind, duration));
            return;
        }

        LastMessage = message;
        LastKind = kind;
        Host?.Push(message, kind, duration ?? TimeSpan.FromSeconds(3.2));
    }

    internal static void AttachHost(ToastHost host) => Host = host;

    internal static void DetachHost(ToastHost host)
    {
        if (ReferenceEquals(Host, host)) Host = null;
    }
}
