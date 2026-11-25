using System.Drawing;
using System.Windows.Forms;
using REGameGear.Core.Peripherals;

namespace REGameGear.App;

public sealed class EmulatorForm : Form
{
    private readonly Label statusLabel;
    private readonly GameGearInput input = new();

    public EmulatorForm()
    {
        Text = AppInfo.DisplayName;
        ClientSize = new Size(640, 576);
        MinimumSize = new Size(320, 288);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        statusLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Text = "ReaGear skeleton — no ROM loaded.",
            TextAlign = ContentAlignment.MiddleCenter
        };

        Controls.Add(statusLabel);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (SetInput(e.KeyCode, true))
        {
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        if (SetInput(e.KeyCode, false))
        {
            e.Handled = true;
        }
    }

    private bool SetInput(Keys key, bool pressed)
    {
        switch (key)
        {
            case Keys.Enter:
                input.Start = pressed;
                return true;
            case Keys.Up:
                input.Up = pressed;
                return true;
            case Keys.Down:
                input.Down = pressed;
                return true;
            case Keys.Left:
                input.Left = pressed;
                return true;
            case Keys.Right:
                input.Right = pressed;
                return true;
            case Keys.Z:
                input.Button1 = pressed;
                return true;
            case Keys.X:
                input.Button2 = pressed;
                return true;
            default:
                return false;
        }
    }
}
