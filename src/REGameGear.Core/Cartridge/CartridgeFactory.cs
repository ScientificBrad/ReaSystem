namespace REGameGear.Core.Cartridge;

public static class CartridgeFactory
{
    private static readonly byte[] SegaMagic = "TMR SEGA"u8.ToArray();

    public static ICartridge Create(byte[] rom)
    {
        if (rom is null)
        {
            throw new ArgumentNullException(nameof(rom));
        }

        if (rom.Length == 0)
        {
            throw new ArgumentException("ROM image is empty.", nameof(rom));
        }

        if (rom.Length <= 0x8000)
        {
            return new LinearCartridge(rom);
        }

        if (IsCodemastersRom(rom))
        {
            return new CodemastersCartridge(rom);
        }

        return new SegaCartridge(rom);
    }

    private static bool IsCodemastersRom(byte[] rom)
    {
        if (rom.Length < 0x8000)
        {
            return false;
        }

        if (HasSegaHeader(rom, 0x7FF0) || HasSegaHeader(rom, 0x3FF0) || HasSegaHeader(rom, 0x1FF0))
        {
            return false;
        }

        ushort checksum = (ushort)(rom[0x7FE6] | (rom[0x7FE7] << 8));
        ushort inverse = (ushort)(rom[0x7FE8] | (rom[0x7FE9] << 8));
        return checksum != 0 && (ushort)(checksum + inverse) == 0;
    }

    private static bool HasSegaHeader(byte[] rom, int offset)
    {
        if (offset + SegaMagic.Length > rom.Length)
        {
            return false;
        }

        for (int i = 0; i < SegaMagic.Length; i++)
        {
            if (rom[offset + i] != SegaMagic[i])
            {
                return false;
            }
        }

        return true;
    }
}
