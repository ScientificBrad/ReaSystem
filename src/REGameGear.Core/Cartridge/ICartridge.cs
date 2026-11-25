namespace REGameGear.Core.Cartridge;

public interface ICartridge
{
    int RomSize { get; }
    byte Read(ushort address);
    void Write(ushort address, byte value);
}
