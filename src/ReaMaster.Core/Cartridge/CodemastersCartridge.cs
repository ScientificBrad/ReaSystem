using System.IO;

namespace ReaMaster.Core.Cartridge;

/// <summary>
/// Codemasters Master System mapper (registers at $0000, $4000, $8000; optional 8 KB RAM at $A000-$BFFF).
/// </summary>
public sealed class CodemastersCartridge : ICartridge
{
    private const int PageSize = 0x4000;

    private readonly byte[] _rom;
    private readonly byte[] _ram = new byte[0x2000];
    private readonly int _pageCount;

    private int _slot0Bank;
    private int _slot1Bank;
    private int _slot2Bank;
    private bool _ramEnabled;

    public CodemastersCartridge(byte[] rom)
    {
        if (rom is null) throw new ArgumentNullException(nameof(rom));
        if (rom.Length == 0) throw new ArgumentException("ROM image is empty.", nameof(rom));

        _rom = rom;
        _pageCount = Math.Max(1, (rom.Length + PageSize - 1) / PageSize);
        Reset();
    }

    public int RomSize => _rom.Length;
    public MapperType MapperType => MapperType.Codemasters;
    public byte[]? BatteryRam => _ramEnabled ? _ram : null;

    public void Reset()
    {
        _slot0Bank = 0;
        _slot1Bank = 1 % _pageCount;
        _slot2Bank = 0;
        _ramEnabled = false;
    }

    public byte Read(ushort address)
    {
        if (address < 0x4000)
        {
            return ReadRomByte(_slot0Bank * PageSize + address);
        }

        if (address < 0x8000)
        {
            return ReadRomByte(_slot1Bank * PageSize + (address - 0x4000));
        }

        if (address < 0xC000)
        {
            if (_ramEnabled && address >= 0xA000)
            {
                return _ram[address - 0xA000];
            }

            return ReadRomByte(_slot2Bank * PageSize + (address - 0x8000));
        }

        return 0xFF;
    }

    public void Write(ushort address, byte value)
    {
        if (address == 0x0000)
        {
            _slot0Bank = (value & 0x7F) % _pageCount;
        }
        else if (address == 0x4000)
        {
            _ramEnabled = (value & 0x80) != 0;
            _slot1Bank = (value & 0x7F) % _pageCount;
        }
        else if (address == 0x8000)
        {
            _slot2Bank = (value & 0x7F) % _pageCount;
        }
        else if (_ramEnabled && address >= 0xA000 && address < 0xC000)
        {
            _ram[address - 0xA000] = value;
        }
    }

    private byte ReadRomByte(int offset)
    {
        return offset < _rom.Length ? _rom[offset] : _rom[offset % _rom.Length];
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_slot0Bank);
        writer.Write(_slot1Bank);
        writer.Write(_slot2Bank);
        writer.Write(_ramEnabled);
        writer.Write(_ram);
    }

    public void LoadState(BinaryReader reader)
    {
        _slot0Bank = reader.ReadInt32();
        _slot1Bank = reader.ReadInt32();
        _slot2Bank = reader.ReadInt32();
        _ramEnabled = reader.ReadBoolean();
        byte[] ram = reader.ReadBytes(_ram.Length);
        Buffer.BlockCopy(ram, 0, _ram, 0, ram.Length);
    }
}
