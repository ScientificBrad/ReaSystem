using System.IO;

namespace ReaMaster.Core.Audio;

/// <summary>
/// Optional Japanese Master System YM2413 (OPLL) FM Sound Unit.
/// Exposed on I/O ports $F0 (address), $F1 (data), and $F2 (audio control/detection)
/// only when FM sound hardware is enabled in HardwareConfig.
/// </summary>
public sealed class Ym2413
{
    private readonly byte[] _registers = new byte[0x40];
    private readonly double[] _phase = new double[9];
    private byte _selectedRegister;
    private byte _audioControl;
    private double _clockHz;

    public Ym2413(double clockHz = HardwareConfig.NtscCpuClockHz)
    {
        _clockHz = clockHz;
        Reset();
    }

    public byte AudioControl => _audioControl;
    public bool PsgOutputEnabled => (_audioControl & 0x01) == 0 || (_audioControl & 0x03) == 0x03;
    public bool FmOutputEnabled => (_audioControl & 0x01) != 0;

    public void SetClockRate(double clockHz)
    {
        _clockHz = clockHz;
    }

    public void Reset()
    {
        Array.Clear(_registers);
        Array.Clear(_phase);
        _selectedRegister = 0;
        _audioControl = 0;
    }

    public void WriteAddress(byte value)
    {
        _selectedRegister = (byte)(value & 0x3F);
    }

    public void WriteData(byte value)
    {
        _registers[_selectedRegister] = value;
    }

    public void WriteAudioControl(byte value)
    {
        _audioControl = (byte)(value & 0x03);
    }

    public byte ReadAudioControl()
    {
        return _audioControl;
    }

    /// <summary>
    /// Lightweight 9-channel OPLL tone synthesis for optional FM playback.
    /// </summary>
    public int NextSample()
    {
        int sum = 0;
        double baseFreqFactor = _clockHz / (72.0 * (1 << 19));

        for (int ch = 0; ch < 9; ch++)
        {
            byte reg20 = _registers[0x20 + ch];
            bool keyOn = (reg20 & 0x10) != 0;
            if (!keyOn)
            {
                continue;
            }

            int fnum = _registers[0x10 + ch] | ((reg20 & 0x01) << 8);
            int block = (reg20 >> 1) & 0x07;
            int volume = _registers[0x30 + ch] & 0x0F;
            if (volume == 15 || fnum == 0)
            {
                continue;
            }

            double freq = fnum * (1 << block) * baseFreqFactor;
            _phase[ch] += (2.0 * Math.PI * freq) / Psg.SampleRate;
            if (_phase[ch] > 2.0 * Math.PI)
            {
                _phase[ch] -= 2.0 * Math.PI;
            }

            double amp = 1400.0 * Math.Pow(10.0, -(volume * 3.0) / 20.0);
            sum += (int)(Math.Sin(_phase[ch]) * amp);
        }

        return sum;
    }

    public void SaveState(BinaryWriter writer)
    {
        writer.Write(_registers);
        writer.Write(_selectedRegister);
        writer.Write(_audioControl);
    }

    public void LoadState(BinaryReader reader)
    {
        byte[] regs = reader.ReadBytes(_registers.Length);
        Buffer.BlockCopy(regs, 0, _registers, 0, regs.Length);
        _selectedRegister = reader.ReadByte();
        _audioControl = reader.ReadByte();
        Array.Clear(_phase);
    }
}
