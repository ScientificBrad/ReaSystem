using REGameGear.Core.Cartridge;
using REGameGear.Core.Memory;
using Xunit;

namespace REGameGear.Tests;

public sealed class MemoryAndMapperTests
{
    [Fact]
    public void SegaCartridge_FixedFirst1Kb_AndBankSwitchingAndSram()
    {
        byte[] rom = new byte[0x10000];
        for (int bank = 0; bank < 4; bank++)
        {
            rom[bank * 0x4000] = (byte)(0xA0 + bank);
            rom[bank * 0x4000 + 0x0400] = (byte)(0xB0 + bank);
        }

        var cart = new SegaCartridge(rom);
        var bus = new MemoryBus(null, cart);

        Assert.Equal((byte)0xA0, bus.Read(0x0000));
        Assert.Equal((byte)0xB0, bus.Read(0x0400));
        Assert.Equal((byte)0xA1, bus.Read(0x4000));
        Assert.Equal((byte)0xA2, bus.Read(0x8000));

        bus.Write(0xFFFD, 3);
        bus.Write(0xFFFE, 2);
        bus.Write(0xFFFF, 1);

        Assert.Equal((byte)0xA0, bus.Read(0x0000));
        Assert.Equal((byte)0xB3, bus.Read(0x0400));
        Assert.Equal((byte)0xA2, bus.Read(0x4000));
        Assert.Equal((byte)0xA1, bus.Read(0x8000));

        Assert.Equal((byte)3, bus.Read(0xDFFD));

        bus.Write(0xFFFC, 0x08);
        bus.Write(0x8005, 0x77);
        Assert.Equal((byte)0x77, bus.Read(0x8005));

        bus.Write(0xFFFC, 0x0C);
        Assert.Equal((byte)0x00, bus.Read(0x8005));
        bus.Write(0x8005, 0x88);
        Assert.Equal((byte)0x88, bus.Read(0x8005));

        bus.Write(0xFFFC, 0x08);
        Assert.Equal((byte)0x77, bus.Read(0x8005));

        bus.Write(0xFFFC, 0x00);
        Assert.Equal((byte)0xA1, bus.Read(0x8000));
    }

    [Fact]
    public void CodemastersCartridge_SwitchesAllThreeSlotsAndOptionalRam()
    {
        byte[] rom = new byte[0x10000];
        for (int bank = 0; bank < 4; bank++)
        {
            rom[bank * 0x4000] = (byte)(0x10 + bank);
        }

        rom[0x7FE6] = 0x34;
        rom[0x7FE7] = 0x12;
        rom[0x7FE8] = 0xCC;
        rom[0x7FE9] = 0xED;

        var cart = CartridgeFactory.Create(rom);
        Assert.IsType<CodemastersCartridge>(cart);

        cart.Write(0x0000, 3);
        cart.Write(0x4000, 0x82);
        cart.Write(0x8000, 1);

        Assert.Equal((byte)0x13, cart.Read(0x0000));
        Assert.Equal((byte)0x12, cart.Read(0x4000));
        Assert.Equal((byte)0x11, cart.Read(0x8000));

        cart.Write(0xA010, 0x55);
        Assert.Equal((byte)0x55, cart.Read(0xA010));
    }

    [Fact]
    public void MemoryBus_BiosMappingAndMemoryControlToggle()
    {
        byte[] bios = new byte[0x400];
        bios[0x0000] = 0xF3;
        byte[] rom = new byte[0x8000];
        rom[0x0000] = 0xC3;
        rom[0x0400] = 0x99;

        var bus = new MemoryBus(bios, new LinearCartridge(rom));

        Assert.True(bus.IsBiosMapped);
        Assert.Equal((byte)0xF3, bus.Read(0x0000));
        Assert.Equal((byte)0x99, bus.Read(0x0400));

        bus.SetMemoryControl(0x08);
        Assert.False(bus.IsBiosMapped);
        Assert.Equal((byte)0xC3, bus.Read(0x0000));

        bus.SetMemoryControl(0x00);
        Assert.True(bus.IsBiosMapped);
        Assert.Equal((byte)0xF3, bus.Read(0x0000));
    }
}
