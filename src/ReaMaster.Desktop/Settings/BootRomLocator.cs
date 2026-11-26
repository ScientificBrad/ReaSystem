using System;
using System.IO;

namespace ReaMaster.Desktop.Settings;

/// <summary>
/// Locates an optional user-supplied Sega Master System BIOS image (bios.sms).
/// Never loads Game Gear BIOS files.
/// </summary>
public static class BootRomLocator
{
    public const string DefaultRelativePath = "BOOTROM/bios.sms";

    public static bool TryLocate(string? configuredPath, out string path)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) &&
            File.Exists(configuredPath) &&
            !configuredPath.EndsWith(".gg", StringComparison.OrdinalIgnoreCase))
        {
            path = Path.GetFullPath(configuredPath);
            return true;
        }

        if (TryWalkUp(AppContext.BaseDirectory, out path))
        {
            return true;
        }

        return TryWalkUp(Environment.CurrentDirectory, out path);
    }

    private static bool TryWalkUp(string startDir, out string path)
    {
        DirectoryInfo? dir = new DirectoryInfo(startDir);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir.FullName, DefaultRelativePath);
            if (File.Exists(candidate))
            {
                path = Path.GetFullPath(candidate);
                return true;
            }
            dir = dir.Parent;
        }

        path = string.Empty;
        return false;
    }
}
