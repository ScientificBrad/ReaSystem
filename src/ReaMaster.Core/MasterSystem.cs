using System.IO;
using ReaMaster.Core.Audio;
using ReaMaster.Core.Cartridge;
using ReaMaster.Core.Cpu;
using ReaMaster.Core.Memory;
using ReaMaster.Core.Peripherals;
using VdpType = ReaMaster.Core.Vdp.Vdp;

namespace ReaMaster.Core;

/// <summary>
/// Standalone Sega Master System (1986) / Sega Master System II (1990) console emulator.
/// </summary>
public sealed class MasterSystem
{
    public const string SaveStateMagic = "RMST0001";

    private readonly bool _skipBootRom;

    public MasterSystem(
        byte[]? biosRom,
        ICartridge? cartridge,
        HardwareConfig? config = null,
        bool skipBootRom = false)
    {
        Config = config ?? HardwareConfig.DefaultNtsc;
        _skipBootRom = skipBootRom;
        Cartridge = cartridge;
        Memory = new MemoryBus(biosRom, cartridge);
        Cpu = new Z80(Memory);
        Vdp = new VdpType(Config.VideoStandard, Config.Model);
        Psg = new Psg(Config.CpuClockHz);
        FmUnit = Config.FmSoundEnabled ? new Ym2413(Config.CpuClockHz) : null;
        Input = new SmsInput(Config.Region);
        IoBus = new SmsIoBus(Memory, Vdp, Psg, Input, FmUnit);
        Memory.AttachIo(IoBus);

        if (skipBootRom || biosRom is null)
        {
            Memory.UnmapBios();
            // Direct cartridge boot sets stack pointer as BIOS normally would
            Cpu.SP = 0xDFF0;
        }
    }

    public MasterSystem(
        byte[]? biosRom,
        byte[] rom,
        HardwareConfig? config = null,
        bool skipBootRom = false,
        string? fileName = null)
        : this(biosRom, CartridgeFactory.Create(rom, fileName), config, skipBootRom)
    {
    }

    public HardwareConfig Config { get; }
    public ICartridge? Cartridge { get; }
    public MemoryBus Memory { get; }
    public SmsIoBus IoBus { get; }
    public Z80 Cpu { get; }
    public VdpType Vdp { get; }
    public Psg Psg { get; }
    public Ym2413? FmUnit { get; }
    public SmsInput Input { get; }
    public uint[] Framebuffer => Vdp.Framebuffer;
    public int ScreenWidth => VdpType.ScreenWidth;
    public int ScreenHeight => Vdp.ActiveHeight;
    public long TotalCycles { get; private set; }

    /// <summary>
    /// Triggers the Master System console Pause button, which asserts the Z80 NMI line.
    /// </summary>
    public void PressPause()
    {
        Cpu.RequestNmi();
    }

    public void Reset()
    {
        Memory.Reset();
        if (_skipBootRom || !Memory.IsBiosMapped)
        {
            Memory.UnmapBios();
        }
        IoBus.Reset();
        Cpu.Reset();
        if (!Memory.IsBiosMapped)
        {
            Cpu.SP = 0xDFF0;
        }
        Vdp.Reset();
        Psg.Reset();
        FmUnit?.Reset();
        TotalCycles = 0;
    }

    public int RunInstruction()
    {
        Cpu.IntLine = Vdp.IrqLine;
        int cycles = Cpu.Step();
        Memory.Tick(cycles);
        Vdp.Tick(cycles);
        UpdateLightPhaser();
        Psg.Tick(cycles, FmUnit);
        Cpu.IntLine = Vdp.IrqLine;
        TotalCycles += cycles;
        return cycles;
    }

    private void UpdateLightPhaser()
    {
        if (!Input.LightPhaserEnabled)
        {
            Input.LightPhaserSensorActive = false;
            return;
        }

        int line = Vdp.CurrentLine;
        int targetY = Math.Clamp(Input.LightPhaserY, 0, Vdp.ActiveHeight - 1);
        int targetX = Math.Clamp(Input.LightPhaserX, 0, 255);

        // Pulse TH low during the horizontal beam window (~24 CPU cycles) on each of 6 scanlines
        // so games like Operation Wolf collect multiple (H, V) samples per trigger pull.
        int targetCycle = (targetX * 160) / 256;
        int lineCyc = Vdp.LineCycles;
        bool inWindow = line >= targetY && line < targetY + 6 &&
                        lineCyc >= targetCycle && lineCyc < targetCycle + 24;

        if (inWindow && !Input.LightPhaserSensorActive)
        {
            byte hVal = (byte)(((targetX >> 1) + 0x16) & 0xFF);
            Vdp.LatchHCounterAt(hVal);
        }
        Input.LightPhaserSensorActive = inWindow;
    }

    public void RunFrame()
    {
        long target = TotalCycles + Vdp.CyclesPerFrame;
        while (TotalCycles < target)
        {
            RunInstruction();
        }
    }

    public byte[] SaveState()
    {
        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);
        writer.Write(System.Text.Encoding.ASCII.GetBytes(SaveStateMagic));
        writer.Write((byte)Config.VideoStandard);
        writer.Write((byte)Config.Model);
        writer.Write((byte)Config.Region);
        writer.Write(Config.FmSoundEnabled);
        writer.Write(TotalCycles);
        Cpu.SaveState(writer);
        Memory.SaveState(writer);
        Vdp.SaveState(writer);
        Psg.SaveState(writer);
        Input.SaveState(writer);
        writer.Write(FmUnit is not null);
        FmUnit?.SaveState(writer);
        writer.Flush();
        return ms.ToArray();
    }

    public void LoadState(byte[] data)
    {
        if (data is null || data.Length < 16)
        {
            throw new InvalidDataException("Invalid ReaMaster save state.");
        }

        using var ms = new MemoryStream(data);
        using var reader = new BinaryReader(ms);
        string magic = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(8));
        if (magic != SaveStateMagic)
        {
            throw new InvalidDataException($"Unsupported save state format '{magic}'. Expected '{SaveStateMagic}'.");
        }

        _ = (VideoStandard)reader.ReadByte();
        _ = (SmsModel)reader.ReadByte();
        _ = (ConsoleRegion)reader.ReadByte();
        _ = reader.ReadBoolean();
        TotalCycles = reader.ReadInt64();
        Cpu.LoadState(reader);
        Memory.LoadState(reader);
        Vdp.LoadState(reader);
        Psg.LoadState(reader);
        Input.LoadState(reader);
        bool hasFm = reader.ReadBoolean();
        if (hasFm && FmUnit is not null)
        {
            FmUnit.LoadState(reader);
        }
    }
}
