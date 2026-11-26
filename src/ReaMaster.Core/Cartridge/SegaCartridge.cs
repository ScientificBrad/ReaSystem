using System.IO;

namespace ReaMaster.Core.Cartridge;

/// <summary>
/// Standard Sega Master System mapper (registers at $FFFC-$FFFF, fixed first 1 KB, 32 KB SRAM).
/// </summary>
public sealed class SegaCartridge : ICartridge
{
    private const int PageSize = 0x4000;
    private const int SramSize = 0x8000;

    private readonly byte[] _rom;
    private readonly byte[] _sram = new byte[SramSize];
    private readonly int _pageCount;

    private byte _ramControl;
    private int _slot0Bank;
    private int _slot1Bank;
    private int _slot2Bank;

    public SegaCartridge(byte[] rom)
    {
        if (rom is null) throw new ArgumentNullException(nameof(rom));
        if (rom.Length == 0) throw new ArgumentException("ROM image is empty.", nameof(rom));

        _rom = rom;
        _pageCount = Math.Max(1, (rom.Length + PageSize - 1) / PageSize);
        Reset();
    }

    public int RomSize => _rom.Length;
    public MapperType MapperType => MapperType.Sega;
    public byte[] Sram => _sram;
    public byte[]? BatteryRam => _sram;

    public void Reset()
    {
        _ramControl = 0;
        _slot0Bank = 0;
        _slot1Bank = 1 % _pageCount;
        _slot2Bank = 2 % _pageCount;
    }

    public byte Read(ushort address)
    {
        if (address < 0x0400)
        {
            return ReadRomByte(address);
        }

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
            if ((_ramControl & 0x08) != 0)
            {
                int sramBank = (_ramControl & 0x04) != 0 ? 0x4000 : 0x0000;
                return _sram[sramBank + (address - 0x8000)];
            }

            return ReadRomByte(_slot2Bank * PageSize + (address - 0x8000));
        }

        return 0xFF;
    }

    public void Write(ushort address, byte value)
    {
        if (address >= 0x8000 && address < 0xC000 && (_ramControl & 0x08) != 0)
        {
            int sramBank = (_ramControl & 0x04) != 0 ? 0x4000 : 0x0000;
            _sram[sramBank + (address - 0x8000)] = value;
            return;
        }

        switch (address)
        {
            case 0xFFFC:
                _ramControl = value;
                break;
            case 0xFFFD:
                _slot0Bank = value % _pageCount;
                break;
            case 0xFFFE:
                _slot1Bank = value % _pageCount;
                break;
            case 0xFFFF:
                _slot2Bank = value % _pageCount;
                break;
        }
    }

    private byte ReadRomByte(int offset)
    {
        return offset < _rom.Length ? _rom[offset] : _rom[offset % _rom.Length];
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_ramControl);
        writer.Write(_slot0Bank);
        writer.Write(_slot1Bank);
        writer.Write(_slot2Bank);
        writer.Write(_sram);
    }

    public void LoadState(BinaryReader reader)
    {
        _ramControl = reader.ReadByte();
        _slot0Bank = reader.ReadInt32();
        _slot1Bank = reader.ReadInt32();
        _slot2Bank = reader.ReadInt32();
        byte[] sram = reader.ReadBytes(_sram.Length);
        Buffer.BlockCopy(sram, 0, _sram, 0, sram.Length);
    }
}
