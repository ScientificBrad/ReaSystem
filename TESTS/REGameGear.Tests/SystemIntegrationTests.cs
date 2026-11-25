using System;
using System.IO;
using REGameGear.Core;
using REGameGear.Core.Vdp;
using Xunit;

namespace REGameGear.Tests;

public sealed class SystemIntegrationTests
{
    [Fact]
    public void GameGear_FullSystemRom_RendersVideoGeneratesAudioAndHandlesVBlankIrq()
    {
        byte[] rom = new byte[0x8000];
        int pc = 0x0000;

        void Emit(params byte[] bytes)
        {
            foreach (byte b in bytes)
            {
                rom[pc++] = b;
            }
        }

        Emit(0xC3, 0x00, 0x01);

        pc = 0x0100;
        Emit(0xF3);
        Emit(0x31, 0xF0, 0xDF);
        Emit(0xED, 0x56);

        Emit(0x3E, 0x04, 0xD3, 0xBF, 0x3E, 0x80, 0xD3, 0xBF);
        Emit(0x3E, 0x60, 0xD3, 0xBF, 0x3E, 0x81, 0xD3, 0xBF);
        Emit(0x3E, 0xFF, 0xD3, 0xBF, 0x3E, 0x82, 0xD3, 0xBF);
        Emit(0x3E, 0x01, 0xD3, 0xBF, 0x3E, 0x87, 0xD3, 0xBF);

        Emit(0x3E, 0x00, 0xD3, 0xBF, 0x3E, 0xC0, 0xD3, 0xBF);
        Emit(0x3E, 0x0F, 0xD3, 0xBE, 0x3E, 0x00, 0xD3, 0xBE);

        Emit(0x3E, 0xFF, 0xD3, 0x06);
        Emit(0x3E, 0x84, 0xD3, 0x7F);
        Emit(0x3E, 0x01, 0xD3, 0x7F);
        Emit(0x3E, 0x90, 0xD3, 0x7F);

        Emit(0xDB, 0x00, 0x32, 0x01, 0xC0);
        Emit(0xDB, 0xDC, 0x32, 0x02, 0xC0);

        Emit(0xFB);
        int loopAddr = pc;
        Emit(0x76);
        Emit(0x18, (byte)(loopAddr - (pc + 2)));

        pc = 0x0038;
        Emit(0xF5);
        Emit(0xDB, 0xBF);
        Emit(0x3A, 0x00, 0xC0);
        Emit(0x3C);
        Emit(0x32, 0x00, 0xC0);
        Emit(0xF1);
        Emit(0xFB);
        Emit(0xC9);

        var gg = new GameGear(null, rom, skipBootRom: true);
        gg.Input.Start = true;
        gg.Input.Button1 = true;

        for (int f = 0; f < 5; f++)
        {
            gg.RunFrame();
        }

        Assert.Equal((byte)5, gg.Memory.Read(0xC000));
        Assert.Equal((byte)0x7F, gg.Memory.Read(0xC001));
        Assert.Equal((byte)0xEF, gg.Memory.Read(0xC002));
        Assert.Equal(0xFFFF0000u, gg.Framebuffer[0]);
        Assert.True(gg.Psg.AvailableSamples > 0);
    }

    [Fact]
    public void GameGear_BiosBoot_UnmapsBiosAndHandsOffToCartridge()
    {
        string biosPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "BOOTROM", "bios.gg"));
        if (!File.Exists(biosPath))
        {
            return;
        }

        byte[] bios = File.ReadAllBytes(biosPath);
        byte[] rom = new byte[0x8000];
        byte[] header = "TMR SEGA"u8.ToArray();
        header.CopyTo(rom, 0x7FF0);

        rom[0x0000] = 0x3E;
        rom[0x0001] = 0x5A;
        rom[0x0002] = 0x32;
        rom[0x0003] = 0x50;
        rom[0x0004] = 0xC0;
        rom[0x0005] = 0x18;
        rom[0x0006] = 0xFE;

        var gg = new GameGear(bios, rom, skipBootRom: false);
        Assert.True(gg.Memory.IsBiosMapped);

        for (int frame = 0; frame < 400; frame++)
        {
            gg.RunFrame();
            if (!gg.Memory.IsBiosMapped && gg.Memory.Read(0xC050) == 0x5A)
            {
                break;
            }
        }

        Assert.False(gg.Memory.IsBiosMapped, $"PC=0x{gg.Cpu.PC:X4} MemCtrl=0x{gg.Memory.MemoryControl:X2} Halted={gg.Cpu.Halted} VdpReg1=0x{gg.Vdp.Registers[1]:X2}");
        Assert.Equal((byte)0x5A, gg.Memory.Read(0xC050));
    }

    [Fact]
    public void SonicSms_BootDiagnostic()
    {
        string romPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ROMs", "[BIOS] Sonic The Hedgehog (Europe).sms"));
        if (!File.Exists(romPath))
        {
            return;
        }

        byte[] rom = File.ReadAllBytes(romPath);
        var gg = new GameGear(rom, (REGameGear.Core.Cartridge.ICartridge?)null, skipBootRom: false, smsMode: true);
        var log = new System.Text.StringBuilder();

        for (int f = 1; f <= 400; f++)
        {
            gg.RunFrame();
            if (f == 60 || f == 120 || f == 180 || f == 240 || f == 300 || f == 360 || f == 400)
            {
                log.AppendLine($"F={f} PC=0x{gg.Cpu.PC:X4} SP=0x{gg.Cpu.SP:X4} IFF1={gg.Cpu.Iff1} Halted={gg.Cpu.Halted} MemCtrl=0x{gg.Memory.MemoryControl:X2} R0=0x{gg.Vdp.Registers[0]:X2} R1=0x{gg.Vdp.Registers[1]:X2} R10=0x{gg.Vdp.Registers[10]:X2} Irq={gg.Vdp.IrqLine} Op={gg.Memory.Read(gg.Cpu.PC):X2},{gg.Memory.Read((ushort)(gg.Cpu.PC + 1)):X2},{gg.Memory.Read((ushort)(gg.Cpu.PC + 2)):X2}");
            }
        }

        Assert.True(gg.Cpu.Iff1 || gg.Cpu.PC != 0x2720, log.ToString());
        Assert.NotEqual((ushort)0x2720, gg.Cpu.PC);
    }
}
