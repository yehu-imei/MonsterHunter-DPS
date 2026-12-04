using HunterPie.Core.Client;
using HunterPie.Core.Client.Configuration.Enums;
using Newtonsoft.Json;
using System.IO;

namespace HunterPie.DPS.Config;

/// <summary>
/// Persisted configuration for the lightweight DPS overlay window.
/// </summary>
public sealed class DpsOverlayConfig
{
    private static string FilePath => ClientInfo.GetPathFor("dps-config.json");

    public double Width { get; set; } = 236;
    public double Left { get; set; } = 12;
    public double Top { get; set; } = 400;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public double BackgroundOpacity { get; set; } = 0.8;
    public bool ShowOnlySelf { get; set; } = false;
    public bool IncludeCompanions { get; set; } = true;
    public bool BlurNames { get; set; } = false;
    public bool HighlightMyself { get; set; } = false;
    public DPSCalculationStrategy DpsStrategy { get; set; } = DPSCalculationStrategy.RelativeToFirstHit;
    public double PollingRateMs { get; set; } = 50.0;
    public string ToggleVisibilityHotkey { get; set; } = "Ctrl+Alt+O";
    public string ToggleDragModeHotkey { get; set; } = "Home";

    public string ColorSelf { get; set; } = "#FFA74FFF";
    public string ColorSlot1 { get; set; } = "#FFF24891";
    public string ColorSlot2 { get; set; } = "#FF50C5B7";
    public string ColorSlot3 { get; set; } = "#FF49CFF5";
    public string ColorSlot4 { get; set; } = "#FFFF8040";
    public string ColorNpc { get; set; } = "#FFEBD5FF";

    public static DpsOverlayConfig Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                DpsOverlayConfig? loaded = JsonConvert.DeserializeObject<DpsOverlayConfig>(json);
                if (loaded is not null)
                    return loaded;
            }
        }
        catch
        {
            // Fall back to defaults if config file is corrupted.
        }

        var config = new DpsOverlayConfig();
        config.Save();
        return config;
    }

    public void Save()
    {
        try
        {
            string json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Ignore transient IO failures during drag/save.
        }
    }

    public string ResolveColor(int? slot, bool isSelf)
    {
        if (isSelf)
            return ColorSelf;

        return slot switch
        {
            0 => ColorSlot1,
            1 => ColorSlot2,
            2 => ColorSlot3,
            3 => ColorSlot4,
            _ => ColorNpc
        };
    }
}
