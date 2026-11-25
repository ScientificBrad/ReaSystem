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
    private bool _biosMapped = true;

    public MemoryBus(byte[]? biosRom, ICartridge cartridge)
    {
        _cartridge = cartridge ?? throw new ArgumentNullException(nameof(cartridge));
        _bios = biosRom is null ? null : CopyBios(biosRom);
    }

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
    }

    public byte Read(ushort address)
    {
        if (address < 0xC000)
        {
            if (_biosMapped && _bios is not null && address < 0x2000)
            {
                return _bios[address & 0x3FF];
            }

            return _cartridge.Read(address);
        }

        return _ram[address & 0x1FFF];
    }

    public void Write(ushort address, byte value)
    {
        if (address < 0x2000 && _biosMapped && _bios is not null)
        {
            return;
        }

        if (address < 0xC000)
        {
            _cartridge.Write(address, value);
            return;
        }

        _ram[address & 0x1FFF] = value;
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
