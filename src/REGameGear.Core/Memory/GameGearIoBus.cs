using REGameGear.Core.Audio;
using REGameGear.Core.Peripherals;
using VdpType = REGameGear.Core.Vdp.Vdp;

namespace REGameGear.Core.Memory;

public sealed class GameGearIoBus : IIoPort
{
    private readonly MemoryBus _memory;
    private readonly VdpType _vdp;
    private readonly Psg _psg;
    private readonly GameGearInput _input;
    private readonly byte[] _ggPorts = { 0xFF, 0x7F, 0xFF, 0x00, 0xFF, 0x00, 0xFF };
    private byte _ioControl = 0xFF;

    public GameGearIoBus(MemoryBus memory, VdpType vdp, Psg psg, GameGearInput input)
    {
        _memory = memory;
        _vdp = vdp;
        _psg = psg;
        _input = input;
    }

    public void Reset()
    {
        _ggPorts[0] = 0xFF;
        _ggPorts[1] = 0x7F;
        _ggPorts[2] = 0xFF;
        _ggPorts[3] = 0x00;
        _ggPorts[4] = 0xFF;
        _ggPorts[5] = 0x00;
        _ggPorts[6] = 0xFF;
        _ioControl = 0xFF;
    }

    public byte Read(byte port)
    {
        if (port == 0x00)
        {
            return _input.Read(0x00);
        }

        if (port <= 0x06)
        {
            return _ggPorts[port];
        }

        if (port < 0x40)
        {
            return 0xFF;
        }

        if (port < 0x80)
        {
            return (port & 1) == 0 ? _vdp.ReadVCounter() : _vdp.ReadHCounter();
        }

        if (port < 0xC0)
        {
            return (port & 1) == 0 ? _vdp.ReadData() : _vdp.ReadStatus();
        }

        return (port & 1) == 0 ? _input.Read(0xDC) : _input.Read(0xDD);
    }

    public void Write(byte port, byte value)
    {
        if (port <= 0x06)
        {
            _ggPorts[port] = value;
            if (port == 0x06)
            {
                _psg.WriteStereo(value);
            }
            return;
        }

        if (port < 0x40)
        {
            if ((port & 1) == 0)
            {
                _memory.SetMemoryControl(value);
            }
            else
            {
                _ioControl = value;
            }
            return;
        }

        if (port < 0x80)
        {
            _psg.Write(value);
            return;
        }

        if (port < 0xC0)
        {
            if ((port & 1) == 0)
            {
                _vdp.WriteData(value);
            }
            else
            {
                _vdp.WriteControl(value);
            }
        }
    }
}
