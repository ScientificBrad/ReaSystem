using System;
using System.Diagnostics;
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
using REGameGear.Core.Cartridge;
using REGameGear.Core.Vdp;

namespace REGameGear.App;

public sealed class EmulatorForm : Form
{
    private const double TargetFps = 59.922743;
    private static readonly double FrameTicks = Stopwatch.Frequency / TargetFps;

    private Bitmap _frameBitmap = new(Vdp.Width, Vdp.Height, PixelFormat.Format32bppRgb);
    private int[] _pixelScratch = new int[Vdp.Width * Vdp.Height];
    private readonly short[] _audioScratch = new short[4096];
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly WaveOutAudio _audio;
    private readonly MenuStrip _menuStrip;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private GameGear? _emulator;
    private string? _currentRomPath;
    private bool _paused;
    private bool _muted;
    private bool _useBios = true;
    private double _lastTick;
    private double _accumulator;

    public EmulatorForm(string? initialRomPath = null)
    {
        Text = AppInfo.DisplayName;
        ClientSize = new Size(640, 600);
        MinimumSize = new Size(320, 312);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        DoubleBuffered = true;
        KeyPreview = true;
        AllowDrop = true;

        _menuStrip = BuildMenu();
        MainMenuStrip = _menuStrip;
        Controls.Add(_menuStrip);

        _audio = new WaveOutAudio(Psg.SampleRate);
        _frameTimer = new System.Windows.Forms.Timer { Interval = 4 };
        _frameTimer.Tick += OnFrameTick;

        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            {
                e.Effect = DragDropEffects.Copy;
            }
        };
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                LoadRom(files[0]);
            }
        };

        if (!string.IsNullOrWhiteSpace(initialRomPath) && File.Exists(initialRomPath))
        {
            LoadRom(initialRomPath);
        }
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var fileMenu = new ToolStripMenuItem("&File");
        var optionsMenu = new ToolStripMenuItem("&Options");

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
            ShortcutKeys = Keys.Control | Keys.P
        };
        var exitItem = new ToolStripMenuItem("E&xit", null, (_, _) => Close());

        fileMenu.DropDownItems.AddRange(new ToolStripItem[] { openItem, resetItem, pauseItem, new ToolStripSeparator(), exitItem });

        var muteItem = new ToolStripMenuItem("&Mute Audio") { CheckOnClick = true, ShortcutKeys = Keys.Control | Keys.M };
        muteItem.CheckedChanged += (_, _) => _muted = muteItem.Checked;

        var biosItem = new ToolStripMenuItem("Use &BIOS ROM") { CheckOnClick = true, Checked = true };
        biosItem.CheckedChanged += (_, _) => _useBios = biosItem.Checked;

        optionsMenu.DropDownItems.AddRange(new ToolStripItem[] { muteItem, biosItem });

        menu.Items.Add(fileMenu);
        menu.Items.Add(optionsMenu);
        return menu;
    }

    private void OpenRomDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Game Gear / SMS ROMs (*.gg;*.sms;*.bin)|*.gg;*.sms;*.bin|All files (*.*)|*.*",
            Title = "Open Game Gear ROM"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadRom(dialog.FileName);
        }
    }

    public void LoadRom(string romPath)
    {
        SaveSram();
        byte[] rom = File.ReadAllBytes(romPath);
        bool isSms = string.Equals(Path.GetExtension(romPath), ".sms", StringComparison.OrdinalIgnoreCase);
        bool isSmsBios = isSms && Path.GetFileName(romPath).Contains("[BIOS]", StringComparison.OrdinalIgnoreCase);

        if (isSmsBios)
        {
            _emulator = new GameGear(rom, (ICartridge?)null, skipBootRom: false, smsMode: true);
        }
        else
        {
            byte[]? bios = !isSms && _useBios && BootRomLocator.TryLocate(out string biosPath) ? File.ReadAllBytes(biosPath) : null;
            _emulator = new GameGear(bios, rom, skipBootRom: bios is null, smsMode: isSms);
        }
        _currentRomPath = romPath;
        LoadSram();

        int w = _emulator.Vdp.ScreenWidth;
        int h = _emulator.Vdp.ScreenHeight;
        if (_frameBitmap.Width != w || _frameBitmap.Height != h)
        {
            _frameBitmap.Dispose();
            _frameBitmap = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            _pixelScratch = new int[w * h];
        }

        _paused = false;
        _lastTick = _clock.ElapsedTicks;
        _accumulator = 0;
        Text = $"{AppInfo.DisplayName} - {Path.GetFileName(romPath)}";
        _frameTimer.Start();
        Invalidate();
    }

    private void LoadSram()
    {
        if (_currentRomPath is null || _emulator?.Cartridge is not SegaCartridge sega)
        {
            return;
        }

        string savPath = Path.ChangeExtension(_currentRomPath, ".sav");
        if (File.Exists(savPath))
        {
            byte[] data = File.ReadAllBytes(savPath);
            Buffer.BlockCopy(data, 0, sega.Sram, 0, Math.Min(data.Length, sega.Sram.Length));
        }
    }

    private void SaveSram()
    {
        if (_currentRomPath is null || _emulator?.Cartridge is not SegaCartridge sega)
        {
            return;
        }

        bool hasData = false;
        for (int i = 0; i < sega.Sram.Length; i++)
        {
            if (sega.Sram[i] != 0)
            {
                hasData = true;
                break;
            }
        }

        if (hasData)
        {
            File.WriteAllBytes(Path.ChangeExtension(_currentRomPath, ".sav"), sega.Sram);
        }
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_emulator is null || _paused)
        {
            _lastTick = _clock.ElapsedTicks;
            return;
        }

        double now = _clock.ElapsedTicks;
        double delta = now - _lastTick;
        _lastTick = now;
        _accumulator = Math.Min(_accumulator + delta, FrameTicks * 3);

        bool rendered = false;
        while (_accumulator >= FrameTicks)
        {
            _accumulator -= FrameTicks;
            _emulator.RunFrame();
            int count = _emulator.Psg.DrainSamples(_audioScratch);
            if (!_muted && count > 0)
            {
                _audio.Submit(_audioScratch.AsSpan(0, count));
            }
            rendered = true;
        }

        if (rendered)
        {
            UpdateBitmap(_emulator.Vdp.ActiveFramebuffer, _emulator.Vdp.ScreenWidth, _emulator.Vdp.ScreenHeight);
            Invalidate();
        }
    }

    private void UpdateBitmap(uint[] framebuffer, int width, int height)
    {
        var rect = new Rectangle(0, 0, width, height);
        BitmapData data = _frameBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            Buffer.BlockCopy(framebuffer, 0, _pixelScratch, 0, framebuffer.Length * sizeof(uint));
            Marshal.Copy(_pixelScratch, 0, data.Scan0, _pixelScratch.Length);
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
            string msg = "ReaGear - Sega Game Gear Emulator\n\nFile -> Open ROM (Ctrl+O) or drag and drop a .gg / .sms ROM\n\nControls: Arrows = D-Pad | Z = Button 1 | X = Button 2 | Enter = Start/Pause | Ctrl+P = Pause | Ctrl+M = Mute";
            e.Graphics.DrawString(msg, Font, brush, new RectangleF(0, top, availW, availH), format);
            return;
        }

        int screenW = _emulator.Vdp.ScreenWidth;
        int screenH = _emulator.Vdp.ScreenHeight;
        float scale = Math.Min((float)availW / screenW, (float)availH / screenH);
        int drawW = Math.Max(1, (int)(screenW * scale));
        int drawH = Math.Max(1, (int)(screenH * scale));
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
                if (_emulator.Vdp.IsSmsMode)
                {
                    if (pressed)
                    {
                        _emulator.Cpu.RequestNmi();
                    }
                }
                else
                {
                    _emulator.Input.Start = pressed;
                }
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

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSram();
        base.OnFormClosing(e);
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
