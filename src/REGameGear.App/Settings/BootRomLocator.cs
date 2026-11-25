using System;
using System.IO;

namespace REGameGear.App.Settings;

public static class BootRomLocator
{
    public const string DefaultRelativePath = "BOOTROM/bios.gg";

    public static bool TryLocate(out string path)
    {
        if (TryResolve(AppContext.BaseDirectory, out path))
        {
            return true;
        }

        return TryResolve(Environment.CurrentDirectory, out path);
    }

    private static bool TryResolve(string root, out string path)
    {
        path = Path.GetFullPath(Path.Combine(root, DefaultRelativePath));
        return File.Exists(path);
    }
}
