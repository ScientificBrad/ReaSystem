using System;
using System.IO;

namespace REGameGear.App.Settings;

public static class BootRomLocator
{
    public const string DefaultRelativePath = "BOOTROM/bios.gg";

    public static bool TryLocate(out string path)
    {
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
