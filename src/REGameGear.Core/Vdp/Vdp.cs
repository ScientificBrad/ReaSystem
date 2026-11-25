namespace REGameGear.Core.Vdp;

public sealed partial class Vdp
{
    public const int Width = 160;
    public const int Height = 144;
    public const int LinesPerFrame = 262;
    public const int CyclesPerLine = 228;
    public const int CyclesPerFrame = LinesPerFrame * CyclesPerLine;

    private const int ViewportX = 48;
    private const int ViewportY = 24;

    private readonly byte[] _registers = new byte[11];
    private readonly uint[] _lineBuffer = new uint[256];
    private readonly byte[] _bgColorIndices = new byte[256];
    private readonly bool[] _bgPriority = new bool[256];
    private readonly bool[] _spriteDrawn = new bool[256];

    private ushort _address;
    private byte _code;
    private byte _controlLatch;
    private bool _controlSecondByte;
    private byte _readBuffer;
    private byte _cramLatch;
    private byte _status;
    private bool _lineInterruptPending;
    private int _lineCounter;
    private int _currentLine;
    private int _lineCycles;
    private byte _latchedScrollY;

    public Vdp()
    {
        Reset();
    }

    public byte[] Vram { get; } = new byte[0x4000];
    public byte[] Cram { get; } = new byte[64];
    public byte[] Registers => _registers;
    public uint[] Framebuffer { get; } = new uint[Width * Height];
    public uint[] SmsFramebuffer { get; } = new uint[256 * 192];
    public bool IsSmsMode { get; set; }
    public int ScreenWidth => IsSmsMode ? 256 : Width;
    public int ScreenHeight => IsSmsMode ? 192 : Height;
    public uint[] ActiveFramebuffer => IsSmsMode ? SmsFramebuffer : Framebuffer;
    public long CycleCount { get; private set; }
    public int CurrentLine => _currentLine;

    public bool IrqLine =>
        ((_status & 0x80) != 0 && (_registers[1] & 0x20) != 0) ||
        (_lineInterruptPending && (_registers[0] & 0x10) != 0);

    public void Reset()
    {
        Array.Clear(Vram);
        Array.Clear(Cram);
        Array.Clear(_registers);
        Array.Clear(Framebuffer);
        Array.Clear(SmsFramebuffer);
        _registers[2] = 0xFF;
        _registers[5] = 0xFF;
        _registers[6] = 0xFF;
        _registers[10] = 0xFF;
        _address = 0;
        _code = 0;
        _controlLatch = 0;
        _controlSecondByte = false;
        _readBuffer = 0;
        _cramLatch = 0;
        _status = 0;
        _lineInterruptPending = false;
        _lineCounter = 0xFF;
        _currentLine = 0;
        _lineCycles = 0;
        _latchedScrollY = 0;
        CycleCount = 0;
    }

    public byte ReadVCounter()
    {
        return _currentLine <= 0xDA ? (byte)_currentLine : (byte)(_currentLine - 6);
    }

    public byte ReadHCounter()
    {
        return (byte)((_lineCycles * 256 / CyclesPerLine) & 0xFF);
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
            if (IsSmsMode)
            {
                Cram[_address & 0x1F] = value;
            }
            else if ((_address & 1) == 0)
            {
                _cramLatch = value;
            }
            else
            {
                int idx = _address & 0x3E;
                Cram[idx] = _cramLatch;
                Cram[idx + 1] = value;
            }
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

        while (_lineCycles >= CyclesPerLine)
        {
            _lineCycles -= CyclesPerLine;
            ProcessScanline(_currentLine);
            _currentLine++;
            if (_currentLine >= LinesPerFrame)
            {
                _currentLine = 0;
            }
        }
    }

    private void ProcessScanline(int line)
    {
        if (line == 0)
        {
            _latchedScrollY = _registers[9];
        }

        if (line < 192)
        {
            RenderScanline(line);
        }

        if (line <= 192)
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

        if (line == 192)
        {
            _status |= 0x80;
        }
    }
}
