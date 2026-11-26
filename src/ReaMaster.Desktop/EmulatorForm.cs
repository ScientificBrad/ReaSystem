using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ReaMaster.Core;
using ReaMaster.Core.Audio;
using ReaMaster.Core.Cartridge;
using ReaMaster.Core.Vdp;
using ReaMaster.Desktop.Audio;
using ReaMaster.Desktop.Input;
using ReaMaster.Desktop.Settings;

namespace ReaMaster.Desktop;

public sealed class EmulatorForm : Form
{
    private readonly AppSettings _settings;
    private readonly WaveOutAudio _audio;
    private readonly XInputPoller _xinput = new();
    private readonly MenuStrip _menuStrip;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly short[] _audioScratch = new short[4096];
    private readonly object _emuLock = new();
    private readonly object _frameLock = new();
    private readonly uint[] _presentBuffer = new uint[Vdp.ScreenWidth * Vdp.MaxScreenHeight];
    private int _presentWidth = Vdp.ScreenWidth;
    private int _presentHeight = Vdp.DefaultScreenHeight;
    private bool _presentLeftMasked;
    private Rectangle _lastDrawRect;
    private int _lastSrcX;
    private volatile bool _frameDirty;
    private int _paintPending;
    private volatile bool _running = true;
    private Thread? _emuThread;

    private Bitmap _frameBitmap = new(Vdp.ScreenWidth, Vdp.DefaultScreenHeight, PixelFormat.Format32bppRgb);
    private int[] _pixelScratch = new int[Vdp.ScreenWidth * Vdp.DefaultScreenHeight];

    private MasterSystem? _emulator;
    private RomInspectionResult? _romInfo;
    private DebuggerForm? _debuggerForm;
    private ToolStripMenuItem _recentMenu = null!;
    private ToolStripMenuItem _ntscItem = null!;
    private ToolStripMenuItem _palItem = null!;
    private string? _currentRomPath;

    private bool _paused;
    private bool _fullscreen;
    private FormWindowState _prevWindowState;
    private FormBorderStyle _prevBorderStyle;
    private Rectangle _prevBounds;

    // Keyboard state tracked separately so keyboard and XInput can be combined cleanly
    private bool _kbUp, _kbDown, _kbLeft, _kbRight, _kbBtn1, _kbBtn2;
    private bool _kbP2Up, _kbP2Down, _kbP2Left, _kbP2Right, _kbP2Btn1, _kbP2Btn2;

    private double _lastTick;
    private double _accumulator;
    private int _fpsCounter;
    private double _fpsTimer;
    private double _currentFps;

    public EmulatorForm(string? initialRomPath = null)
    {
        timeBeginPeriod(1);

        _settings = AppSettings.Load();

        Text = AppInfo.DisplayName;
        Icon = CreateSmsIcon();
        ClientSize = new Size(768, 604);
        MinimumSize = new Size(320, 268);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;
        KeyPreview = true;
        AllowDrop = true;

        _menuStrip = BuildMenu();
        MainMenuStrip = _menuStrip;
        Controls.Add(_menuStrip);

        _audio = new WaveOutAudio(Psg.SampleRate)
        {
            Volume = _settings.VolumePercent / 100f
        };

        _emuThread = new Thread(EmulationLoop)
        {
            IsBackground = true,
            Name = "ReaMaster Emulation Loop",
            Priority = ThreadPriority.AboveNormal
        };
        _emuThread.Start();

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

    private static Icon CreateSmsIcon()
    {
        using var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(20, 20, 24));
            using var gridPen = new Pen(Color.FromArgb(65, 65, 75), 1);
            for (int i = 4; i < 32; i += 6)
            {
                g.DrawLine(gridPen, i, 2, i, 29);
                g.DrawLine(gridPen, 2, i, 29, i);
            }
            using var redBrush = new SolidBrush(Color.FromArgb(220, 32, 38));
            g.FillRectangle(redBrush, 3, 21, 26, 6);
            using var borderPen = new Pen(Color.Silver, 2);
            g.DrawRectangle(borderPen, 1, 1, 29, 29);
        }
        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();

        // File menu
        var fileMenu = new ToolStripMenuItem("&File");
        var openItem = new ToolStripMenuItem("&Open ROM...", null, (_, _) => OpenRomDialog()) { ShortcutKeys = Keys.Control | Keys.O };
        _recentMenu = new ToolStripMenuItem("Recent &Games");
        RebuildRecentMenu();

        var saveStateItem = new ToolStripMenuItem("&Save State", null, (_, _) => SaveStateQuick()) { ShortcutKeys = Keys.F5 };
        var loadStateItem = new ToolStripMenuItem("&Load State", null, (_, _) => LoadStateQuick()) { ShortcutKeys = Keys.F7 };
        var screenshotItem = new ToolStripMenuItem("Capture &Screenshot", null, (_, _) => CaptureScreenshot()) { ShortcutKeys = Keys.F12 };
        var exitItem = new ToolStripMenuItem("E&xit", null, (_, _) => Close());

        fileMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            openItem, _recentMenu, new ToolStripSeparator(),
            saveStateItem, loadStateItem, screenshotItem, new ToolStripSeparator(),
            exitItem
        });

        // System menu
        var systemMenu = new ToolStripMenuItem("&System");
        var pauseItem = new ToolStripMenuItem("&Pause / Resume Emulation", null, (_, _) => _paused = !_paused) { ShortcutKeys = Keys.Control | Keys.P };
        var consolePauseItem = new ToolStripMenuItem("Console Pa&use Button (NMI)", null, (_, _) => _emulator?.PressPause()) { ShortcutKeys = Keys.Control | Keys.Enter };
        var resetItem = new ToolStripMenuItem("&Reset Console", null, (_, _) => { lock (_emuLock) { _emulator?.Reset(); } }) { ShortcutKeys = Keys.Control | Keys.R };

        _ntscItem = new ToolStripMenuItem("NTSC (60 Hz)") { Checked = _settings.VideoStandard == VideoStandard.Ntsc };
        _palItem = new ToolStripMenuItem("PAL (50 Hz)") { Checked = _settings.VideoStandard == VideoStandard.Pal };
        var autoStdItem = new ToolStripMenuItem("Auto-Select PAL/NTSC by Region") { CheckOnClick = true, Checked = _settings.AutoVideoStandard };
        autoStdItem.CheckedChanged += (_, _) => { _settings.AutoVideoStandard = autoStdItem.Checked; _settings.Save(); };
        _ntscItem.Click += (_, _) =>
        {
            _settings.VideoStandard = VideoStandard.Ntsc;
            _ntscItem.Checked = true;
            _palItem.Checked = false;
            ApplyHardwareChange();
        };
        _palItem.Click += (_, _) =>
        {
            _settings.VideoStandard = VideoStandard.Pal;
            _ntscItem.Checked = false;
            _palItem.Checked = true;
            ApplyHardwareChange();
        };

        var sms1Item = new ToolStripMenuItem("Master System I (315-5124)") { Checked = _settings.Model == SmsModel.MasterSystem1 };
        var sms2Item = new ToolStripMenuItem("Master System II (315-5246)") { Checked = _settings.Model == SmsModel.MasterSystem2 };
        sms1Item.Click += (_, _) =>
        {
            _settings.Model = SmsModel.MasterSystem1;
            sms1Item.Checked = true;
            sms2Item.Checked = false;
            ApplyHardwareChange();
        };
        sms2Item.Click += (_, _) =>
        {
            _settings.Model = SmsModel.MasterSystem2;
            sms1Item.Checked = false;
            sms2Item.Checked = true;
            ApplyHardwareChange();
        };

        var exportItem = new ToolStripMenuItem("Region: Export (US/EU)") { Checked = _settings.Region == ConsoleRegion.Export };
        var japanItem = new ToolStripMenuItem("Region: Japan") { Checked = _settings.Region == ConsoleRegion.Japan };
        exportItem.Click += (_, _) =>
        {
            _settings.Region = ConsoleRegion.Export;
            exportItem.Checked = true;
            japanItem.Checked = false;
            ApplyHardwareChange();
        };
        japanItem.Click += (_, _) =>
        {
            _settings.Region = ConsoleRegion.Japan;
            exportItem.Checked = false;
            japanItem.Checked = true;
            ApplyHardwareChange();
        };

        var fmItem = new ToolStripMenuItem("Japanese YM2413 FM Sound") { CheckOnClick = true, Checked = _settings.FmSoundEnabled };
        fmItem.CheckedChanged += (_, _) => { _settings.FmSoundEnabled = fmItem.Checked; ApplyHardwareChange(); };

        var phaserItem = new ToolStripMenuItem("&Light Phaser (Mouse on Port 1)") { CheckOnClick = true, Checked = _settings.LightPhaserEnabled, ShortcutKeys = Keys.Control | Keys.L };
        phaserItem.CheckedChanged += (_, _) =>
        {
            _settings.LightPhaserEnabled = phaserItem.Checked;
            _settings.Save();
            Cursor = _settings.LightPhaserEnabled ? Cursors.Cross : Cursors.Default;
            lock (_emuLock)
            {
                if (_emulator is not null) _emulator.Input.LightPhaserEnabled = _settings.LightPhaserEnabled;
            }
            Invalidate();
        };

        var swapPortsItem = new ToolStripMenuItem("Swap Controller Ports (P1 <-> P2)") { CheckOnClick = true, Checked = _settings.SwapControllerPorts };
        swapPortsItem.CheckedChanged += (_, _) => { _settings.SwapControllerPorts = swapPortsItem.Checked; _settings.Save(); };

        var biosItem = new ToolStripMenuItem("Use Master System &BIOS") { CheckOnClick = true, Checked = _settings.UseBios };
        biosItem.CheckedChanged += (_, _) => { _settings.UseBios = biosItem.Checked; _settings.Save(); };
        var selectBiosItem = new ToolStripMenuItem("Select BIOS Image...", null, (_, _) => SelectBiosDialog());

        systemMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            pauseItem, consolePauseItem, resetItem, new ToolStripSeparator(),
            _ntscItem, _palItem, autoStdItem, new ToolStripSeparator(),
            sms1Item, sms2Item, new ToolStripSeparator(),
            exportItem, japanItem, fmItem, phaserItem, swapPortsItem, new ToolStripSeparator(),
            biosItem, selectBiosItem
        });

        // Video menu
        var videoMenu = new ToolStripMenuItem("&Video");
        var fullscreenItem = new ToolStripMenuItem("&Fullscreen", null, (_, _) => ToggleFullscreen()) { ShortcutKeys = Keys.F11 };
        var intScaleItem = new ToolStripMenuItem("&Integer Scaling") { CheckOnClick = true, Checked = _settings.IntegerScaling };
        intScaleItem.CheckedChanged += (_, _) => { _settings.IntegerScaling = intScaleItem.Checked; _settings.Save(); Invalidate(); };
        var aspectItem = new ToolStripMenuItem("4:3 &Aspect Ratio Correction") { CheckOnClick = true, Checked = _settings.CorrectAspectRatio };
        aspectItem.CheckedChanged += (_, _) => { _settings.CorrectAspectRatio = aspectItem.Checked; _settings.Save(); Invalidate(); };
        var cropLeftItem = new ToolStripMenuItem("Crop &Left 8-Pixel Border") { CheckOnClick = true, Checked = _settings.CropLeftOverscan };
        cropLeftItem.CheckedChanged += (_, _) => { _settings.CropLeftOverscan = cropLeftItem.Checked; _settings.Save(); Invalidate(); };
        var fpsItem = new ToolStripMenuItem("Show &FPS") { CheckOnClick = true, Checked = _settings.ShowFps };
        fpsItem.CheckedChanged += (_, _) => { _settings.ShowFps = fpsItem.Checked; _settings.Save(); UpdateTitle(); };

        videoMenu.DropDownItems.AddRange(new ToolStripItem[] { fullscreenItem, intScaleItem, aspectItem, cropLeftItem, fpsItem });

        // Audio menu
        var audioMenu = new ToolStripMenuItem("&Audio");
        var muteItem = new ToolStripMenuItem("&Mute Audio") { CheckOnClick = true, Checked = _settings.Muted, ShortcutKeys = Keys.Control | Keys.M };
        muteItem.CheckedChanged += (_, _) => { _settings.Muted = muteItem.Checked; _settings.Save(); };
        var volUpItem = new ToolStripMenuItem("Volume &Up (+10%)", null, (_, _) => AdjustVolume(10));
        var volDownItem = new ToolStripMenuItem("Volume &Down (-10%)", null, (_, _) => AdjustVolume(-10));
        audioMenu.DropDownItems.AddRange(new ToolStripItem[] { muteItem, volUpItem, volDownItem });

        // Tools menu
        var toolsMenu = new ToolStripMenuItem("&Tools");
        var controlsItem = new ToolStripMenuItem("&Controller Info...", null, (_, _) => ShowControlsInfo());
        var debuggerItem = new ToolStripMenuItem("&Debugger...", null, (_, _) => OpenDebugger()) { ShortcutKeys = Keys.F9 };
        toolsMenu.DropDownItems.AddRange(new ToolStripItem[] { controlsItem, debuggerItem });

        menu.Items.AddRange(new ToolStripItem[] { fileMenu, systemMenu, videoMenu, audioMenu, toolsMenu });
        return menu;
    }

    private void RebuildRecentMenu()
    {
        _recentMenu.DropDownItems.Clear();
        if (_settings.RecentRoms.Count == 0)
        {
            _recentMenu.DropDownItems.Add(new ToolStripMenuItem("(None)") { Enabled = false });
            return;
        }

        foreach (string path in _settings.RecentRoms)
        {
            string captured = path;
            var item = new ToolStripMenuItem(Path.GetFileName(captured)) { ToolTipText = captured };
            item.Click += (_, _) => LoadRom(captured);
            _recentMenu.DropDownItems.Add(item);
        }
    }

    private void ApplyHardwareChange()
    {
        _settings.Save();
        if (_currentRomPath is not null && File.Exists(_currentRomPath))
        {
            LoadRom(_currentRomPath, allowAutoStandard: false);
        }
    }

    private void AdjustVolume(int delta)
    {
        _settings.VolumePercent = Math.Clamp(_settings.VolumePercent + delta, 0, 100);
        _audio.Volume = _settings.VolumePercent / 100f;
        _settings.Save();
    }

    private void SelectBiosDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Master System BIOS (*.sms;*.bin)|*.sms;*.bin|All files (*.*)|*.*",
            Title = "Select Sega Master System BIOS"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _settings.BiosPath = dialog.FileName;
            _settings.UseBios = true;
            _settings.Save();
        }
    }

    private void OpenRomDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Sega Master System ROMs (*.sms;*.zip)|*.sms;*.zip|All files (*.*)|*.*",
            Title = "Open Sega Master System ROM"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadRom(dialog.FileName);
        }
    }

    public void LoadRom(string romPath, bool allowAutoStandard = true)
    {
        try
        {
            SaveSram();
            RomInspectionResult info = RomIdentifier.LoadFromFile(romPath);
            if (allowAutoStandard && _settings.AutoVideoStandard)
            {
                string fname = Path.GetFileName(romPath);
                bool isPalRegion = fname.Contains("(Europe)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(PAL)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(Australia)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(UK)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(Germany)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(France)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(Spain)", StringComparison.OrdinalIgnoreCase)
                    || fname.Contains("(Italy)", StringComparison.OrdinalIgnoreCase);
                _settings.VideoStandard = isPalRegion ? VideoStandard.Pal : VideoStandard.Ntsc;
                _ntscItem.Checked = _settings.VideoStandard == VideoStandard.Ntsc;
                _palItem.Checked = _settings.VideoStandard == VideoStandard.Pal;
            }
            HardwareConfig config = _settings.ToHardwareConfig();

            lock (_emuLock)
            {
                if (info.IsBiosImage)
                {
                    _emulator = new MasterSystem(info.RomData, (ICartridge?)null, config, skipBootRom: false);
                }
                else
                {
                    byte[]? bios = _settings.UseBios && BootRomLocator.TryLocate(_settings.BiosPath, out string biosPath)
                        ? File.ReadAllBytes(biosPath)
                        : null;
                    ICartridge cart = CartridgeFactory.CreateFromInspection(info);
                    _emulator = new MasterSystem(bios, cart, config, skipBootRom: bios is null);
                }

                _romInfo = info;
                _emulator.Input.LightPhaserEnabled = _settings.LightPhaserEnabled;
                _currentRomPath = romPath;
                _settings.AddRecentRom(romPath);
                _settings.Save();
                RebuildRecentMenu();
                LoadSram();

                EnsureFramebufferSize(_emulator.ScreenWidth, _emulator.ScreenHeight);

                _paused = false;
                _lastTick = _clock.ElapsedTicks;
                _accumulator = 0;
                _fpsCounter = 0;
                _fpsTimer = 0;
            }
            UpdateTitle();
            Invalidate();
        }
        catch (UnsupportedRomException ex)
        {
            MessageBox.Show(this, ex.Message, "Unsupported Cartridge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load ROM:\n{ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EnsureFramebufferSize(int width, int height)
    {
        if (_frameBitmap.Width != width || _frameBitmap.Height != height)
        {
            _frameBitmap.Dispose();
            _frameBitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
            _pixelScratch = new int[width * height];
        }
    }

    private string? GetSramPath() => _currentRomPath is null ? null : Path.ChangeExtension(_currentRomPath, ".sav");
    private string? GetStatePath() => _currentRomPath is null ? null : Path.ChangeExtension(_currentRomPath, ".rms");

    private void LoadSram()
    {
        string? savPath = GetSramPath();
        byte[]? ram = _emulator?.Cartridge?.BatteryRam;
        if (savPath is null || ram is null || !File.Exists(savPath)) return;

        byte[] data = File.ReadAllBytes(savPath);
        Buffer.BlockCopy(data, 0, ram, 0, Math.Min(data.Length, ram.Length));
    }

    private void SaveSram()
    {
        string? savPath = GetSramPath();
        byte[]? ram = _emulator?.Cartridge?.BatteryRam;
        if (savPath is null || ram is null) return;

        bool hasData = false;
        for (int i = 0; i < ram.Length; i++)
        {
            if (ram[i] != 0) { hasData = true; break; }
        }

        if (hasData)
        {
            File.WriteAllBytes(savPath, ram);
        }
    }

    private void SaveStateQuick()
    {
        string? statePath = GetStatePath();
        if (statePath is null) return;
        lock (_emuLock)
        {
            if (_emulator is null) return;
            File.WriteAllBytes(statePath, _emulator.SaveState());
        }
    }

    private void LoadStateQuick()
    {
        string? statePath = GetStatePath();
        if (statePath is null || !File.Exists(statePath)) return;
        lock (_emuLock)
        {
            if (_emulator is null) return;
            _emulator.LoadState(File.ReadAllBytes(statePath));
        }
    }

    private void CaptureScreenshot()
    {
        if (_emulator is null) return;
        string dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);
        string name = $"ReaMaster_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        string path = Path.Combine(dir, name);
        _frameBitmap.Save(path, ImageFormat.Png);
    }

    private void ToggleFullscreen()
    {
        if (!_fullscreen)
        {
            _prevWindowState = WindowState;
            _prevBorderStyle = FormBorderStyle;
            _prevBounds = Bounds;
            _menuStrip.Visible = false;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            _fullscreen = true;
        }
        else
        {
            _menuStrip.Visible = true;
            FormBorderStyle = _prevBorderStyle;
            WindowState = _prevWindowState;
            Bounds = _prevBounds;
            _fullscreen = false;
        }
        Invalidate();
    }

    private void OpenDebugger()
    {
        if (_debuggerForm is null || _debuggerForm.IsDisposed)
        {
            _debuggerForm = new DebuggerForm(
                () => _emulator,
                () => { _emulator?.RunInstruction(); },
                () =>
                {
                    if (_emulator is null) return;
                    _emulator.RunFrame();
                    EnsureFramebufferSize(_emulator.ScreenWidth, _emulator.ScreenHeight);
                    UpdateBitmap(_emulator.Framebuffer, _emulator.ScreenWidth, _emulator.ScreenHeight);
                    Invalidate();
                });
            _debuggerForm.Show(this);
        }
        else
        {
            _debuggerForm.Focus();
        }
    }

    private void ShowControlsInfo()
    {
        string msg =
            "Player 1 (Keyboard / XInput Pad 1):\n" +
            "  D-Pad: Arrow Keys / Left Stick or D-Pad\n" +
            "  Button 1: Z / A or X\n" +
            "  Button 2: X / B\n" +
            "  Console Pause (NMI): Enter / Start\n\n" +
            "Player 2 (Keyboard / XInput Pad 2):\n" +
            "  D-Pad: W A S D\n" +
            "  Button 1: F | Button 2: G\n\n" +
            "Shortcuts:\n" +
            "  Ctrl+O: Open ROM | F5/F7: Save/Load State | F9: Debugger | F11: Fullscreen | F12: Screenshot";
        MessageBox.Show(this, msg, "ReaMaster Controls", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void PollControllers()
    {
        if (_emulator is null) return;

        bool p1Up = _kbUp, p1Down = _kbDown, p1Left = _kbLeft, p1Right = _kbRight, p1B1 = _kbBtn1, p1B2 = _kbBtn2;
        if (_xinput.TryPoll(0, out bool xu, out bool xd, out bool xl, out bool xr, out bool xb1, out bool xb2, out bool pauseEdge))
        {
            p1Up |= xu; p1Down |= xd; p1Left |= xl; p1Right |= xr; p1B1 |= xb1; p1B2 |= xb2;
            if (pauseEdge) _emulator.PressPause();
        }

        bool p2Up = _kbP2Up, p2Down = _kbP2Down, p2Left = _kbP2Left, p2Right = _kbP2Right, p2B1 = _kbP2Btn1, p2B2 = _kbP2Btn2;
        if (_xinput.TryPoll(1, out bool x2u, out bool x2d, out bool x2l, out bool x2r, out bool x2b1, out bool x2b2, out _))
        {
            p2Up |= x2u; p2Down |= x2d; p2Left |= x2l; p2Right |= x2r; p2B1 |= x2b1; p2B2 |= x2b2;
        }

        var dest1 = _settings.SwapControllerPorts ? _emulator.Input.Port2 : _emulator.Input.Port1;
        var dest2 = _settings.SwapControllerPorts ? _emulator.Input.Port1 : _emulator.Input.Port2;

        dest1.Up = p1Up;
        dest1.Down = p1Down;
        dest1.Left = p1Left;
        dest1.Right = p1Right;
        dest1.Button1 = p1B1;
        dest1.Button2 = p1B2;

        dest2.Up = p2Up;
        dest2.Down = p2Down;
        dest2.Left = p2Left;
        dest2.Right = p2Right;
        dest2.Button1 = p2B1;
        dest2.Button2 = p2B2;
    }

    private void EmulationLoop()
    {
        _lastTick = _clock.ElapsedTicks;

        while (_running)
        {
            // Synchronize to Windows Desktop Window Manager VBlank to prevent horizontal tearing
            if (DwmFlush() != 0)
            {
                Thread.Sleep(4);
            }

            if (!_running) break;

            bool rendered = false;
            bool updateFpsTitle = false;

            lock (_emuLock)
            {
                if (_emulator is null || _paused)
                {
                    _lastTick = _clock.ElapsedTicks;
                    continue;
                }

                double targetFps = _emulator.Config.FrameRateHz;
                double frameTicks = Stopwatch.Frequency / targetFps;

                double now = _clock.ElapsedTicks;
                double delta = now - _lastTick;
                _lastTick = now;
                _accumulator = Math.Min(_accumulator + delta, frameTicks * 2);

                PollControllers();

                while (_accumulator >= frameTicks)
                {
                    _accumulator -= frameTicks;
                    _emulator.RunFrame();
                    int count = _emulator.Psg.DrainSamples(_audioScratch);
                    if (!_settings.Muted && count > 0)
                    {
                        _audio.Submit(_audioScratch.AsSpan(0, count));
                    }
                    rendered = true;
                    _fpsCounter++;
                }

                _fpsTimer += delta / Stopwatch.Frequency;
                if (_fpsTimer >= 0.5)
                {
                    _currentFps = _fpsCounter / _fpsTimer;
                    _fpsCounter = 0;
                    _fpsTimer = 0;
                    updateFpsTitle = _settings.ShowFps;
                }

                if (rendered)
                {
                    int w = _emulator.ScreenWidth;
                    int h = _emulator.ScreenHeight;
                    lock (_frameLock)
                    {
                        Buffer.BlockCopy(_emulator.Framebuffer, 0, _presentBuffer, 0, w * h * sizeof(uint));
                        _presentWidth = w;
                        _presentHeight = h;
                        _presentLeftMasked = _emulator.Vdp.IsLeftColumnMasked;
                        _frameDirty = true;
                    }
                }
            }

            if ((rendered || updateFpsTitle) && IsHandleCreated && !IsDisposed)
            {
                if (Interlocked.Exchange(ref _paintPending, 1) == 0)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            Interlocked.Exchange(ref _paintPending, 0);
                            if (IsDisposed) return;
                            if (updateFpsTitle) UpdateTitle();
                            if (rendered) Invalidate();
                        });
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (InvalidOperationException)
                    {
                        break;
                    }
                }
            }
        }
    }

    private void UpdateTitle()
    {
        if (_emulator is null || _currentRomPath is null)
        {
            Text = AppInfo.DisplayName;
            return;
        }

        string std = _emulator.Config.VideoStandard == VideoStandard.Pal ? "PAL" : "NTSC";
        string fpsPart = _settings.ShowFps ? $" | {_currentFps:F1} FPS" : string.Empty;
        string ambig = _romInfo?.Confidence == PlatformConfidence.Ambiguous ? " [Headerless]" : string.Empty;
        Text = $"ReaMaster - {Path.GetFileName(_currentRomPath)} [{std}]{ambig}{fpsPart}";
    }

    private void UpdateBitmap(uint[] framebuffer, int width, int height)
    {
        var rect = new Rectangle(0, 0, width, height);
        BitmapData data = _frameBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            int pixelCount = width * height;
            Buffer.BlockCopy(framebuffer, 0, _pixelScratch, 0, pixelCount * sizeof(uint));
            Marshal.Copy(_pixelScratch, 0, data.Scan0, pixelCount);
        }
        finally
        {
            _frameBitmap.UnlockBits(data);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int top = _menuStrip.Visible ? _menuStrip.Height : 0;
        int availW = ClientSize.Width;
        int availH = Math.Max(1, ClientSize.Height - top);

        if (_emulator is null)
        {
            using var brush = new SolidBrush(Color.LightGray);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            string msg =
                "ReaMaster - Sega Master System Emulator\n\n" +
                "File -> Open ROM (Ctrl+O) or drag and drop a .sms / .zip cartridge\n\n" +
                "P1: Arrows = D-Pad | Z = Button 1 | X = Button 2 | Enter = Console Pause (NMI)\n" +
                "P2: WASD = D-Pad | F = Button 1 | G = Button 2 | XInput USB Controllers Supported";
            e.Graphics.DrawString(msg, Font, brush, new RectangleF(0, top, availW, availH), format);
            return;
        }

        int w, h;
        bool leftMasked;
        lock (_frameLock)
        {
            w = _presentWidth;
            h = _presentHeight;
            leftMasked = _presentLeftMasked;
            if (_frameDirty)
            {
                EnsureFramebufferSize(w, h);
                UpdateBitmap(_presentBuffer, w, h);
                _frameDirty = false;
            }
        }

        int srcX = (_settings.CropLeftOverscan && leftMasked) ? 8 : 0;
        int screenW = w - srcX;
        int screenH = h;
        int drawW, drawH;

        if (_settings.IntegerScaling)
        {
            int scale = Math.Max(1, Math.Min(availW / screenW, availH / screenH));
            drawW = screenW * scale;
            drawH = screenH * scale;
        }
        else
        {
            float targetAspect = _settings.CorrectAspectRatio ? (4f / 3f) : ((float)screenW / screenH);
            float availAspect = (float)availW / availH;
            if (availAspect > targetAspect)
            {
                drawH = availH;
                drawW = Math.Max(1, (int)(drawH * targetAspect));
            }
            else
            {
                drawW = availW;
                drawH = Math.Max(1, (int)(drawW / targetAspect));
            }
        }

        int drawX = (availW - drawW) / 2;
        int drawY = top + (availH - drawH) / 2;

        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        var srcRect = new Rectangle(srcX, 0, screenW, screenH);
        var dstRect = new Rectangle(drawX, drawY, drawW, drawH);
        _lastSrcX = srcX;
        _lastDrawRect = dstRect;
        e.Graphics.DrawImage(_frameBitmap, dstRect, srcRect, GraphicsUnit.Pixel);

        // Draw high-contrast arcade crosshair reticle when Light Phaser mode is active
        if (_settings.LightPhaserEnabled && _emulator is not null)
        {
            int px = _emulator.Input.LightPhaserX;
            int py = _emulator.Input.LightPhaserY;
            if (px >= srcX && px < srcX + screenW && py >= 0 && py < screenH)
            {
                int cx = drawX + (int)(((px - srcX) * (double)drawW) / screenW);
                int cy = drawY + (int)((py * (double)drawH) / screenH);
                using var outerPen = new Pen(Color.Black, 3);
                using var innerPen = new Pen(Color.Red, 1.5f);
                e.Graphics.DrawEllipse(outerPen, cx - 10, cy - 10, 20, 20);
                e.Graphics.DrawLine(outerPen, cx - 15, cy, cx + 15, cy);
                e.Graphics.DrawLine(outerPen, cx, cy - 15, cx, cy + 15);
                e.Graphics.DrawEllipse(innerPen, cx - 10, cy - 10, 20, 20);
                e.Graphics.DrawLine(innerPen, cx - 15, cy, cx + 15, cy);
                e.Graphics.DrawLine(innerPen, cx, cy - 15, cx, cy + 15);
            }
        }
    }

    private void UpdateLightPhaserFromMouse(Point clientPos)
    {
        if (!_settings.LightPhaserEnabled || _emulator is null || _lastDrawRect.Width <= 0 || _lastDrawRect.Height <= 0)
        {
            return;
        }

        int screenW = _presentWidth - _lastSrcX;
        int screenH = _presentHeight;
        int x = _lastSrcX + (int)(((clientPos.X - _lastDrawRect.Left) * (double)screenW) / _lastDrawRect.Width);
        int y = (int)(((clientPos.Y - _lastDrawRect.Top) * (double)screenH) / _lastDrawRect.Height);
        _emulator.Input.LightPhaserX = Math.Clamp(x, 0, _presentWidth - 1);
        _emulator.Input.LightPhaserY = Math.Clamp(y, 0, _presentHeight - 1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UpdateLightPhaserFromMouse(e.Location);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!_settings.LightPhaserEnabled || _emulator is null) return;
        UpdateLightPhaserFromMouse(e.Location);
        if (e.Button == MouseButtons.Left) _emulator.Input.LightPhaserTrigger = true;
        if (e.Button == MouseButtons.Right) _kbBtn2 = true;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_settings.LightPhaserEnabled || _emulator is null) return;
        if (e.Button == MouseButtons.Left) _emulator.Input.LightPhaserTrigger = false;
        if (e.Button == MouseButtons.Right) _kbBtn2 = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Alt && e.KeyCode == Keys.Enter)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
        if (SetKeyboardInput(e.KeyCode, true))
        {
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (SetKeyboardInput(e.KeyCode, false))
        {
            e.Handled = true;
        }
    }

    private bool SetKeyboardInput(Keys key, bool pressed)
    {
        if (_emulator is null) return false;

        switch (key)
        {
            case Keys.Enter:
                if (pressed) _emulator.PressPause();
                return true;
            case Keys.Up: _kbUp = pressed; return true;
            case Keys.Down: _kbDown = pressed; return true;
            case Keys.Left: _kbLeft = pressed; return true;
            case Keys.Right: _kbRight = pressed; return true;
            case Keys.Z: _kbBtn1 = pressed; return true;
            case Keys.X: _kbBtn2 = pressed; return true;
            case Keys.W: _kbP2Up = pressed; return true;
            case Keys.S: _kbP2Down = pressed; return true;
            case Keys.A: _kbP2Left = pressed; return true;
            case Keys.D: _kbP2Right = pressed; return true;
            case Keys.F: _kbP2Btn1 = pressed; return true;
            case Keys.G: _kbP2Btn2 = pressed; return true;
            default: return false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSram();
        _settings.Save();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _running = false;
            _emuThread?.Join(500);
            _debuggerForm?.Dispose();
            _audio.Dispose();
            _frameBitmap.Dispose();
            timeEndPeriod(1);
        }
        base.Dispose(disposing);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);
}
