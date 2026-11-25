namespace REGameGear.Core.Vdp;

public sealed class Vdp
{
    public const int Width = 160;
    public const int Height = 144;
    public const int LinesPerFrame = 262;
    public const int CyclesPerLine = 228;
    public const int CyclesPerFrame = LinesPerFrame * CyclesPerLine;

    public byte[] Vram { get; } = new byte[0x4000];
    public byte[] Cram { get; } = new byte[32];
    public uint[] Framebuffer { get; } = new uint[Width * Height];
    public long CycleCount { get; private set; }

    public void Tick(int cycles)
    {
        CycleCount += cycles;
    }
}
