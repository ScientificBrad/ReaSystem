using REGameGear.Core.Vdp;
using Xunit;

namespace REGameGear.Tests;

public sealed class VdpTests
{
    [Fact]
    public void Vdp_CramLatchAndVramReadBuffer_WorkCorrectly()
    {
        var vdp = new Vdp();

        vdp.WriteControl(0x00);
        vdp.WriteControl(0xC0);
        vdp.WriteData(0xF0);
        Assert.Equal((byte)0x00, vdp.Cram[0]);
        vdp.WriteData(0x0A);
        Assert.Equal((byte)0xF0, vdp.Cram[0]);
        Assert.Equal((byte)0x0A, vdp.Cram[1]);

        vdp.WriteControl(0x10);
        vdp.WriteControl(0x40);
        vdp.WriteData(0x55);
        vdp.WriteData(0xAA);

        vdp.WriteControl(0x10);
        vdp.WriteControl(0x00);
        Assert.Equal((byte)0x55, vdp.ReadData());
        Assert.Equal((byte)0xAA, vdp.ReadData());
    }

    [Fact]
    public void Vdp_RendersBackgroundTileAndSpriteInGameGearViewport()
    {
        var vdp = new Vdp();

        vdp.WriteControl(0x04);
        vdp.WriteControl(0x80);
        vdp.WriteControl(0x40);
        vdp.WriteControl(0x81);
        vdp.WriteControl(0xFF);
        vdp.WriteControl(0x82);
        vdp.WriteControl(0xFF);
        vdp.WriteControl(0x85);
        vdp.WriteControl(0x00);
        vdp.WriteControl(0x86);

        vdp.WriteControl(0x02);
        vdp.WriteControl(0xC0);
        vdp.WriteData(0x0F);
        vdp.WriteData(0x00);

        vdp.WriteControl(0x22);
        vdp.WriteControl(0xC0);
        vdp.WriteData(0xF0);
        vdp.WriteData(0x00);

        for (int row = 0; row < 8; row++)
        {
            vdp.Vram[32 + row * 4] = 0xFF;
            vdp.Vram[64 + row * 4] = 0xFF;
        }

        int mapOffset = 0x3800 + (3 * 32 + 6) * 2;
        vdp.Vram[mapOffset] = 0x01;
        vdp.Vram[mapOffset + 1] = 0x00;

        vdp.Vram[0x3F00] = 23;
        vdp.Vram[0x3F01] = 0xD0;
        vdp.Vram[0x3F80] = 56;
        vdp.Vram[0x3F81] = 0x02;

        vdp.Tick(Vdp.CyclesPerFrame);

        Assert.Equal(0xFFFF0000u, vdp.Framebuffer[0]);
        Assert.Equal(0xFF00FF00u, vdp.Framebuffer[8]);
    }

    [Fact]
    public void Vdp_FrameAndLineInterruptsAndStatusClear()
    {
        var vdp = new Vdp();

        vdp.WriteControl(0x02);
        vdp.WriteControl(0x8A);

        vdp.Tick(Vdp.CyclesPerFrame);
        vdp.ReadStatus();

        vdp.WriteControl(0x14);
        vdp.WriteControl(0x80);
        vdp.WriteControl(0x60);
        vdp.WriteControl(0x81);

        vdp.Tick(Vdp.CyclesPerLine * 3);
        Assert.True(vdp.IrqLine);
        vdp.ReadStatus();
        Assert.False(vdp.IrqLine);

        vdp.WriteControl(0x04);
        vdp.WriteControl(0x80);
        vdp.Tick(Vdp.CyclesPerLine * 190);
        Assert.True(vdp.IrqLine);

        byte status = vdp.ReadStatus();
        Assert.NotEqual(0, status & 0x80);
        Assert.False(vdp.IrqLine);
    }
}
