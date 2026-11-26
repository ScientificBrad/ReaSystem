using System.IO;

namespace ReaMaster.Core.Vdp;

/// <summary>
/// Sega Master System Video Display Processor.
/// Emulates both Sega 315-5124 (Master System I) and Sega 315-5246 (Master System II).
/// Native 256x192 display (plus 256x224 and 256x240 extended modes on 315-5246),
/// 16 KB VRAM, 32-byte 6-bit RGB222 CRAM, Mode 4 + legacy TMS9918 modes.
/// </summary>
public sealed partial class Vdp
{
    public const int ScreenWidth = 256;
    public const int MaxScreenHeight = 240;
    public const int DefaultScreenHeight = 192;
    public const int CyclesPerLine = HardwareConfig.CyclesPerScanline;

    private readonly byte[] _registers = new byte[11];
    private readonly uint[] _lineBuffer = new uint[ScreenWidth];
    private readonly byte[] _bgColorIndices = new byte[ScreenWidth];
    private readonly bool[] _bgPriority = new bool[ScreenWidth];
    private readonly bool[] _spriteDrawn = new bool[ScreenWidth];

    private ushort _address;
    private byte _code;
    private byte _controlLatch;
    private bool _controlSecondByte;
    private byte _readBuffer;
    private byte _status;
    private bool _lineInterruptPending;
    private int _lineCounter;
    private int _currentLine;
    private int _lineCycles;
    private bool _lineRendered;
    private byte _latchedScrollY;
    private byte _latchedHCounter;

    public Vdp(VideoStandard videoStandard = VideoStandard.Ntsc, SmsModel model = SmsModel.MasterSystem2)
    {
        VideoStandard = videoStandard;
        Model = model;
        Reset();
    }

    public VideoStandard VideoStandard { get; set; }
    public SmsModel Model { get; set; }

    public byte[] Vram { get; } = new byte[0x4000];
    public byte[] Cram { get; } = new byte[32];
    public byte[] Registers => _registers;
    public uint[] Framebuffer { get; } = new uint[ScreenWidth * MaxScreenHeight];
    public long CycleCount { get; private set; }
    public int CurrentLine => _currentLine;
    public int LineCycles => _lineCycles;
    public int LinesPerFrame => VideoStandard == VideoStandard.Pal ? HardwareConfig.PalScanlines : HardwareConfig.NtscScanlines;
    public int CyclesPerFrame => LinesPerFrame * CyclesPerLine;

    public bool IsMode4 => (_registers[0] & 0x04) != 0;
    public bool IsLeftColumnMasked => IsMode4 && (_registers[0] & 0x20) != 0;

    public int ActiveHeight
    {
        get
        {
            if (Model == SmsModel.MasterSystem2 && IsMode4 && (_registers[0] & 0x02) != 0)
            {
                bool m1 = (_registers[1] & 0x10) != 0;
                bool m3 = (_registers[1] & 0x08) != 0;
                if (m1 && !m3) return 224;
                if (m3 && !m1) return 240;
            }
            return DefaultScreenHeight;
        }
    }

    public bool IrqLine =>
        ((_status & 0x80) != 0 && (_registers[1] & 0x20) != 0) ||
        (_lineInterruptPending && (_registers[0] & 0x10) != 0);

    public void Reset()
    {
        Array.Clear(Vram);
        Array.Clear(Cram);
        Array.Clear(_registers);
        Array.Clear(Framebuffer);
        _registers[2] = 0xFF;
        _registers[5] = 0xFF;
        _registers[6] = 0xFF;
        _registers[10] = 0xFF;
        _address = 0;
        _code = 0;
        _controlLatch = 0;
        _controlSecondByte = false;
        _readBuffer = 0;
        _status = 0;
        _lineInterruptPending = false;
        _lineCounter = 0xFF;
        _currentLine = 0;
        _lineCycles = 0;
        _lineRendered = false;
        _latchedScrollY = 0;
        _latchedHCounter = 0;
        CycleCount = 0;
    }

    public byte ReadVCounter()
    {
        int height = ActiveHeight;
        if (VideoStandard == VideoStandard.Pal)
        {
            if (height == 240)
            {
                if (_currentLine <= 0xFF) return (byte)_currentLine;
                if (_currentLine <= 0x10A) return (byte)(_currentLine - 256);
                return (byte)(_currentLine - 57);
            }
            if (height == 224)
            {
                if (_currentLine <= 0xFF) return (byte)_currentLine;
                if (_currentLine <= 0x102) return (byte)(_currentLine - 256);
                return (byte)(_currentLine - 57);
            }
            // PAL 192-line: $00-$F2, then $BA-$FF
            return _currentLine <= 0xF2 ? (byte)_currentLine : (byte)(_currentLine - 57);
        }
        else
        {
            if (height == 224)
            {
                // NTSC 224-line: $00-$EA, then $E5-$FF
                return _currentLine <= 0xEA ? (byte)_currentLine : (byte)(_currentLine - 6);
            }
            if (height == 240)
            {
                return (byte)(_currentLine & 0xFF);
            }
            // NTSC 192-line: $00-$DA, then $D5-$FF
            return _currentLine <= 0xDA ? (byte)_currentLine : (byte)(_currentLine - 6);
        }
    }

    public void LatchHCounter()
    {
        _latchedHCounter = (byte)((_lineCycles * 256 / CyclesPerLine) & 0xFF);
    }

    public void LatchHCounterAt(byte value)
    {
        _latchedHCounter = value;
    }

    public byte ReadHCounter()
    {
        // Return current H-counter approximation (or latched value if TH triggered)
        return _latchedHCounter != 0 ? _latchedHCounter : (byte)((_lineCycles * 256 / CyclesPerLine) & 0xFF);
    }

    public byte ReadData()
    {
        _controlSecondByte = false;
        byte value = _readBuffer;
        _readBuffer = Vram[_address];
        _address = (ushort)((_address + 1) & 0x3FFF);
        return value;
    }

    public byte ReadStatus()
    {
        _controlSecondByte = false;
        byte value = _status;
        _status &= 0x1F;
        _lineInterruptPending = false;
        return value;
    }

    public void WriteData(byte value)
    {
        _controlSecondByte = false;
        _readBuffer = value;

        if (_code == 3)
        {
            Cram[_address & 0x1F] = (byte)(value & 0x3F);
        }
        else
        {
            Vram[_address] = value;
        }

        _address = (ushort)((_address + 1) & 0x3FFF);
    }

    public void WriteControl(byte value)
    {
        if (!_controlSecondByte)
        {
            _controlLatch = value;
            _address = (ushort)((_address & 0x3F00) | value);
            _controlSecondByte = true;
            return;
        }

        _controlSecondByte = false;
        _code = (byte)(value >> 6);
        _address = (ushort)(((value & 0x3F) << 8) | _controlLatch);

        if (_code == 0)
        {
            _readBuffer = Vram[_address];
            _address = (ushort)((_address + 1) & 0x3FFF);
        }
        else if (_code == 2)
        {
            int reg = value & 0x0F;
            if (reg < _registers.Length)
            {
                _registers[reg] = _controlLatch;
            }
        }
    }

    public void Tick(int cycles)
    {
        CycleCount += cycles;
        _lineCycles += cycles;

        // Render active scanline before HBlank (~cycle 140 of 228) so HBlank R8/CRAM writes
        // (e.g., Chase H.Q. per-scanline road scrolling at cycles 152-161) apply cleanly to the next line.
        if (!_lineRendered && _lineCycles >= 140)
        {
            RenderCurrentScanlineIfActive();
            _lineRendered = true;
        }

        while (_lineCycles >= CyclesPerLine)
        {
            if (!_lineRendered)
            {
                RenderCurrentScanlineIfActive();
            }

            _lineCycles -= CyclesPerLine;
            _lineRendered = false;
            FinishScanline(_currentLine);
            _currentLine++;
            if (_currentLine >= LinesPerFrame)
            {
                _currentLine = 0;
            }

            if (_lineCycles >= 140)
            {
                RenderCurrentScanlineIfActive();
                _lineRendered = true;
            }
        }
    }

    private void RenderCurrentScanlineIfActive()
    {
        int activeHeight = ActiveHeight;
        if (_currentLine == 0)
        {
            _latchedScrollY = _registers[9];
        }

        if (_currentLine < activeHeight)
        {
            RenderScanline(_currentLine, activeHeight);
        }
    }

    private void FinishScanline(int line)
    {
        int activeHeight = ActiveHeight;

        if (line <= activeHeight)
        {
            _lineCounter--;
            if (_lineCounter < 0)
            {
                _lineCounter = _registers[10];
                _lineInterruptPending = true;
            }
        }
        else
        {
            _lineCounter = _registers[10];
        }

        if (line == activeHeight)
        {
            _status |= 0x80;
        }
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(Vram);
        writer.Write(Cram);
        writer.Write(_registers);
        writer.Write(_address);
        writer.Write(_code);
        writer.Write(_controlLatch);
        writer.Write(_controlSecondByte);
        writer.Write(_readBuffer);
        writer.Write(_status);
        writer.Write(_lineInterruptPending);
        writer.Write(_lineCounter);
        writer.Write(_currentLine);
        writer.Write(_lineCycles);
        writer.Write(_lineRendered);
        writer.Write(_latchedScrollY);
        writer.Write(_latchedHCounter);
        writer.Write(CycleCount);
        writer.Write((byte)VideoStandard);
        writer.Write((byte)Model);
    }

    public void LoadState(BinaryReader reader)
    {
        byte[] vram = reader.ReadBytes(Vram.Length);
        Buffer.BlockCopy(vram, 0, Vram, 0, vram.Length);
        byte[] cram = reader.ReadBytes(Cram.Length);
        Buffer.BlockCopy(cram, 0, Cram, 0, cram.Length);
        byte[] regs = reader.ReadBytes(_registers.Length);
        Buffer.BlockCopy(regs, 0, _registers, 0, regs.Length);
        _address = reader.ReadUInt16();
        _code = reader.ReadByte();
        _controlLatch = reader.ReadByte();
        _controlSecondByte = reader.ReadBoolean();
        _readBuffer = reader.ReadByte();
        _status = reader.ReadByte();
        _lineInterruptPending = reader.ReadBoolean();
        _lineCounter = reader.ReadInt32();
        _currentLine = reader.ReadInt32();
        _lineCycles = reader.ReadInt32();
        _lineRendered = reader.ReadBoolean();
        _latchedScrollY = reader.ReadByte();
        _latchedHCounter = reader.ReadByte();
        CycleCount = reader.ReadInt64();
        VideoStandard = (VideoStandard)reader.ReadByte();
        Model = (SmsModel)reader.ReadByte();
    }
}
