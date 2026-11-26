using System;
using System.IO;
using System.Linq;
using ReaMaster.Core;
using ReaMaster.Core.Cartridge;
using ReaMaster.Core.Vdp;
using Xunit;

namespace ReaMaster.Tests;

public sealed class SystemIntegrationTests
{
    [Fact]
    public void MasterSystem_FullSystemRom_RendersVideoGeneratesMonoAudioHandlesVBlankAndPauseNmi()
    {
        byte[] rom = new byte[0x8000];
        int pc = 0x0000;

        void Emit(params byte[] bytes)
        {
            foreach (byte b in bytes) rom[pc++] = b;
        }

        Emit(0xC3, 0x00, 0x01); // JP 0x0100

        // VBlank IRQ handler at 0x0038
        pc = 0x0038;
        Emit(0xF5);             // PUSH AF
        Emit(0xDB, 0xBF);       // IN A, ($BF) clear VDP status
        Emit(0x3A, 0x00, 0xC0); // LD A, ($C000)
        Emit(0x3C);             // INC A
        Emit(0x32, 0x00, 0xC0); // LD ($C000), A
        Emit(0xF1);             // POP AF
        Emit(0xFB);             // EI
        Emit(0xC9);             // RET

        // Console Pause button NMI handler at 0x0066
        pc = 0x0066;
        Emit(0xF5);             // PUSH AF
        Emit(0x3A, 0x03, 0xC0); // LD A, ($C003)
        Emit(0x3C);             // INC A
        Emit(0x32, 0x03, 0xC0); // LD ($C003), A
        Emit(0xF1);             // POP AF
        Emit(0xED, 0x45);       // RETN

        pc = 0x0100;
        Emit(0xF3);             // DI
        Emit(0x31, 0xF0, 0xDF); // LD SP, $DFF0
        Emit(0xED, 0x56);       // IM 1

        // Configure VDP Mode 4, Display + VBlank IRQ, NameTable $3800
        Emit(0x3E, 0x04, 0xD3, 0xBF, 0x3E, 0x80, 0xD3, 0xBF);
        Emit(0x3E, 0x60, 0xD3, 0xBF, 0x3E, 0x81, 0xD3, 0xBF);
        Emit(0x3E, 0xFF, 0xD3, 0xBF, 0x3E, 0x82, 0xD3, 0xBF);

        // CRAM[0] = 0x03 (Pure Red in 6-bit SMS RGB222)
        Emit(0x3E, 0x00, 0xD3, 0xBF, 0x3E, 0xC0, 0xD3, 0xBF);
        Emit(0x3E, 0x03, 0xD3, 0xBE);

        // PSG tone on channel 0
        Emit(0x3E, 0x84, 0xD3, 0x7F);
        Emit(0x3E, 0x01, 0xD3, 0x7F);
        Emit(0x3E, 0x90, 0xD3, 0x7F);

        // Read P1/P2 ports $DC and $DD into RAM
        Emit(0xDB, 0xDC, 0x32, 0x01, 0xC0);
        Emit(0xDB, 0xDD, 0x32, 0x02, 0xC0);

        // Enable interrupts and loop
        Emit(0xFB);
        int loopAddr = pc;
        Emit(0x76); // HALT
        Emit(0x18, (byte)(loopAddr - (pc + 2)));

        var sms = new MasterSystem(null, rom, HardwareConfig.DefaultNtsc, skipBootRom: true);
        sms.Input.Port1.Button1 = true;
        sms.Input.Port2.Left = true;

        for (int f = 0; f < 5; f++)
        {
            if (f == 2) sms.PressPause();
            sms.RunFrame();
        }

        Assert.Equal((byte)5, sms.Memory.Read(0xC000));   // 5 VBlank IRQs
        Assert.Equal((byte)0xEF, sms.Memory.Read(0xC001)); // P1 Button 1 pressed (bit 4 low)
        Assert.Equal((byte)0xFE, sms.Memory.Read(0xC002)); // P2 Left pressed (bit 0 low)
        Assert.Equal((byte)1, sms.Memory.Read(0xC003));   // 1 Pause NMI handled
        Assert.Equal(0xFFFF0000u, sms.Framebuffer[0]);    // Native SMS 6-bit red
        Assert.True(sms.Psg.AvailableSamples > 0);
    }

    [Fact]
    public void MasterSystem_RegionDetectionViaPort3F_DistinguishesExportAndJapan()
    {
        byte[] rom = new byte[0x8000];
        var exportSms = new MasterSystem(null, rom, new HardwareConfig(Region: ConsoleRegion.Export), skipBootRom: true);
        var japanSms = new MasterSystem(null, rom, new HardwareConfig(Region: ConsoleRegion.Japan), skipBootRom: true);

        // Set Port A & B TH as output = 0 (bits 1,3 = 0, bits 5,7 = 0 -> 0x55)
        exportSms.IoBus.Write(0x3F, 0x55);
        japanSms.IoBus.Write(0x3F, 0x55);

        Assert.Equal(0x00, exportSms.IoBus.Read(0xDD) & 0xC0); // Export echoes TH low
        Assert.Equal(0xC0, japanSms.IoBus.Read(0xDD) & 0xC0);  // Japan keeps TH high

        // Set Port A & B TH as output = 1 (0xF5)
        exportSms.IoBus.Write(0x3F, 0xF5);
        Assert.Equal(0xC0, exportSms.IoBus.Read(0xDD) & 0xC0);
    }

    [Fact]
    public void MasterSystem_SaveState_IsDeterministicAcrossRestore()
    {
        byte[] rom = new byte[0x8000];
        rom[0x0000] = 0x3C; // INC A
        rom[0x0001] = 0x32; rom[0x0002] = 0x10; rom[0x0003] = 0xC0; // LD ($C010), A
        rom[0x0004] = 0xC3; rom[0x0005] = 0x00; rom[0x0006] = 0x00; // JP 0x0000

        var sms1 = new MasterSystem(null, rom, HardwareConfig.DefaultNtsc, skipBootRom: true);
        sms1.RunFrame();
        byte[] snapshot = sms1.SaveState();

        sms1.RunFrame();
        sms1.RunFrame();
        ushort expectedPc = sms1.Cpu.PC;
        byte expectedRam = sms1.Memory.Read(0xC010);
        long expectedCycles = sms1.TotalCycles;

        var sms2 = new MasterSystem(null, rom, HardwareConfig.DefaultNtsc, skipBootRom: true);
        sms2.LoadState(snapshot);
        sms2.RunFrame();
        sms2.RunFrame();

        Assert.Equal(expectedPc, sms2.Cpu.PC);
        Assert.Equal(expectedRam, sms2.Memory.Read(0xC010));
        Assert.Equal(expectedCycles, sms2.TotalCycles);
    }

    [Theory]
    [InlineData(VideoStandard.Pal)]
    [InlineData(VideoStandard.Ntsc)]
    public void LocalRom_SonicBios_BootsCleanlyInPalAndNtsc(VideoStandard standard)
    {
        string romPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ROMS", "[BIOS] Sonic The Hedgehog (Europe).sms"));
        if (!File.Exists(romPath)) return;

        var info = RomIdentifier.LoadFromFile(romPath);
        Assert.Equal(DetectedPlatform.MasterSystem, info.Platform);

        var config = new HardwareConfig(standard, SmsModel.MasterSystem2, ConsoleRegion.Export);
        var sms = new MasterSystem(info.RomData, (ICartridge?)null, config, skipBootRom: false);

        for (int f = 0; f < 300; f++)
        {
            sms.RunFrame();
        }

        // Verify display enabled and non-blank framebuffer rendered
        Assert.NotEqual(0, sms.Vdp.Registers[1] & 0x40);
        Assert.True(sms.Framebuffer.Take(256 * 192).Distinct().Count() > 2);
    }

    [Theory]
    [InlineData(VideoStandard.Pal)]
    [InlineData(VideoStandard.Ntsc)]
    public void LocalRom_AlexKiddBios_BootsCleanlyInPalAndNtsc(VideoStandard standard)
    {
        string romPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ROMS", "[BIOS] Alex Kidd in Miracle World (BIOS Version) (World) (Sega Ages).sms"));
        if (!File.Exists(romPath)) return;

        var info = RomIdentifier.LoadFromFile(romPath);
        Assert.Equal(DetectedPlatform.MasterSystem, info.Platform);

        var config = new HardwareConfig(standard, SmsModel.MasterSystem2, ConsoleRegion.Export);
        var sms = new MasterSystem(info.RomData, (ICartridge?)null, config, skipBootRom: false);

        for (int f = 0; f < 300; f++)
        {
            sms.RunFrame();
        }

        Assert.NotEqual(0, sms.Vdp.Registers[1] & 0x40);
        Assert.True(sms.Framebuffer.Take(256 * 192).Distinct().Count() > 2);
    }
}
