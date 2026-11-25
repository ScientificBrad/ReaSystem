namespace REGameGear.Core.Audio;

public sealed class Psg
{
    public const int SampleRate = 44100;
    private const double CpuClockHz = 3579545.0;
    private const double CyclesPerSample = CpuClockHz / SampleRate;

    private static readonly short[] VolumeTable =
    {
        4095, 3254, 2584, 2053, 1631, 1295, 1029, 817,
        649, 516, 410, 325, 258, 205, 163, 0
    };

    private readonly int[] _tone = new int[3];
    private readonly int[] _counter = new int[4];
    private readonly int[] _polarity = { 1, 1, 1, 1 };
    private readonly int[] _volume = { 15, 15, 15, 15 };
    private readonly short[] _sampleBuffer = new short[16384];

    private int _latchedChannel;
    private bool _latchedVolume;
    private int _noiseControl;
    private ushort _lfsr = 0x8000;
    private byte _stereoMask = 0xFF;
    private int _dividerCycles;
    private double _sampleAccumulator;
    private int _sampleWritePos;
    private int _sampleReadPos;
    private int _sampleCount;

    public byte StereoMask => _stereoMask;
    public int AvailableSamples => _sampleCount;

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
        _stereoMask = 0xFF;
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

    public void WriteStereo(byte value)
    {
        _stereoMask = value;
    }

    public void Tick(int cycles)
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
            while (_sampleAccumulator >= CyclesPerSample)
            {
                _sampleAccumulator -= CyclesPerSample;
                GenerateSample();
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
                bool white = (_noiseControl & 4) != 0;
                int feedback = white
                    ? ((_lfsr & 1) ^ ((_lfsr >> 3) & 1))
                    : (_lfsr & 1);
                _lfsr = (ushort)((_lfsr >> 1) | (feedback << 15));
            }
        }
    }

    private void GenerateSample()
    {
        int left = 0;
        int right = 0;

        for (int ch = 0; ch < 3; ch++)
        {
            int sample = _polarity[ch] * VolumeTable[_volume[ch]];
            if ((_stereoMask & (1 << (ch + 4))) != 0)
            {
                left += sample;
            }
            if ((_stereoMask & (1 << ch)) != 0)
            {
                right += sample;
            }
        }

        int noiseSample = ((_lfsr & 1) != 0 ? 1 : -1) * VolumeTable[_volume[3]];
        if ((_stereoMask & 0x80) != 0)
        {
            left += noiseSample;
        }
        if ((_stereoMask & 0x08) != 0)
        {
            right += noiseSample;
        }

        PushSample((short)Math.Clamp(left, short.MinValue, short.MaxValue));
        PushSample((short)Math.Clamp(right, short.MinValue, short.MaxValue));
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
}
