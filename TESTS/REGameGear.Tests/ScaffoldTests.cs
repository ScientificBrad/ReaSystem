using System;
using REGameGear.Core;
using REGameGear.Core.Cartridge;
using REGameGear.Core.Cpu;
using REGameGear.Core.Memory;
using REGameGear.Core.Peripherals;
using REGameGear.Core.Vdp;
using Xunit;

namespace REGameGear.Tests;

public sealed class ScaffoldTests
{
    [Fact]
    public void LinearCartridge_RejectsNullRom()
    {
        Assert.Throws<ArgumentNullException>(() => new LinearCartridge(null!));
    }

    [Fact]
    public void LinearCartridge_RejectsEmptyRom()
    {
        Assert.Throws<ArgumentException>(() => new LinearCartridge(Array.Empty<byte>()));
    }

    [Fact]
    public void LinearCartridge_ReadMirrorsRom()
    {
        var cartridge = new LinearCartridge(new byte[] { 0x11, 0x22, 0x33 });

        Assert.Equal((byte)0x22, cartridge.Read(0x0001));
        Assert.Equal((byte)0x22, cartridge.Read(0x0004));
    }

    [Fact]
    public void GameGear_SkipBootRom_InitializesFramebuffer()
    {
        var gameGear = new GameGear(null, new byte[] { 0x00 }, skipBootRom: true);

        Assert.Equal(Vdp.Width * Vdp.Height, gameGear.Framebuffer.Length);
        Assert.Same(gameGear.Vdp.Framebuffer, gameGear.Framebuffer);
        Assert.Equal(0L, gameGear.TotalCycles);
    }

    [Fact]
    public void GameGearInput_ReportsButtonState()
    {
        var input = new GameGearInput
        {
            Button1 = true
        };

        Assert.Equal((byte)0xDF, input.Read(0xDC));
        Assert.Equal((byte)0xFF, input.Read(0x00));
    }

    [Fact]
    public void Z80_Step_AdvancesProgramCounter()
    {
        var cartridge = new LinearCartridge(new byte[] { 0x00 });
        var bus = new MemoryBus(null, cartridge);
        var z80 = new Z80(bus);

        var cycles = z80.Step();

        Assert.Equal(4, cycles);
        Assert.Equal((ushort)1, z80.PC);
    }

    [Fact]
    public void Vdp_HasGameGearDimensions()
    {
        Assert.Equal(160, Vdp.Width);
        Assert.Equal(144, Vdp.Height);
    }
}
