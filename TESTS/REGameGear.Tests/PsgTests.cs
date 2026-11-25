using System;
using REGameGear.Core.Audio;
using Xunit;

namespace REGameGear.Tests;

public sealed class PsgTests
{
    [Fact]
    public void Psg_ToneAndStereoPanning_ProduceExpectedChannels()
    {
        var psg = new Psg();

        psg.Write(0x80 | 0x04);
        psg.Write(0x01);
        psg.Write(0x90);
        psg.WriteStereo(0x10);

        psg.Tick(2000);

        Assert.True(psg.AvailableSamples >= 2);
        var samples = new short[psg.AvailableSamples];
        int count = psg.DrainSamples(samples);
        Assert.Equal(samples.Length, count);

        bool leftNonZero = false;
        bool rightAllZero = true;
        for (int i = 0; i + 1 < count; i += 2)
        {
            if (samples[i] != 0)
            {
                leftNonZero = true;
            }
            if (samples[i + 1] != 0)
            {
                rightAllZero = false;
            }
        }

        Assert.True(leftNonZero);
        Assert.True(rightAllZero);
    }

    [Fact]
    public void Psg_NoiseChannel_ProducesNonConstantSignal()
    {
        var psg = new Psg();
        psg.Write(0xE4);
        psg.Write(0xF0);
        psg.Tick(20000);

        var samples = new short[psg.AvailableSamples];
        int count = psg.DrainSamples(samples);
        Assert.True(count > 20);

        bool hasPositive = false;
        bool hasNegative = false;
        for (int i = 0; i < count; i += 2)
        {
            if (samples[i] > 0) hasPositive = true;
            if (samples[i] < 0) hasNegative = true;
        }

        Assert.True(hasPositive && hasNegative);
    }
}
