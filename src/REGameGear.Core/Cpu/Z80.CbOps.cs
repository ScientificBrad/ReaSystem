namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private byte Rlc(byte value)
    {
        byte carry = (byte)(value >> 7);
        byte result = (byte)((value << 1) | carry);
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Rrc(byte value)
    {
        byte carry = (byte)(value & 1);
        byte result = (byte)((value >> 1) | (carry << 7));
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Rl(byte value)
    {
        byte carry = (byte)(value >> 7);
        byte result = (byte)((value << 1) | (F & FlagC));
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Rr(byte value)
    {
        byte carry = (byte)(value & 1);
        byte result = (byte)((value >> 1) | ((F & FlagC) << 7));
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Sla(byte value)
    {
        byte carry = (byte)(value >> 7);
        byte result = (byte)(value << 1);
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Sra(byte value)
    {
        byte carry = (byte)(value & 1);
        byte result = (byte)((value >> 1) | (value & 0x80));
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Sll(byte value)
    {
        byte carry = (byte)(value >> 7);
        byte result = (byte)((value << 1) | 1);
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte Srl(byte value)
    {
        byte carry = (byte)(value & 1);
        byte result = (byte)(value >> 1);
        F = (byte)(SzxyParityTable[result] | carry);
        return result;
    }

    private byte ExecuteShiftRotate(int op, byte value)
    {
        return op switch
        {
            0 => Rlc(value),
            1 => Rrc(value),
            2 => Rl(value),
            3 => Rr(value),
            4 => Sla(value),
            5 => Sra(value),
            6 => Sll(value),
            7 => Srl(value),
            _ => value
        };
    }

    private void BitTest(int bit, byte value, byte xySource)
    {
        byte masked = (byte)(value & (1 << bit));
        byte flags = (byte)((F & FlagC) | FlagH | (xySource & (FlagY | FlagX)));
        if (masked == 0)
        {
            flags |= FlagZ | FlagPV;
        }
        else if (bit == 7)
        {
            flags |= FlagS;
        }
        F = flags;
    }

    private int ExecuteCb()
    {
        byte op = FetchOpcode();
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;

        byte value = GetReg8(z);

        switch (x)
        {
            case 0:
                SetReg8(z, ExecuteShiftRotate(y, value));
                return z == 6 ? 15 : 8;
            case 1:
                BitTest(y, value, z == 6 ? (byte)(WZ >> 8) : value);
                return z == 6 ? 12 : 8;
            case 2:
                SetReg8(z, (byte)(value & ~(1 << y)));
                return z == 6 ? 15 : 8;
            default:
                SetReg8(z, (byte)(value | (1 << y)));
                return z == 6 ? 15 : 8;
        }
    }

    private int ExecuteIndexCb(ushort indexReg)
    {
        sbyte disp = (sbyte)FetchByte();
        byte op = FetchByte();
        ushort addr = (ushort)(indexReg + disp);
        WZ = addr;

        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;

        byte value = ReadByte(addr);

        if (x == 1)
        {
            BitTest(y, value, (byte)(addr >> 8));
            return 16;
        }

        byte result = x switch
        {
            0 => ExecuteShiftRotate(y, value),
            2 => (byte)(value & ~(1 << y)),
            _ => (byte)(value | (1 << y))
        };

        WriteByte(addr, result);
        if (z != 6)
        {
            SetReg8(z, result);
        }

        return 19;
    }
}
