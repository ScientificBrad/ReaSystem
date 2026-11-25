using REGameGear.Core.Audio;
using REGameGear.Core.Cartridge;
using REGameGear.Core.Cpu;
using REGameGear.Core.Memory;
using REGameGear.Core.Peripherals;
using VdpType = REGameGear.Core.Vdp.Vdp;

namespace REGameGear.Core;

public sealed class GameGear
{
    private readonly bool _skipBootRom;

    public GameGear(byte[]? biosRom, ICartridge? cartridge, bool skipBootRom = false, bool smsMode = false)
    {
        _skipBootRom = skipBootRom;
        Cartridge = cartridge;
        Memory = new MemoryBus(biosRom, cartridge);
        Cpu = new Z80(Memory);
        Vdp = new VdpType { IsSmsMode = smsMode };
        Psg = new Psg();
        Input = new GameGearInput();
        IoBus = new GameGearIoBus(Memory, Vdp, Psg, Input);
        Memory.AttachIo(IoBus);

        if (skipBootRom)
        {
            Memory.UnmapBios();
        }
    }

    public GameGear(byte[]? biosRom, byte[] rom, bool skipBootRom = false, bool smsMode = false)
        : this(biosRom, CartridgeFactory.Create(rom), skipBootRom, smsMode)
    {
    }

    public ICartridge? Cartridge { get; }
    public MemoryBus Memory { get; }
    public GameGearIoBus IoBus { get; }
    public Z80 Cpu { get; }
    public VdpType Vdp { get; }
    public Psg Psg { get; }
    public GameGearInput Input { get; }
    public uint[] Framebuffer => Vdp.Framebuffer;
    public long TotalCycles { get; private set; }

    public void Reset()
    {
        Memory.Reset();
        if (_skipBootRom)
        {
            Memory.UnmapBios();
        }
        IoBus.Reset();
        Cpu.Reset();
        Vdp.Reset();
        Psg.Reset();
        TotalCycles = 0;
    }

    public int RunInstruction()
    {
        Cpu.IntLine = Vdp.IrqLine;
        int cycles = Cpu.Step();
        Memory.Tick(cycles);
        Vdp.Tick(cycles);
        Psg.Tick(cycles);
        Cpu.IntLine = Vdp.IrqLine;
        TotalCycles += cycles;
        return cycles;
    }

    public void RunFrame()
    {
        long target = TotalCycles + VdpType.CyclesPerFrame;
        while (TotalCycles < target)
        {
            RunInstruction();
        }
    }
}
