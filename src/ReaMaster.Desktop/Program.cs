using System;
using System.Windows.Forms;

namespace ReaMaster.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string? initialRom = args.Length > 0 ? args[0] : null;
        Application.Run(new EmulatorForm(initialRom));
    }
}
