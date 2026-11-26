using System.IO;

namespace ReaMaster.Core.Cartridge;

/// <summary>
/// Korean Master System mapper (fixed slots 0 & 1; single bank select register at $A000 for slot 2 $8000-$BFFF).
/// </summary>
public sealed class KoreanCartridge : ICartridge
{
    private const int PageSize = 0x4000;

    private readonly byte[] _rom;
    private readonly int _pageCount;
    private int _slot2Bank;

    public KoreanCartridge(byte[] rom)
    {
        if (rom is null) throw new ArgumentNullException(nameof(rom));
        if (rom.Length == 0) throw new ArgumentException("ROM image is empty.", nameof(rom));

        _rom = rom;
        _pageCount = Math.Max(1, (rom.Length + PageSize - 1) / PageSize);
        Reset();
    }

    public int RomSize => _rom.Length;
    public MapperType MapperType => MapperType.Korean;
    public byte[]? BatteryRam => null;

    public void Reset()
    {
        _slot2Bank = 2 % _pageCount;
    }

    public byte Read(ushort address)
    {
        if (address < 0x8000)
        {
            return ReadRomByte(address);
        }

        if (address < 0xC000)
        {
            return ReadRomByte(_slot2Bank * PageSize + (address - 0x8000));
        }

        return 0xFF;
    }

    public void Write(ushort address, byte value)
    {
        if (address == 0xA000)
        {
            _slot2Bank = value % _pageCount;
        }
    }

    private byte ReadRomByte(int offset)
    {
        return offset < _rom.Length ? _rom[offset] : _rom[offset % _rom.Length];
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_slot2Bank);
    }

    public void LoadState(BinaryReader reader)
    {
        _slot2Bank = reader.ReadInt32();
    }
}
