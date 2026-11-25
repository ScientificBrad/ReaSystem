using REGameGear.Core.Memory;

namespace REGameGear.Core.Peripherals;

public sealed class GameGearInput : IIoPort
{
    public bool Start { get; set; }
    public bool Up { get; set; }
    public bool Down { get; set; }
    public bool Left { get; set; }
    public bool Right { get; set; }
    public bool Button1 { get; set; }
    public bool Button2 { get; set; }

    public byte Read(byte port)
    {
        if (port != 0xDC)
        {
            return 0xFF;
        }

        byte value = 0xFF;

        if (Start)
        {
            value &= 0xFE;
        }

        if (Up)
        {
            value &= 0xFD;
        }

        if (Down)
        {
            value &= 0xFB;
        }

        if (Left)
        {
            value &= 0xF7;
        }

        if (Right)
        {
            value &= 0xEF;
        }

        if (Button1)
        {
            value &= 0xDF;
        }

        if (Button2)
        {
            value &= 0xBF;
        }

        return value;
    }

    public void Write(byte port, byte value)
    {
    }
}
