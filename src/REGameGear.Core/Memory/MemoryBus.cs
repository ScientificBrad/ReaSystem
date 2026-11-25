using REGameGear.Core.Cartridge;

namespace REGameGear.Core.Memory;

public sealed class MemoryBus
{
    private const int RamSize = 0x2000;
    private const int BiosSize = 0x400;

    private readonly byte[] _ram = new byte[RamSize];
    private readonly byte[]? _bios;
    private readonly ICartridge _cartridge;
    private IIoPort? _io;
    private bool _biosMapped;
    private byte _memoryControl;

    public MemoryBus(byte[]? biosRom, ICartridge cartridge)
    {
        _cartridge = cartridge ?? throw new ArgumentNullException(nameof(cartridge));
        _bios = biosRom is null ? null : CopyBios(biosRom);
        _biosMapped = _bios is not null;
    }

    public bool IsBiosMapped => _biosMapped;
    public byte MemoryControl => _memoryControl;

    private static byte[] CopyBios(byte[] biosRom)
    {
        if (biosRom.Length < BiosSize)
        {
            throw new ArgumentException($"BIOS ROM must be at least {BiosSize} bytes.", nameof(biosRom));
        }

        return biosRom.AsSpan(0, BiosSize).ToArray();
    }

    public void AttachIo(IIoPort io)
    {
        _io = io;
    }

    public void UnmapBios()
    {
        _biosMapped = false;
        _memoryControl |= 0x08;
    }

    public void SetMemoryControl(byte value)
    {
        _memoryControl = value;
        if (_bios is not null)
        {
            _biosMapped = (value & 0x08) == 0;
        }
    }

    public void Reset()
    {
        Array.Clear(_ram);
        _memoryControl = 0;
        _biosMapped = _bios is not null;
    }

    public byte Read(ushort address)
    {
        if (address < 0xC000)
        {
            if (_biosMapped && _bios is not null && address < BiosSize)
            {
                return _bios[address];
            }

            if ((_memoryControl & 0x40) != 0)
            {
                return 0xFF;
            }

            return _cartridge.Read(address);
        }

        return _ram[address & 0x1FFF];
    }

    public void Write(ushort address, byte value)
    {
        if (address < 0xC000)
        {
            if (_biosMapped && _bios is not null && address < BiosSize)
            {
                return;
            }

            _cartridge.Write(address, value);
            return;
        }

        _ram[address & 0x1FFF] = value;

        if (address >= 0xFFFC)
        {
            _cartridge.Write(address, value);
        }
    }

    public byte In(byte port)
    {
        return _io?.Read(port) ?? 0xFF;
    }

    public void Out(byte port, byte value)
    {
        _io?.Write(port, value);
    }

    public void Tick(int cycles)
    {
    }
}
