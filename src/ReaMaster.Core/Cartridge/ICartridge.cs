using System.IO;

namespace ReaMaster.Core.Cartridge;

public enum MapperType
{
    Unbanked = 0,
    Sega = 1,
    Codemasters = 2,
    Korean = 3
}

public interface ICartridge
{
    int RomSize { get; }
    MapperType MapperType { get; }
    byte[]? BatteryRam { get; }
    byte Read(ushort address);
    void Write(ushort address, byte value);
    void Reset();
    void SaveState(BinaryWriter writer);
    void LoadState(BinaryReader reader);
}
