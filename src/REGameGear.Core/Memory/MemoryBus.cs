using REGameGear.Core.Cartridge;

namespace REGameGear.Core.Memory;

public sealed class MemoryBus
{
    private const int RamSize = 0x2000;
    private const int SmallBiosSize = 0x400;

    private readonly byte[] _ram = new byte[RamSize];
    private readonly byte[]? _smallBios;
    private readonly ICartridge? _biosCartridge;
    private readonly ICartridge? _cartridge;
    private IIoPort? _io;
    private bool _biosMapped;
    private byte _memoryControl;

    public MemoryBus(byte[]? biosRom, ICartridge? cartridge)
    {
        _cartridge = cartridge;
        if (biosRom is not null)
        {
            if (biosRom.Length < SmallBiosSize)
            {
                throw new ArgumentException($"BIOS ROM must be at least {SmallBiosSize} bytes.", nameof(biosRom));
            }

            if (biosRom.Length == SmallBiosSize)
            {
                _smallBios = biosRom.ToArray();
            }
            else
            {
                _biosCartridge = CartridgeFactory.Create(biosRom);
            }
            _biosMapped = true;
        }
    }

    public bool IsBiosMapped => _biosMapped;
    public byte MemoryControl => _memoryControl;
    private bool HasBios => _smallBios is not null || _biosCartridge is not null;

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
        if (HasBios)
        {
            _biosMapped = (value & 0x08) == 0;
        }
    }

    public void Reset()
    {
        Array.Clear(_ram);
        _memoryControl = 0;
        _biosMapped = HasBios;
    }

    public byte Read(ushort address)
    {
        if (address < 0xC000)
        {
            if (_biosMapped)
            {
                if (_smallBios is not null && address < SmallBiosSize)
                {
                    return _smallBios[address];
                }

                if (_biosCartridge is not null)
                {
                    return _biosCartridge.Read(address);
                }
            }

            if ((_memoryControl & 0x40) != 0)
            {
                return 0xFF;
            }

            return _cartridge?.Read(address) ?? 0xFF;
        }

        return _ram[address & 0x1FFF];
    }

    public void Write(ushort address, byte value)
    {
        if (address < 0xC000)
        {
            if (_biosMapped)
            {
                if (_smallBios is not null && address < SmallBiosSize)
                {
                    return;
                }

                if (_biosCartridge is not null)
                {
                    _biosCartridge.Write(address, value);
                    return;
                }
            }

            _cartridge?.Write(address, value);
            return;
        }

        _ram[address & 0x1FFF] = value;

        if (address >= 0xFFFC)
        {
            _biosCartridge?.Write(address, value);
            _cartridge?.Write(address, value);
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
