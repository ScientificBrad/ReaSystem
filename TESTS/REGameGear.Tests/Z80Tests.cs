using System.Collections.Generic;
using REGameGear.Core.Cartridge;
using REGameGear.Core.Cpu;
using REGameGear.Core.Memory;
using Xunit;

namespace REGameGear.Tests;

public sealed class Z80Tests
{
    private sealed class TestIo : IIoPort
    {
        public Dictionary<byte, byte> Inputs { get; } = new();
        public List<(byte Port, byte Value)> Outputs { get; } = new();

        public byte Read(byte port) => Inputs.TryGetValue(port, out byte val) ? val : (byte)0xFF;

        public void Write(byte port, byte value) => Outputs.Add((port, value));
    }

    private static (Z80 Cpu, MemoryBus Bus, TestIo Io) CreateCpu(params byte[] program)
    {
        byte[] rom = new byte[0x8000];
        program.CopyTo(rom, 0);
        var bus = new MemoryBus(null, new LinearCartridge(rom));
        var io = new TestIo();
        bus.AttachIo(io);
        var cpu = new Z80(bus);
        cpu.SP = 0xDFF0;
        return (cpu, bus, io);
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0xFF)]
    [InlineData(0xA5)]
    [InlineData(0x5A)]
    public void ResAndSet_RegisterAndMemory_PreserveAllFlags(byte initialFlags)
    {
        var (cpu, bus, _) = CreateCpu(
            0xCB, 0xC0,
            0xCB, 0x80,
            0xCB, 0xFE,
            0xCB, 0xBE,
            0xDD, 0xCB, 0x02, 0xD6,
            0xDD, 0xCB, 0x02, 0x96,
            0xFD, 0xCB, 0xFE, 0xC0,
            0xFD, 0xCB, 0xFE, 0x81);

        cpu.B = 0x00;
        cpu.C = 0xFF;
        cpu.HL = 0xC000;
        cpu.IX = 0xC010;
        cpu.IY = 0xC020;
        bus.Write(0xC000, 0x00);
        bus.Write(0xC012, 0x00);
        bus.Write(0xC01E, 0x00);
        cpu.F = initialFlags;

        Assert.Equal(8, cpu.Step());
        Assert.Equal((byte)0x01, cpu.B);
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(8, cpu.Step());
        Assert.Equal((byte)0x00, cpu.B);
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(15, cpu.Step());
        Assert.Equal((byte)0x80, bus.Read(0xC000));
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(15, cpu.Step());
        Assert.Equal((byte)0x00, bus.Read(0xC000));
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(23, cpu.Step());
        Assert.Equal((byte)0x04, bus.Read(0xC012));
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(23, cpu.Step());
        Assert.Equal((byte)0x00, bus.Read(0xC012));
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(23, cpu.Step());
        Assert.Equal((byte)0x01, bus.Read(0xC01E));
        Assert.Equal((byte)0x01, cpu.B);
        Assert.Equal(initialFlags, cpu.F);

        Assert.Equal(23, cpu.Step());
        Assert.Equal((byte)0x00, bus.Read(0xC01E));
        Assert.Equal((byte)0x00, cpu.C);
        Assert.Equal(initialFlags, cpu.F);
    }

    [Fact]
    public void IgnoredAndChainedDdFdPrefixes_AccountCyclesAndRefreshConsistently()
    {
        var (cpu, _, _) = CreateCpu(
            0xDD, 0x00,
            0xDD, 0xDD, 0x00,
            0xDD, 0xFD, 0x21, 0x34, 0x12,
            0xDD, 0xED, 0x44,
            0xDD, 0xEB);

        cpu.R = 0x00;
        Assert.Equal(8, cpu.Step());
        Assert.Equal((byte)2, cpu.R);

        Assert.Equal(12, cpu.Step());
        Assert.Equal((byte)5, cpu.R);

        Assert.Equal(18, cpu.Step());
        Assert.Equal((ushort)0x1234, cpu.IY);
        Assert.Equal((byte)8, cpu.R);

        cpu.A = 0x05;
        Assert.Equal(12, cpu.Step());
        Assert.Equal((byte)0xFB, cpu.A);
        Assert.Equal((byte)11, cpu.R);

        cpu.DE = 0x1111;
        cpu.HL = 0x2222;
        cpu.IX = 0x3333;
        Assert.Equal(8, cpu.Step());
        Assert.Equal((ushort)0x2222, cpu.DE);
        Assert.Equal((ushort)0x1111, cpu.HL);
        Assert.Equal((ushort)0x3333, cpu.IX);
        Assert.Equal((byte)13, cpu.R);
    }

    [Fact]
    public void IndexedInstructions_TimingsDisplacementAndHLInteraction()
    {
        var (cpu, bus, _) = CreateCpu(
            0xDD, 0x21, 0x10, 0xC0,
            0xDD, 0x36, 0x02, 0x42,
            0xDD, 0x66, 0x02,
            0xDD, 0x74, 0x03,
            0xDD, 0x34, 0x03,
            0xDD, 0xCB, 0x03, 0x46,
            0xDD, 0xE5,
            0xFD, 0xE1,
            0xDD, 0xE9);

        cpu.H = 0x99;
        cpu.R = 0x00;

        Assert.Equal(14, cpu.Step());
        Assert.Equal((ushort)0xC010, cpu.IX);

        Assert.Equal(19, cpu.Step());
        Assert.Equal((byte)0x42, bus.Read(0xC012));

        Assert.Equal(19, cpu.Step());
        Assert.Equal((byte)0x42, cpu.H);
        Assert.Equal((ushort)0xC010, cpu.IX);

        Assert.Equal(19, cpu.Step());
        Assert.Equal((byte)0x42, bus.Read(0xC013));

        Assert.Equal(23, cpu.Step());
        Assert.Equal((byte)0x43, bus.Read(0xC013));

        byte rBeforeBit = cpu.R;
        Assert.Equal(20, cpu.Step());
        Assert.Equal((byte)(rBeforeBit + 2), cpu.R);
        Assert.Equal(0, cpu.F & 0x40);

        Assert.Equal(15, cpu.Step());
        Assert.Equal(14, cpu.Step());
        Assert.Equal((ushort)0xC010, cpu.IY);

        Assert.Equal(8, cpu.Step());
        Assert.Equal((ushort)0xC010, cpu.PC);
    }

    [Fact]
    public void Daa_AllBcdAdditions_ProduceExactResultsAndCarry()
    {
        var (cpu, _, _) = CreateCpu(0x80, 0x27, 0x88, 0x27);

        for (int carryIn = 0; carryIn <= 1; carryIn++)
        {
            for (int x = 0; x < 100; x++)
            {
                for (int y = 0; y < 100; y++)
                {
                    byte bcdX = (byte)(((x / 10) << 4) | (x % 10));
                    byte bcdY = (byte)(((y / 10) << 4) | (y % 10));
                    int expected = x + y + carryIn;
                    byte expectedBcd = (byte)((((expected % 100) / 10) << 4) | (expected % 10));
                    bool expectedCarry = expected >= 100;

                    cpu.PC = (ushort)(carryIn == 0 ? 0 : 2);
                    cpu.A = bcdX;
                    cpu.B = bcdY;
                    cpu.F = (byte)carryIn;

                    Assert.Equal(4, cpu.Step());
                    Assert.Equal(4, cpu.Step());

                    Assert.Equal(expectedBcd, cpu.A);
                    Assert.Equal(expectedCarry, (cpu.F & 0x01) != 0);
                    Assert.Equal(0, cpu.F & 0x02);
                    Assert.Equal(expectedBcd == 0, (cpu.F & 0x40) != 0);
                }
            }
        }
    }

    [Fact]
    public void Daa_AllBcdSubtractions_ProduceExactResultsAndBorrow()
    {
        var (cpu, _, _) = CreateCpu(0x90, 0x27, 0x98, 0x27);

        for (int borrowIn = 0; borrowIn <= 1; borrowIn++)
        {
            for (int x = 0; x < 100; x++)
            {
                for (int y = 0; y < 100; y++)
                {
                    byte bcdX = (byte)(((x / 10) << 4) | (x % 10));
                    byte bcdY = (byte)(((y / 10) << 4) | (y % 10));
                    int diff = x - y - borrowIn;
                    bool expectedBorrow = diff < 0;
                    int mod = expectedBorrow ? diff + 100 : diff;
                    byte expectedBcd = (byte)(((mod / 10) << 4) | (mod % 10));

                    cpu.PC = (ushort)(borrowIn == 0 ? 0 : 2);
                    cpu.A = bcdX;
                    cpu.B = bcdY;
                    cpu.F = (byte)borrowIn;

                    Assert.Equal(4, cpu.Step());
                    Assert.Equal(4, cpu.Step());

                    Assert.Equal(expectedBcd, cpu.A);
                    Assert.Equal(expectedBorrow, (cpu.F & 0x01) != 0);
                    Assert.NotEqual(0, cpu.F & 0x02);
                    Assert.Equal(expectedBcd == 0, (cpu.F & 0x40) != 0);
                }
            }
        }
    }

    [Fact]
    public void Djnz_ActualOpcode_LoopsWithExactCyclesAndPreservesFlags()
    {
        var (cpu, _, _) = CreateCpu(
            0x06, 0x04,
            0x0C,
            0x10, 0xFD);

        cpu.C = 0x00;
        cpu.F = 0x01;

        Assert.Equal(7, cpu.Step());

        int djnzTakenCycles = 0;
        int djnzNotTakenCycles = 0;
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(4, cpu.Step());
            byte flagsBeforeDjnz = cpu.F;
            int cycles = cpu.Step();
            Assert.Equal(flagsBeforeDjnz, cpu.F);
            if (i < 3)
            {
                djnzTakenCycles += cycles;
                Assert.Equal(13, cycles);
                Assert.Equal((ushort)2, cpu.PC);
            }
            else
            {
                djnzNotTakenCycles += cycles;
                Assert.Equal(8, cycles);
                Assert.Equal((ushort)5, cpu.PC);
            }
        }

        Assert.Equal((byte)0, cpu.B);
        Assert.Equal((byte)4, cpu.C);
        Assert.Equal(39, djnzTakenCycles);
        Assert.Equal(8, djnzNotTakenCycles);
    }
}
