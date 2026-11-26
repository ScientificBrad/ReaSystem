using ReaMaster.Core.Audio;
using ReaMaster.Core.Peripherals;
using VdpType = ReaMaster.Core.Vdp.Vdp;

namespace ReaMaster.Core.Memory;

/// <summary>
/// Authentic Sega Master System I/O port decoder (A7, A6, A0 decoding).
/// No Game Gear ports ($00-$06, stereo register $06, serial/link ports).
/// </summary>
public sealed class SmsIoBus : IIoPort
{
    private readonly MemoryBus _memory;
    private readonly VdpType _vdp;
    private readonly Psg _psg;
    private readonly SmsInput _input;
    private readonly Ym2413? _fmUnit;

    public SmsIoBus(MemoryBus memory, VdpType vdp, Psg psg, SmsInput input, Ym2413? fmUnit = null)
    {
        _memory = memory;
        _vdp = vdp;
        _psg = psg;
        _input = input;
        _fmUnit = fmUnit;
    }

    public void Reset()
    {
        _input.Reset();
        _fmUnit?.Reset();
    }

    public byte Read(byte port)
    {
        // Optional Japanese YM2413 FM detection/audio control port ($F2)
        if (_fmUnit is not null && port == 0xF2)
        {
            return _fmUnit.ReadAudioControl();
        }

        if (port < 0x40)
        {
            // Open bus on Master System for reads in $00-$3F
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

        // $C0-$FF: Controller ports (only active when I/O chip is enabled in $3E)
        if (!_memory.IsIoEnabled)
        {
            return 0xFF;
        }

        return (port & 1) == 0 ? _input.ReadPortA() : _input.ReadPortB();
    }

    public void Write(byte port, byte value)
    {
        // Optional Japanese YM2413 FM sound unit ($F0 address, $F1 data, $F2 control)
        if (_fmUnit is not null)
        {
            if (port == 0xF0)
            {
                _fmUnit.WriteAddress(value);
                return;
            }
            if (port == 0xF1)
            {
                _fmUnit.WriteData(value);
                return;
            }
            if (port == 0xF2)
            {
                _fmUnit.WriteAudioControl(value);
                return;
            }
        }

        if (port < 0x40)
        {
            if ((port & 1) == 0)
            {
                _memory.SetMemoryControl(value);
            }
            else
            {
                // Latch VDP H-counter on TH low->high transitions (Light Phaser / region check)
                byte prev = _input.IoControl;
                _input.WriteIoControl(value);
                if (((prev & 0xA0) == 0) && ((value & 0xA0) != 0))
                {
                    _vdp.LatchHCounter();
                }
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
