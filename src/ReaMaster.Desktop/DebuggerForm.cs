using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ReaMaster.Core;
using ReaMaster.Core.Vdp;

namespace ReaMaster.Desktop;

/// <summary>
/// Live Z80A CPU, Sega VDP, CRAM palette, and Memory inspector for ReaMaster.
/// </summary>
public sealed class DebuggerForm : Form
{
    private readonly Func<MasterSystem?> _getEmulator;
    private readonly Action _onStep;
    private readonly Action _onStepFrame;
    private readonly TextBox _cpuBox;
    private readonly TextBox _vdpBox;
    private readonly Panel _cramPanel;
    private readonly System.Windows.Forms.Timer _refreshTimer;

    public DebuggerForm(Func<MasterSystem?> getEmulator, Action onStep, Action onStepFrame)
    {
        _getEmulator = getEmulator;
        _onStep = onStep;
        _onStepFrame = onStepFrame;

        Text = "ReaMaster Debugger";
        ClientSize = new Size(540, 440);
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(24, 24, 28);
        ForeColor = Color.Gainsboro;

        var monoFont = new Font("Consolas", 9.5f);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            Padding = new Padding(6, 4, 6, 4)
        };

        var stepBtn = new Button { Text = "Step Instruction", AutoSize = true, FlatStyle = FlatStyle.System };
        stepBtn.Click += (_, _) => { _onStep(); RefreshView(); };

        var frameBtn = new Button { Text = "Step Frame", AutoSize = true, FlatStyle = FlatStyle.System };
        frameBtn.Click += (_, _) => { _onStepFrame(); RefreshView(); };

        var refreshBtn = new Button { Text = "Refresh", AutoSize = true, FlatStyle = FlatStyle.System };
        refreshBtn.Click += (_, _) => RefreshView();

        buttonPanel.Controls.AddRange(new Control[] { stepBtn, frameBtn, refreshBtn });

        _cpuBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Font = monoFont,
            BackColor = Color.FromArgb(18, 18, 22),
            ForeColor = Color.LightGreen,
            Dock = DockStyle.Top,
            Height = 140,
            BorderStyle = BorderStyle.FixedSingle
        };

        _vdpBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Font = monoFont,
            BackColor = Color.FromArgb(18, 18, 22),
            ForeColor = Color.LightSkyBlue,
            Dock = DockStyle.Top,
            Height = 140,
            BorderStyle = BorderStyle.FixedSingle
        };

        _cramPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            Padding = new Padding(8)
        };
        _cramPanel.Paint += OnPaintCram;

        Controls.Add(_cramPanel);
        Controls.Add(_vdpBox);
        Controls.Add(_cpuBox);
        Controls.Add(buttonPanel);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 120 };
        _refreshTimer.Tick += (_, _) => RefreshView();
        _refreshTimer.Start();
        RefreshView();
    }

    public void RefreshView()
    {
        MasterSystem? sms = _getEmulator();
        if (sms is null)
        {
            _cpuBox.Text = "No ROM loaded.";
            _vdpBox.Text = string.Empty;
            _cramPanel.Invalidate();
            return;
        }

        var cpu = sms.Cpu;
        var sbCpu = new StringBuilder();
        sbCpu.AppendLine($"Z80A CPU  | Cycles: {sms.TotalCycles:N0} | Standard: {sms.Config.VideoStandard} ({sms.Config.FrameRateHz:F2} Hz)");
        sbCpu.AppendLine($"AF={cpu.AF:X4}  BC={cpu.BC:X4}  DE={cpu.DE:X4}  HL={cpu.HL:X4}  IX={cpu.IX:X4}  IY={cpu.IY:X4}");
        sbCpu.AppendLine($"AF'={cpu.AFShadow:X4} BC'={cpu.BCShadow:X4} DE'={cpu.DEShadow:X4} HL'={cpu.HLShadow:X4}");
        sbCpu.AppendLine($"PC={cpu.PC:X4}  SP={cpu.SP:X4}  I={cpu.I:X2}  R={cpu.R:X2}  IM={cpu.InterruptMode}  IFF1={cpu.Iff1} IFF2={cpu.Iff2} HALT={cpu.Halted}");
        sbCpu.Append($"Op@PC: {sms.Memory.Read(cpu.PC):X2} {sms.Memory.Read((ushort)(cpu.PC + 1)):X2} {sms.Memory.Read((ushort)(cpu.PC + 2)):X2} {sms.Memory.Read((ushort)(cpu.PC + 3)):X2}  |  MemCtrl={sms.Memory.MemoryControl:X2} BIOS={sms.Memory.IsBiosMapped}");
        _cpuBox.Text = sbCpu.ToString();

        var vdp = sms.Vdp;
        var sbVdp = new StringBuilder();
        sbVdp.AppendLine($"Sega VDP ({(sms.Config.Model == SmsModel.MasterSystem1 ? "315-5124 SMS1" : "315-5246 SMS2")}) | {Vdp.ScreenWidth}x{vdp.ActiveHeight} | Mode4={vdp.IsMode4}");
        sbVdp.AppendLine($"Line={vdp.CurrentLine}/{vdp.LinesPerFrame}  IRQ={vdp.IrqLine}  Mapper={sms.Cartridge?.MapperType.ToString() ?? "BIOS"}");
        sbVdp.Append("Regs: ");
        for (int i = 0; i < vdp.Registers.Length; i++)
        {
            sbVdp.Append($"R{i}={vdp.Registers[i]:X2} ");
            if (i == 5) sbVdp.AppendLine();
        }
        _vdpBox.Text = sbVdp.ToString();
        _cramPanel.Invalidate();
    }

    private void OnPaintCram(object? sender, PaintEventArgs e)
    {
        MasterSystem? sms = _getEmulator();
        if (sms is null) return;

        using var labelBrush = new SolidBrush(Color.White);
        e.Graphics.DrawString("CRAM (32 x 6-bit RGB222):", Font, labelBrush, 8, 6);

        int swatchW = Math.Max(16, (_cramPanel.ClientSize.Width - 24) / 16);
        int swatchH = 26;
        for (int i = 0; i < 32; i++)
        {
            uint argb = Vdp.ConvertSmsColor(sms.Vdp.Cram[i]);
            int col = i % 16;
            int row = i / 16;
            var rect = new Rectangle(8 + col * swatchW, 28 + row * (swatchH + 6), swatchW - 2, swatchH);
            using var brush = new SolidBrush(Color.FromArgb((int)argb));
            e.Graphics.FillRectangle(brush, rect);
            e.Graphics.DrawRectangle(Pens.DimGray, rect);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
