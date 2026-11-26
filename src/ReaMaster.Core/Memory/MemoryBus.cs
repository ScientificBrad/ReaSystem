using System.IO;
using ReaMaster.Core.Cartridge;

namespace ReaMaster.Core.Memory;

/// <summary>
/// Sega Master System 64 KB CPU address space:
/// $0000-$BFFF: BIOS ROM or Cartridge ROM/SRAM (controlled by Port $3E Memory Control)
/// $C000-$DFFF: 8 KB System RAM
/// $E000-$FFFF: 8 KB System RAM mirror (+ Sega mapper registers at $FFFC-$FFFF)
/// </summary>
public sealed class MemoryBus
{
    public const int RamSize = 0x2000;
    private const int MinBiosSize = 0x0400;

    private readonly byte[] _ram = new byte[RamSize];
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
            if (biosRom.Length < MinBiosSize)
            {
                throw new ArgumentException($"BIOS ROM must be at least {MinBiosSize} bytes.", nameof(biosRom));
            }

            _biosCartridge = biosRom.Length <= 0x8000
                ? new LinearCartridge(biosRom)
                : new SegaCartridge(biosRom);
            _biosMapped = true;
        }
    }

    public bool IsBiosMapped => _biosMapped;
    public byte MemoryControl => _memoryControl;
    public bool IsIoEnabled => (_memoryControl & 0x04) == 0;
    public bool IsRamEnabled => (_memoryControl & 0x10) == 0;
    public bool IsCartridgeEnabled => (_memoryControl & 0x40) == 0;
    public byte[] SystemRam => _ram;
    private bool HasBios => _biosCartridge is not null;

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
        else
        {
            _biosMapped = false;
        }
    }

    public void Reset()
    {
        Array.Clear(_ram);
        _memoryControl = 0;
        _biosMapped = HasBios;
        _biosCartridge?.Reset();
        _cartridge?.Reset();
    }

    public byte Read(ushort address)
    {
        if (address < 0xC000)
        {
            if (_biosMapped && _biosCartridge is not null)
            {
                return _biosCartridge.Read(address);
            }

            if (!IsCartridgeEnabled)
            {
                return 0xFF;
            }

            return _cartridge?.Read(address) ?? 0xFF;
        }

        if (!IsRamEnabled)
        {
            return 0xFF;
        }

        return _ram[address & 0x1FFF];
    }

    public void Write(ushort address, byte value)
    {
        if (address < 0xC000)
        {
            if (_biosMapped && _biosCartridge is not null)
            {
                _biosCartridge.Write(address, value);
                return;
            }

            if (IsCartridgeEnabled)
            {
                _cartridge?.Write(address, value);
            }
            return;
        }

        if (IsRamEnabled)
        {
            _ram[address & 0x1FFF] = value;
        }

        // Sega mapper control registers sit at $FFFC-$FFFF (writes mirror to RAM and mapper)
        if (address >= 0xFFFC)
        {
            if (_biosMapped)
            {
                _biosCartridge?.Write(address, value);
            }
            if (IsCartridgeEnabled || !_biosMapped)
            {
                _cartridge?.Write(address, value);
            }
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

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_ram);
        writer.Write(_biosMapped);
        writer.Write(_memoryControl);
        _biosCartridge?.SaveState(writer);
        _cartridge?.SaveState(writer);
    }

    public void LoadState(BinaryReader reader)
    {
        byte[] ram = reader.ReadBytes(_ram.Length);
        Buffer.BlockCopy(ram, 0, _ram, 0, ram.Length);
        _biosMapped = reader.ReadBoolean();
        _memoryControl = reader.ReadByte();
        _biosCartridge?.LoadState(reader);
        _cartridge?.LoadState(reader);
    }
}
