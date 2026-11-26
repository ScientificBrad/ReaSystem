using System.IO;

namespace ReaMaster.Core.Audio;

/// <summary>
/// Sega Master System SN76489-compatible mono Programmable Sound Generator (PSG).
/// 3 tone channels + 1 16-bit LFSR noise channel, clocked at CPU clock / 16.
/// </summary>
public sealed class Psg
{
    public const int SampleRate = 44100;

    // 2 dB attenuation per step; volume 15 is silent.
    // Scaled so all 4 channels summed stay comfortably within signed 16-bit PCM range.
    private static readonly short[] VolumeTable =
    {
        6000, 4766, 3786, 3007, 2389, 1898, 1507, 1197,
        951, 756, 600, 477, 379, 301, 239, 0
    };

    private readonly int[] _tone = new int[3];
    private readonly int[] _counter = new int[4];
    private readonly int[] _polarity = { 1, 1, 1, 1 };
    private readonly int[] _volume = { 15, 15, 15, 15 };
    private readonly short[] _sampleBuffer = new short[16384];

    private double _cyclesPerSample;
    private int _latchedChannel;
    private bool _latchedVolume;
    private int _noiseControl;
    private ushort _lfsr = 0x8000;
    private int _dividerCycles;
    private double _sampleAccumulator;
    private int _sampleWritePos;
    private int _sampleReadPos;
    private int _sampleCount;

    public Psg(double cpuClockHz = HardwareConfig.NtscCpuClockHz)
    {
        SetClockRate(cpuClockHz);
        Reset();
    }

    public int AvailableSamples => _sampleCount;
    public int LatchedChannel => _latchedChannel;
    public ushort Lfsr => _lfsr;

    public void SetClockRate(double cpuClockHz)
    {
        _cyclesPerSample = cpuClockHz / SampleRate;
    }

    public void Reset()
    {
        Array.Clear(_tone);
        Array.Clear(_counter);
        Array.Fill(_polarity, 1);
        Array.Fill(_volume, 15);
        _latchedChannel = 0;
        _latchedVolume = false;
        _noiseControl = 0;
        _lfsr = 0x8000;
        _dividerCycles = 0;
        _sampleAccumulator = 0;
        _sampleWritePos = 0;
        _sampleReadPos = 0;
        _sampleCount = 0;
    }

    public void Write(byte value)
    {
        if ((value & 0x80) != 0)
        {
            _latchedChannel = (value >> 5) & 3;
            _latchedVolume = (value & 0x10) != 0;

            if (_latchedVolume)
            {
                _volume[_latchedChannel] = value & 0x0F;
            }
            else if (_latchedChannel < 3)
            {
                _tone[_latchedChannel] = (_tone[_latchedChannel] & 0x3F0) | (value & 0x0F);
            }
            else
            {
                _noiseControl = value & 0x07;
                _lfsr = 0x8000;
            }
        }
        else
        {
            if (_latchedVolume)
            {
                _volume[_latchedChannel] = value & 0x0F;
            }
            else if (_latchedChannel < 3)
            {
                _tone[_latchedChannel] = (_tone[_latchedChannel] & 0x00F) | ((value & 0x3F) << 4);
            }
            else
            {
                _noiseControl = value & 0x07;
                _lfsr = 0x8000;
            }
        }
    }

    public void Tick(int cycles, Ym2413? fmUnit = null)
    {
        int remaining = cycles;
        while (remaining > 0)
        {
            int step = Math.Min(remaining, 16 - _dividerCycles);
            remaining -= step;
            _dividerCycles += step;
            if (_dividerCycles >= 16)
            {
                _dividerCycles -= 16;
                StepClock();
            }

            _sampleAccumulator += step;
            while (_sampleAccumulator >= _cyclesPerSample)
            {
                _sampleAccumulator -= _cyclesPerSample;
                GenerateSample(fmUnit);
            }
        }
    }

    public int DrainSamples(Span<short> destination)
    {
        int toRead = Math.Min(destination.Length, _sampleCount);
        for (int i = 0; i < toRead; i++)
        {
            destination[i] = _sampleBuffer[_sampleReadPos];
            _sampleReadPos = (_sampleReadPos + 1) % _sampleBuffer.Length;
        }
        _sampleCount -= toRead;
        return toRead;
    }

    private void StepClock()
    {
        for (int ch = 0; ch < 3; ch++)
        {
            _counter[ch]--;
            if (_counter[ch] <= 0)
            {
                int period = _tone[ch];
                _counter[ch] = period == 0 ? 1 : period;
                if (period > 1)
                {
                    _polarity[ch] = -_polarity[ch];
                }
                else
                {
                    _polarity[ch] = 1;
                }
            }
        }

        _counter[3]--;
        if (_counter[3] <= 0)
        {
            int shiftRate = _noiseControl & 3;
            _counter[3] = shiftRate switch
            {
                0 => 0x10,
                1 => 0x20,
                2 => 0x40,
                _ => _tone[2] == 0 ? 1 : _tone[2]
            };

            _polarity[3] = -_polarity[3];
            if (_polarity[3] == 1)
            {
                // Sega SMS VDP SN76489: 16-bit LFSR, white noise taps at bits 0 and 3
                bool white = (_noiseControl & 4) != 0;
                int feedback = white
                    ? ((_lfsr & 1) ^ ((_lfsr >> 3) & 1))
                    : (_lfsr & 1);
                _lfsr = (ushort)((_lfsr >> 1) | (feedback << 15));
            }
        }
    }

    private void GenerateSample(Ym2413? fmUnit)
    {
        int mix = 0;

        bool psgEnabled = fmUnit is null || fmUnit.PsgOutputEnabled;
        if (psgEnabled)
        {
            for (int ch = 0; ch < 3; ch++)
            {
                mix += _polarity[ch] * VolumeTable[_volume[ch]];
            }

            mix += ((_lfsr & 1) != 0 ? 1 : -1) * VolumeTable[_volume[3]];
        }

        if (fmUnit is not null && fmUnit.FmOutputEnabled)
        {
            mix += fmUnit.NextSample();
        }

        PushSample((short)Math.Clamp(mix, short.MinValue, short.MaxValue));
    }

    private void PushSample(short sample)
    {
        if (_sampleCount >= _sampleBuffer.Length)
        {
            _sampleReadPos = (_sampleReadPos + 1) % _sampleBuffer.Length;
            _sampleCount--;
        }

        _sampleBuffer[_sampleWritePos] = sample;
        _sampleWritePos = (_sampleWritePos + 1) % _sampleBuffer.Length;
        _sampleCount++;
    }

    public void SaveState(BinaryWriter writer)
    {
        for (int i = 0; i < 3; i++) writer.Write(_tone[i]);
        for (int i = 0; i < 4; i++) writer.Write(_counter[i]);
        for (int i = 0; i < 4; i++) writer.Write(_polarity[i]);
        for (int i = 0; i < 4; i++) writer.Write(_volume[i]);
        writer.Write(_latchedChannel);
        writer.Write(_latchedVolume);
        writer.Write(_noiseControl);
        writer.Write(_lfsr);
        writer.Write(_dividerCycles);
        writer.Write(_sampleAccumulator);
    }

    public void LoadState(BinaryReader reader)
    {
        for (int i = 0; i < 3; i++) _tone[i] = reader.ReadInt32();
        for (int i = 0; i < 4; i++) _counter[i] = reader.ReadInt32();
        for (int i = 0; i < 4; i++) _polarity[i] = reader.ReadInt32();
        for (int i = 0; i < 4; i++) _volume[i] = reader.ReadInt32();
        _latchedChannel = reader.ReadInt32();
        _latchedVolume = reader.ReadBoolean();
        _noiseControl = reader.ReadInt32();
        _lfsr = reader.ReadUInt16();
        _dividerCycles = reader.ReadInt32();
        _sampleAccumulator = reader.ReadDouble();
        _sampleWritePos = 0;
        _sampleReadPos = 0;
        _sampleCount = 0;
    }
}
