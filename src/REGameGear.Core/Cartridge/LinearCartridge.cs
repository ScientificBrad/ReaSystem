namespace REGameGear.Core.Cartridge;

public sealed class LinearCartridge : ICartridge
{
    private readonly byte[] _rom;

    public LinearCartridge(byte[] rom)
    {
        if (rom is null)
        {
            throw new ArgumentNullException(nameof(rom));
        }

        if (rom.Length == 0)
        {
            throw new ArgumentException("ROM image is empty.", nameof(rom));
        }

        _rom = rom;
    }

    public int RomSize => _rom.Length;

    public byte Read(ushort address)
    {
        return _rom[address % _rom.Length];
    }

    public void Write(ushort address, byte value)
    {
    }
}
