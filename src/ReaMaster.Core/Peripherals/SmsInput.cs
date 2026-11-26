using System.IO;

namespace ReaMaster.Core.Peripherals;

public sealed class ControllerState
{
    public bool Up { get; set; }
    public bool Down { get; set; }
    public bool Left { get; set; }
    public bool Right { get; set; }
    public bool Button1 { get; set; }
    public bool Button2 { get; set; }

    public void Clear()
    {
        Up = Down = Left = Right = Button1 = Button2 = false;
    }
}

/// <summary>
/// Sega Master System dual controller ports ($DC / $DD) and I/O port direction/level control ($3F).
/// </summary>
public sealed class SmsInput
{
    private byte _ioControl = 0xFF;

    public SmsInput(ConsoleRegion region = ConsoleRegion.Export)
    {
        Region = region;
    }

    public ConsoleRegion Region { get; set; }
    public ControllerState Port1 { get; } = new();
    public ControllerState Port2 { get; } = new();
    public bool ResetButton { get; set; }
    public byte IoControl => _ioControl;

    // Optional Sega Light Phaser peripheral on Port 1
    public bool LightPhaserEnabled { get; set; }
    public int LightPhaserX { get; set; } = 128;
    public int LightPhaserY { get; set; } = 96;
    public bool LightPhaserTrigger { get; set; }
    public bool LightPhaserSensorActive { get; set; }

    public void Reset()
    {
        _ioControl = 0xFF;
        ResetButton = false;
    }

    public void WriteIoControl(byte value)
    {
        _ioControl = value;
    }

    /// <summary>
    /// Port $DC (even $C0-$FF):
    /// Bit 0: P1 Up, Bit 1: P1 Down, Bit 2: P1 Left, Bit 3: P1 Right,
    /// Bit 4: P1 Button 1 (TL), Bit 5: P1 Button 2 (TR),
    /// Bit 6: P2 Up, Bit 7: P2 Down.
    /// All active-low.
    /// </summary>
    public byte ReadPortA()
    {
        byte value = 0xFF;
        if (Port1.Up) value &= 0xFE;
        if (Port1.Down) value &= 0xFD;
        if (Port1.Left) value &= 0xFB;
        if (Port1.Right) value &= 0xF7;
        if (Port1.Button1 || (LightPhaserEnabled && LightPhaserTrigger)) value &= 0xEF;
        if (Port1.Button2) value &= 0xDF;
        if (Port2.Up) value &= 0xBF;
        if (Port2.Down) value &= 0x7F;

        // Export SMS allows Port A TR (bit 5) to be driven as output when $3F bit 0 == 0
        if (Region == ConsoleRegion.Export && (_ioControl & 0x01) == 0)
        {
            if ((_ioControl & 0x10) != 0)
            {
                value |= 0x20;
            }
            else
            {
                value &= 0xDF;
            }
        }

        return value;
    }

    /// <summary>
    /// Port $DD (odd $C0-$FF):
    /// Bit 0: P2 Left, Bit 1: P2 Right, Bit 2: P2 Button 1 (TL), Bit 3: P2 Button 2 (TR),
    /// Bit 4: Reset button (active low), Bit 5: Unused (1),
    /// Bit 6: Port A TH, Bit 7: Port B TH.
    /// </summary>
    public byte ReadPortB()
    {
        byte value = 0xFF;
        if (Port2.Left) value &= 0xFE;
        if (Port2.Right) value &= 0xFD;
        if (Port2.Button1) value &= 0xFB;
        if (Port2.Button2) value &= 0xF7;
        if (ResetButton) value &= 0xEF;

        if (Region == ConsoleRegion.Export)
        {
            // Port B TR (bit 3) driven as output when $3F bit 2 == 0
            if ((_ioControl & 0x04) == 0)
            {
                if ((_ioControl & 0x40) != 0)
                {
                    value |= 0x08;
                }
                else
                {
                    value &= 0xF7;
                }
            }

            // Port A TH (bit 6) driven as output when $3F bit 1 == 0
            if ((_ioControl & 0x02) == 0)
            {
                if ((_ioControl & 0x20) != 0)
                {
                    value |= 0x40;
                }
                else
                {
                    value &= 0xBF;
                }
            }
            else if (LightPhaserEnabled && LightPhaserSensorActive)
            {
                // Light Phaser pulls Port A TH low when electron beam hits the photodiode
                value &= 0xBF;
            }

            // Port B TH (bit 7) driven as output when $3F bit 3 == 0
            if ((_ioControl & 0x08) == 0)
            {
                if ((_ioControl & 0x80) != 0)
                {
                    value |= 0x80;
                }
                else
                {
                    value &= 0x7F;
                }
            }
        }

        return value;
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_ioControl);
        writer.Write((byte)Region);
    }

    public void LoadState(BinaryReader reader)
    {
        _ioControl = reader.ReadByte();
        Region = (ConsoleRegion)reader.ReadByte();
    }
}
