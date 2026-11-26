using ReaMaster.Core;
using ReaMaster.Core.Vdp;
using Xunit;

namespace ReaMaster.Tests;

public sealed class VdpTests
{
    [Fact]
    public void Vdp_Sms6BitCramAndVramReadBuffer_WorkCorrectly()
    {
        var vdp = new Vdp();

        // Direct 6-bit CRAM write (no Game Gear 2-byte latch)
        vdp.WriteControl(0x00);
        vdp.WriteControl(0xC0);
        vdp.WriteData(0x03); // Pure Red (--000011)
        vdp.WriteData(0x0C); // Pure Green (--001100)
        vdp.WriteData(0x30); // Pure Blue (--110000)

        Assert.Equal(32, vdp.Cram.Length);
        Assert.Equal((byte)0x03, vdp.Cram[0]);
        Assert.Equal((byte)0x0C, vdp.Cram[1]);
        Assert.Equal((byte)0x30, vdp.Cram[2]);

        Assert.Equal(0xFFFF0000u, Vdp.ConvertSmsColor(0x03));
        Assert.Equal(0xFF00FF00u, Vdp.ConvertSmsColor(0x0C));
        Assert.Equal(0xFF0000FFu, Vdp.ConvertSmsColor(0x30));
        Assert.Equal(0xFFFFFFFFu, Vdp.ConvertSmsColor(0x3F));
        Assert.Equal(0xFF55AAFFu, Vdp.ConvertSmsColor(0x39)); // R=1(55), G=2(AA), B=3(FF)

        // VRAM write and buffered read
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
    public void Vdp_RendersNative256x192BackgroundTileAndSprite()
    {
        var vdp = new Vdp(VideoStandard.Ntsc, SmsModel.MasterSystem2);

        vdp.WriteControl(0x04); vdp.WriteControl(0x80); // Mode 4
        vdp.WriteControl(0x40); vdp.WriteControl(0x81); // Display enable
        vdp.WriteControl(0xFF); vdp.WriteControl(0x82); // Name table at $3800
        vdp.WriteControl(0xFF); vdp.WriteControl(0x85); // SAT at $3F00
        vdp.WriteControl(0x00); vdp.WriteControl(0x86); // Sprite patterns at $0000

        // CRAM[1] = Red (0x03), CRAM[17] = Green (0x0C)
        vdp.WriteControl(0x01); vdp.WriteControl(0xC0); vdp.WriteData(0x03);
        vdp.WriteControl(0x11); vdp.WriteControl(0xC0); vdp.WriteData(0x0C);

        // Pattern 1 & Pattern 2: solid color index 1
        for (int row = 0; row < 8; row++)
        {
            vdp.Vram[32 + row * 4] = 0xFF;
            vdp.Vram[64 + row * 4] = 0xFF;
        }

        // Tile (0,0) = pattern 1
        vdp.Vram[0x3800] = 0x01;
        vdp.Vram[0x3801] = 0x00;

        // Sprite 0 at (8, 0): Y = 255 (-1 -> top = 0), X = 8, pattern = 2
        vdp.Vram[0x3F00] = 0xFF;
        vdp.Vram[0x3F01] = 0xD0;
        vdp.Vram[0x3F80] = 8;
        vdp.Vram[0x3F81] = 0x02;

        vdp.Tick(vdp.CyclesPerFrame);

        Assert.Equal(0xFFFF0000u, vdp.Framebuffer[0]);
        Assert.Equal(0xFF00FF00u, vdp.Framebuffer[8]);
    }

    [Fact]
    public void Vdp_DetectsSpriteCollisionAndSpriteOverflow()
    {
        var vdp = new Vdp(VideoStandard.Ntsc, SmsModel.MasterSystem2);
        vdp.WriteControl(0x04); vdp.WriteControl(0x80);
        vdp.WriteControl(0x40); vdp.WriteControl(0x81);
        vdp.WriteControl(0xFF); vdp.WriteControl(0x85);
        vdp.WriteControl(0x00); vdp.WriteControl(0x86);

        // Pattern 1 solid color index 1
        for (int row = 0; row < 8; row++) vdp.Vram[32 + row * 4] = 0xFF;

        // Place 9 overlapping sprites on scanline 10 (Y = 9 -> top = 10)
        for (int i = 0; i < 9; i++)
        {
            vdp.Vram[0x3F00 + i] = 9;
            vdp.Vram[0x3F80 + i * 2] = 16; // Same X -> triggers collision
            vdp.Vram[0x3F80 + i * 2 + 1] = 1;
        }
        vdp.Vram[0x3F09] = 0xD0;

        vdp.Tick(Vdp.CyclesPerLine * 12);

        byte status = vdp.ReadStatus();
        Assert.NotEqual(0, status & 0x20); // Sprite collision flag
        Assert.NotEqual(0, status & 0x40); // Sprite overflow flag (>8 on line)
    }

    [Fact]
    public void Vdp_FrameAndLineInterruptsAndStatusClear()
    {
        var vdp = new Vdp(VideoStandard.Ntsc, SmsModel.MasterSystem2);

        vdp.WriteControl(0x02); vdp.WriteControl(0x8A); // R10 = 2
        vdp.Tick(vdp.CyclesPerFrame);
        vdp.ReadStatus();

        vdp.WriteControl(0x14); vdp.WriteControl(0x80); // Mode 4 + Line IRQ enable
        vdp.WriteControl(0x60); vdp.WriteControl(0x81); // Display + VBlank IRQ enable

        vdp.Tick(Vdp.CyclesPerLine * 3);
        Assert.True(vdp.IrqLine);
        vdp.ReadStatus();
        Assert.False(vdp.IrqLine);

        vdp.WriteControl(0x04); vdp.WriteControl(0x80); // Disable Line IRQ
        vdp.Tick(Vdp.CyclesPerLine * 190);
        Assert.True(vdp.IrqLine);

        byte status = vdp.ReadStatus();
        Assert.NotEqual(0, status & 0x80);
        Assert.False(vdp.IrqLine);
    }

    [Fact]
    public void Vdp_ModelRevisions_Sms2Supports224And240_Sms1Stays192()
    {
        var sms1 = new Vdp(VideoStandard.Pal, SmsModel.MasterSystem1);
        var sms2 = new Vdp(VideoStandard.Pal, SmsModel.MasterSystem2);

        // Enable Mode 4 + M2 + M1 (224-line mode)
        sms1.WriteControl(0x06); sms1.WriteControl(0x80);
        sms1.WriteControl(0x50); sms1.WriteControl(0x81);

        sms2.WriteControl(0x06); sms2.WriteControl(0x80);
        sms2.WriteControl(0x50); sms2.WriteControl(0x81);

        Assert.Equal(192, sms1.ActiveHeight);
        Assert.Equal(224, sms2.ActiveHeight);

        // Enable Mode 4 + M2 + M3 (240-line mode)
        sms2.WriteControl(0x48); sms2.WriteControl(0x81);
        Assert.Equal(240, sms2.ActiveHeight);
    }

    [Fact]
    public void Vdp_PalAndNtscTimingAndVCounterJumps()
    {
        var ntsc = new Vdp(VideoStandard.Ntsc, SmsModel.MasterSystem2);
        var pal = new Vdp(VideoStandard.Pal, SmsModel.MasterSystem2);

        Assert.Equal(262, ntsc.LinesPerFrame);
        Assert.Equal(313, pal.LinesPerFrame);
        Assert.Equal(262 * 228, ntsc.CyclesPerFrame);
        Assert.Equal(313 * 228, pal.CyclesPerFrame);

        // NTSC 192-line jump: line 0xDA -> 0xDA, line 0xDB -> 0xD5
        ntsc.Tick(Vdp.CyclesPerLine * 0xDA);
        Assert.Equal((byte)0xDA, ntsc.ReadVCounter());
        ntsc.Tick(Vdp.CyclesPerLine);
        Assert.Equal((byte)0xD5, ntsc.ReadVCounter());

        // PAL 192-line jump: line 0xF2 -> 0xF2, line 0xF3 -> 0xBA
        pal.Tick(Vdp.CyclesPerLine * 0xF2);
        Assert.Equal((byte)0xF2, pal.ReadVCounter());
        pal.Tick(Vdp.CyclesPerLine);
        Assert.Equal((byte)0xBA, pal.ReadVCounter());
    }
}
