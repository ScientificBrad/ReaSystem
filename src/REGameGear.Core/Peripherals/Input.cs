using REGameGear.Core.Memory;

namespace REGameGear.Core.Peripherals;

public sealed class GameGearInput : IIoPort
{
    public bool ExportRegion { get; set; } = true;
    public bool Start { get; set; }
    public bool Up { get; set; }
    public bool Down { get; set; }
    public bool Left { get; set; }
    public bool Right { get; set; }
    public bool Button1 { get; set; }
    public bool Button2 { get; set; }

    public byte Read(byte port)
    {
        if (port == 0x00)
        {
            byte value = 0xBF;
            if (ExportRegion)
            {
                value |= 0x40;
            }
            if (Start)
            {
                value &= 0x7F;
            }
            return value;
        }

        if (port == 0xDC || port == 0xC0)
        {
            byte value = 0xFF;
            if (Up) value &= 0xFE;
            if (Down) value &= 0xFD;
            if (Left) value &= 0xFB;
            if (Right) value &= 0xF7;
            if (Button1) value &= 0xEF;
            if (Button2) value &= 0xDF;
            return value;
        }

        return 0xFF;
    }

    public void Write(byte port, byte value)
    {
    }
}
