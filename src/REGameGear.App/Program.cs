using System;
using System.Windows.Forms;

namespace REGameGear.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new EmulatorForm());
    }
}
