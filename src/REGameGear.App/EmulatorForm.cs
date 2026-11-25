using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using REGameGear.App.Audio;
using REGameGear.App.Settings;
using REGameGear.Core;
using REGameGear.Core.Audio;
using REGameGear.Core.Vdp;

namespace REGameGear.App;

public sealed class EmulatorForm : Form
{
    private readonly Bitmap _frameBitmap = new(Vdp.Width, Vdp.Height, PixelFormat.Format32bppRgb);
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly WaveOutAudio _audio;
    private readonly short[] _audioScratch = new short[4096];
    private readonly MenuStrip _menuStrip;
    private GameGear? _emulator;
    private bool _paused;

    public EmulatorForm(string? initialRomPath = null)
    {
        Text = AppInfo.DisplayName;
        ClientSize = new Size(640, 600);
        MinimumSize = new Size(320, 312);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        DoubleBuffered = true;
        KeyPreview = true;

        _menuStrip = BuildMenu();
        MainMenuStrip = _menuStrip;
        Controls.Add(_menuStrip);

        _audio = new WaveOutAudio(Psg.SampleRate);
        _frameTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _frameTimer.Tick += OnFrameTick;

        if (!string.IsNullOrWhiteSpace(initialRomPath) && File.Exists(initialRomPath))
        {
            LoadRom(initialRomPath);
        }
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var fileMenu = new ToolStripMenuItem("&File");

        var openItem = new ToolStripMenuItem("&Open ROM...", null, (_, _) => OpenRomDialog())
        {
            ShortcutKeys = Keys.Control | Keys.O
        };
        var resetItem = new ToolStripMenuItem("&Reset", null, (_, _) => _emulator?.Reset())
        {
            ShortcutKeys = Keys.Control | Keys.R
        };
        var pauseItem = new ToolStripMenuItem("&Pause / Resume", null, (_, _) => _paused = !_paused)
        {
            ShortcutKeys = Keys.P
        };
        var exitItem = new ToolStripMenuItem("E&xit", null, (_, _) => Close());

        fileMenu.DropDownItems.AddRange(new ToolStripItem[] { openItem, resetItem, pauseItem, new ToolStripSeparator(), exitItem });
        menu.Items.Add(fileMenu);
        return menu;
    }

    private void OpenRomDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Game Gear ROMs (*.gg;*.sms;*.bin)|*.gg;*.sms;*.bin|All files (*.*)|*.*",
            Title = "Open Game Gear ROM"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadRom(dialog.FileName);
        }
    }

    public void LoadRom(string romPath)
    {
        byte[] rom = File.ReadAllBytes(romPath);
        byte[]? bios = BootRomLocator.TryLocate(out string biosPath) ? File.ReadAllBytes(biosPath) : null;
        _emulator = new GameGear(bios, rom, skipBootRom: bios is null);
        _paused = false;
        Text = $"{AppInfo.DisplayName} - {Path.GetFileName(romPath)}";
        _frameTimer.Start();
        Invalidate();
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_emulator is null || _paused)
        {
            return;
        }

        _emulator.RunFrame();
        UpdateBitmap(_emulator.Framebuffer);

        int count = _emulator.Psg.DrainSamples(_audioScratch);
        if (count > 0)
        {
            _audio.Submit(_audioScratch.AsSpan(0, count));
        }

        Invalidate();
    }

    private void UpdateBitmap(uint[] framebuffer)
    {
        var rect = new Rectangle(0, 0, Vdp.Width, Vdp.Height);
        BitmapData data = _frameBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            int[] raw = new int[framebuffer.Length];
            Buffer.BlockCopy(framebuffer, 0, raw, 0, framebuffer.Length * sizeof(uint));
            Marshal.Copy(raw, 0, data.Scan0, raw.Length);
        }
        finally
        {
            _frameBitmap.UnlockBits(data);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int top = _menuStrip.Height;
        int availW = ClientSize.Width;
        int availH = Math.Max(1, ClientSize.Height - top);

        if (_emulator is null)
        {
            using var brush = new SolidBrush(Color.LightGray);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            e.Graphics.DrawString("File -> Open ROM to start ReaGear", Font, brush, new RectangleF(0, top, availW, availH), format);
            return;
        }

        float scale = Math.Min((float)availW / Vdp.Width, (float)availH / Vdp.Height);
        int drawW = Math.Max(1, (int)(Vdp.Width * scale));
        int drawH = Math.Max(1, (int)(Vdp.Height * scale));
        int drawX = (availW - drawW) / 2;
        int drawY = top + (availH - drawH) / 2;

        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.DrawImage(_frameBitmap, drawX, drawY, drawW, drawH);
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
        if (_emulator is null)
        {
            return false;
        }

        switch (key)
        {
            case Keys.Enter:
                _emulator.Input.Start = pressed;
                return true;
            case Keys.Up:
                _emulator.Input.Up = pressed;
                return true;
            case Keys.Down:
                _emulator.Input.Down = pressed;
                return true;
            case Keys.Left:
                _emulator.Input.Left = pressed;
                return true;
            case Keys.Right:
                _emulator.Input.Right = pressed;
                return true;
            case Keys.Z:
                _emulator.Input.Button1 = pressed;
                return true;
            case Keys.X:
                _emulator.Input.Button2 = pressed;
                return true;
            default:
                return false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frameTimer.Stop();
            _frameTimer.Dispose();
            _audio.Dispose();
            _frameBitmap.Dispose();
        }
        base.Dispose(disposing);
    }
}
