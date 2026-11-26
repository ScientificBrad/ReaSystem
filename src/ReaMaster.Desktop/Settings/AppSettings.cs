using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ReaMaster.Core;

namespace ReaMaster.Desktop.Settings;

public sealed class AppSettings
{
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ReaMaster");
    private static readonly string ConfigPath = Path.Combine(ConfigDir, "settings.json");

    public VideoStandard VideoStandard { get; set; } = VideoStandard.Ntsc;
    public bool AutoVideoStandard { get; set; } = true;
    public SmsModel Model { get; set; } = SmsModel.MasterSystem2;
    public ConsoleRegion Region { get; set; } = ConsoleRegion.Export;
    public bool FmSoundEnabled { get; set; }
    public bool LightPhaserEnabled { get; set; }
    public bool SwapControllerPorts { get; set; }
    public bool UseBios { get; set; }
    public string? BiosPath { get; set; }
    public bool IntegerScaling { get; set; }
    public bool CorrectAspectRatio { get; set; } = true;
    public bool CropLeftOverscan { get; set; } = true;
    public bool ShowFps { get; set; } = true;
    public bool Muted { get; set; }
    public int VolumePercent { get; set; } = 85;
    public List<string> RecentRoms { get; set; } = new();

    public HardwareConfig ToHardwareConfig() =>
        new(VideoStandard, Model, Region, FmSoundEnabled);

    public void AddRecentRom(string path)
    {
        string full = Path.GetFullPath(path);
        RecentRoms.RemoveAll(r => string.Equals(r, full, StringComparison.OrdinalIgnoreCase));
        RecentRoms.Insert(0, full);
        if (RecentRoms.Count > 10)
        {
            RecentRoms.RemoveRange(10, RecentRoms.Count - 10);
        }
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
        }
    }
}
