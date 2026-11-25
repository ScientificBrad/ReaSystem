using REGameGear.Core.Audio;
using REGameGear.Core.Cartridge;
using REGameGear.Core.Cpu;
using REGameGear.Core.Memory;
using REGameGear.Core.Peripherals;
using VdpType = REGameGear.Core.Vdp.Vdp;

namespace REGameGear.Core;

public sealed class GameGear
{
    public GameGear(byte[]? biosRom, ICartridge cartridge, bool skipBootRom = false)
    {
        Cartridge = cartridge;
        Memory = new MemoryBus(biosRom, cartridge);
        Cpu = new Z80(Memory);
        Vdp = new VdpType();
        Psg = new Psg();
        Input = new GameGearInput();
        Memory.AttachIo(Input);

        if (skipBootRom)
        {
            Memory.UnmapBios();
        }
    }

    public GameGear(byte[]? biosRom, byte[] rom, bool skipBootRom = false)
        : this(biosRom, CartridgeFactory.Create(rom), skipBootRom)
    {
    }

    public ICartridge Cartridge { get; }
    public MemoryBus Memory { get; }
    public Z80 Cpu { get; }
    public VdpType Vdp { get; }
    public Psg Psg { get; }
    public GameGearInput Input { get; }
    public uint[] Framebuffer => Vdp.Framebuffer;
    public long TotalCycles { get; private set; }

    public int RunInstruction()
    {
        int cycles = Cpu.Step();
        Memory.Tick(cycles);
        Vdp.Tick(cycles);
        Psg.Tick(cycles);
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
