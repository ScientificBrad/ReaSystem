using ReaMaster.Core;
using ReaMaster.Core.Audio;
using Xunit;

namespace ReaMaster.Tests;

public sealed class PsgTests
{
    [Fact]
    public void Psg_MonoToneChannel_ProducesOscillatingSamples()
    {
        var psg = new Psg(HardwareConfig.NtscCpuClockHz);

        // Channel 0 tone = 0x14, volume = 0 (max)
        psg.Write(0x80 | 0x04);
        psg.Write(0x01);
        psg.Write(0x90);

        psg.Tick(4000);

        Assert.True(psg.AvailableSamples > 20);
        var samples = new short[psg.AvailableSamples];
        int count = psg.DrainSamples(samples);
        Assert.Equal(samples.Length, count);

        bool hasPositive = false;
        bool hasNegative = false;
        for (int i = 0; i < count; i++)
        {
            if (samples[i] > 0) hasPositive = true;
            if (samples[i] < 0) hasNegative = true;
        }

        Assert.True(hasPositive && hasNegative);
    }

    [Fact]
    public void Psg_NoiseChannel_ProducesNonConstantSignal()
    {
        var psg = new Psg(HardwareConfig.PalCpuClockHz);
        psg.Write(0xE4); // White noise, shift rate 0
        psg.Write(0xF0); // Noise volume = 0 (max)
        psg.Tick(20000);

        var samples = new short[psg.AvailableSamples];
        int count = psg.DrainSamples(samples);
        Assert.True(count > 20);

        bool hasPositive = false;
        bool hasNegative = false;
        for (int i = 0; i < count; i++)
        {
            if (samples[i] > 0) hasPositive = true;
            if (samples[i] < 0) hasNegative = true;
        }

        Assert.True(hasPositive && hasNegative);
    }

    [Fact]
    public void Ym2413_OptionalFmDetectionPort_RespondsOnlyWhenEnabled()
    {
        byte[] rom = new byte[0x8000];
        var smsNoFm = new MasterSystem(null, rom, new HardwareConfig(FmSoundEnabled: false), skipBootRom: true);
        var smsWithFm = new MasterSystem(null, rom, new HardwareConfig(FmSoundEnabled: true), skipBootRom: true);

        smsNoFm.IoBus.Write(0xF2, 0x01);
        Assert.NotEqual((byte)0x01, smsNoFm.IoBus.Read(0xF2));

        smsWithFm.IoBus.Write(0xF2, 0x01);
        Assert.Equal((byte)0x01, smsWithFm.IoBus.Read(0xF2));
    }
}
