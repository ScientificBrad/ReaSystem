namespace REGameGear.Core.Cartridge;

public static class CartridgeFactory
{
    public static ICartridge Create(byte[] rom)
    {
        return new LinearCartridge(rom);
    }
}
