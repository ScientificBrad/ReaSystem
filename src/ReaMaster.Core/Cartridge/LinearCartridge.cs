using System.IO;

namespace ReaMaster.Core.Cartridge;

/// <summary>
/// Unbanked Master System cartridge (8 KB, 16 KB, 32 KB, or 48 KB linear ROM).
/// </summary>
public sealed class LinearCartridge : ICartridge
{
    private readonly byte[] _rom;

    public LinearCartridge(byte[] rom)
    {
        if (rom is null) throw new ArgumentNullException(nameof(rom));
        if (rom.Length == 0) throw new ArgumentException("ROM image is empty.", nameof(rom));
        _rom = rom;
    }

    public int RomSize => _rom.Length;
    public MapperType MapperType => MapperType.Unbanked;
    public byte[]? BatteryRam => null;

    public byte Read(ushort address)
    {
        return _rom[address % _rom.Length];
    }

    public void Write(ushort address, byte value)
    {
    }

    public void Reset()
    {
    }

    public void SaveState(BinaryWriter writer)
    {
    }

    public void LoadState(BinaryReader reader)
    {
    }
}
