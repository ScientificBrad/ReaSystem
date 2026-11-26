using ReaMaster.Core.Cartridge;
using ReaMaster.Core.Memory;
using Xunit;

namespace ReaMaster.Tests;

public sealed class MemoryAndMapperTests
{
    [Fact]
    public void MemoryBus_SystemRamMirrorsAcrossC000ToFFFF()
    {
        byte[] rom = new byte[0x8000];
        var bus = new MemoryBus(null, new LinearCartridge(rom));

        bus.Write(0xC123, 0x42);
        Assert.Equal((byte)0x42, bus.Read(0xE123));

        bus.Write(0xF555, 0x99);
        Assert.Equal((byte)0x99, bus.Read(0xD555));
    }

    [Fact]
    public void SegaCartridge_FixedFirst1Kb_BankSwitchingAnd32KbSram()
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

        // Bank 0 SRAM
        bus.Write(0xFFFC, 0x08);
        bus.Write(0x8005, 0x77);
        Assert.Equal((byte)0x77, bus.Read(0x8005));

        // Bank 1 SRAM
        bus.Write(0xFFFC, 0x0C);
        Assert.Equal((byte)0x00, bus.Read(0x8005));
        bus.Write(0x8005, 0x88);
        Assert.Equal((byte)0x88, bus.Read(0x8005));

        // Back to Bank 0 SRAM
        bus.Write(0xFFFC, 0x08);
        Assert.Equal((byte)0x77, bus.Read(0x8005));

        // Disable SRAM -> ROM visible again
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
    public void KoreanCartridge_SwitchesSlot2AtA000()
    {
        byte[] rom = new byte[0x10000];
        for (int bank = 0; bank < 4; bank++)
        {
            rom[bank * 0x4000] = (byte)(0x50 + bank);
        }

        var cart = new KoreanCartridge(rom);
        Assert.Equal((byte)0x50, cart.Read(0x0000));
        Assert.Equal((byte)0x51, cart.Read(0x4000));
        Assert.Equal((byte)0x52, cart.Read(0x8000));

        cart.Write(0xA000, 3);
        Assert.Equal((byte)0x53, cart.Read(0x8000));
        Assert.Equal((byte)0x50, cart.Read(0x0000));
    }

    [Fact]
    public void MemoryBus_BiosMappingAndMemoryControlToggle()
    {
        byte[] bios = new byte[0x2000];
        bios[0x0000] = 0xF3;
        byte[] rom = new byte[0x8000];
        rom[0x0000] = 0xC3;

        var bus = new MemoryBus(bios, new LinearCartridge(rom));

        Assert.True(bus.IsBiosMapped);
        Assert.Equal((byte)0xF3, bus.Read(0x0000));

        // Disable BIOS (bit 3 = 1)
        bus.SetMemoryControl(0x08);
        Assert.False(bus.IsBiosMapped);
        Assert.Equal((byte)0xC3, bus.Read(0x0000));

        // Disable Cartridge too (bit 6 = 1) -> open bus 0xFF
        bus.SetMemoryControl(0x48);
        Assert.Equal((byte)0xFF, bus.Read(0x0000));

        // Re-enable BIOS
        bus.SetMemoryControl(0x00);
        Assert.True(bus.IsBiosMapped);
        Assert.Equal((byte)0xF3, bus.Read(0x0000));
    }
}
