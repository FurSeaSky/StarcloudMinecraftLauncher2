using System.Text.Json.Serialization;

namespace Starcloud.UI.Host.Services;

// TODO(frontend): 由 Zygote 下发的真实设置填充；字段名沿用原 launcher.settings.json 以便后续直连。
public sealed class LauncherSettings
{
    [JsonPropertyName("dot_minecraft")] public string DotMinecraft { get; set; } = "";
    [JsonPropertyName("theme")] public string Theme { get; set; } = "system";
    [JsonPropertyName("ui_motion_level")] public string UiMotionLevel { get; set; } = "";
    [JsonPropertyName("background_mode")] public string BackgroundMode { get; set; } = "none";
    [JsonPropertyName("background_image_path")] public string? BackgroundImagePath { get; set; }
    [JsonPropertyName("background_fit")] public string BackgroundFit { get; set; } = "fill";
    [JsonPropertyName("background_image_opacity")] public double BackgroundImageOpacity { get; set; } = 0.7;
    [JsonPropertyName("background_blur_radius")] public double BackgroundBlurRadius { get; set; } = 24;
    [JsonPropertyName("background_mask_opacity")] public double? BackgroundMaskOpacity { get; set; }
    [JsonPropertyName("background_follow_theme")] public bool BackgroundFollowTheme { get; set; } = true;
    [JsonPropertyName("card_surface_opacity")] public double? CardSurfaceOpacity { get; set; }
    [JsonPropertyName("account_skin_hint_shown")] public bool AccountSkinHintShown { get; set; }
    [JsonPropertyName("home_versions_collapsed")] public bool HomeVersionsCollapsed { get; set; }
    [JsonPropertyName("home_account_collapsed")] public bool HomeAccountCollapsed { get; set; }
    [JsonPropertyName("language")] public string Language { get; set; } = "zh_CN";
    [JsonPropertyName("default_window_width")] public int? DefaultWindowWidth { get; set; } = 854;
    [JsonPropertyName("default_window_height")] public int? DefaultWindowHeight { get; set; } = 480;
    [JsonPropertyName("default_fullscreen")] public bool DefaultFullscreen { get; set; }

    public string? ResolvedBackgroundPath() =>
        string.IsNullOrWhiteSpace(BackgroundImagePath) ? null : BackgroundImagePath;
}
