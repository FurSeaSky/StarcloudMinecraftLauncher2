namespace Starcloud.UI.Host.Services;

internal static class UiMotion
{
    public const int MinSpeed = 1;
    public const int MaxSpeed = 5;
    private static int _speed = MinSpeed;

    public static int Speed => Volatile.Read(ref _speed);

    public static void Configure(int speed) => Volatile.Write(ref _speed, Math.Clamp(speed, MinSpeed, MaxSpeed));

    public static TimeSpan Scale(TimeSpan duration) => TimeSpan.FromTicks(duration.Ticks * Speed);
}
