using System;
using System.Windows.Forms;

namespace REGameGear.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string? romPath = args.Length > 0 ? args[0] : null;
        Application.Run(new EmulatorForm(romPath));
    }
}
