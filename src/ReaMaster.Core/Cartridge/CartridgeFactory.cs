namespace ReaMaster.Core.Cartridge;

public static class CartridgeFactory
{
    public static ICartridge Create(byte[] rom, string? fileName = null, MapperType? forceMapper = null)
    {
        RomInspectionResult info = RomIdentifier.Inspect(rom, fileName);
        return CreateFromInspection(info, forceMapper);
    }

    public static ICartridge CreateFromInspection(RomInspectionResult info, MapperType? forceMapper = null)
    {
        MapperType mapper = forceMapper ?? info.Mapper;
        return mapper switch
        {
            MapperType.Unbanked => new LinearCartridge(info.RomData),
            MapperType.Codemasters => new CodemastersCartridge(info.RomData),
            MapperType.Korean => new KoreanCartridge(info.RomData),
            _ => new SegaCartridge(info.RomData)
        };
    }
}
