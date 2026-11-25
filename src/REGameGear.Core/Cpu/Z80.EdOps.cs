namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private int ExecuteEd()
    {
        byte op = FetchOpcode();
        if (op < 0x40 || op >= 0xC0)
        {
            return 8;
        }

        if (op >= 0xA0)
        {
            return ExecuteEdBlock(op);
        }

        int y = (op >> 3) & 7;
        int z = op & 7;
        int p = y >> 1;
        int q = y & 1;

        switch (z)
        {
            case 0:
            {
                byte val = _memory.In(C);
                WZ = (ushort)(BC + 1);
                if (y != 6)
                {
                    SetReg8(y, val);
                }
                F = (byte)((F & FlagC) | SzxyParityTable[val]);
                return 12;
            }
            case 1:
            {
                byte val = y == 6 ? (byte)0 : GetReg8(y);
                _memory.Out(C, val);
                WZ = (ushort)(BC + 1);
                return 12;
            }
            case 2:
                if (q == 0)
                {
                    SbcHl(GetRegPair(p));
                }
                else
                {
                    AdcHl(GetRegPair(p));
                }
                return 15;
            case 3:
            {
                ushort addr = FetchWord();
                WZ = (ushort)(addr + 1);
                if (q == 0)
                {
                    WriteWord(addr, GetRegPair(p));
                }
                else
                {
                    SetRegPair(p, ReadWord(addr));
                }
                return 20;
            }
            case 4:
            {
                byte old = A;
                A = 0;
                SubA(old, 0);
                return 8;
            }
            case 5:
                Iff1 = Iff2;
                PC = Pop();
                WZ = PC;
                return 14;
            case 6:
                InterruptMode = (y & 3) switch
                {
                    2 => 1,
                    3 => 2,
                    _ => 0
                };
                return 8;
            default:
                return ExecuteEdMisc(op);
        }
    }

    private int ExecuteEdMisc(byte op)
    {
        switch (op)
        {
            case 0x47:
                I = A;
                return 9;
            case 0x4F:
                R = A;
                return 9;
            case 0x57:
                A = I;
                F = (byte)((F & FlagC) | SzxyTable[A] | (Iff2 ? FlagPV : 0));
                return 9;
            case 0x5F:
                A = R;
                F = (byte)((F & FlagC) | SzxyTable[A] | (Iff2 ? FlagPV : 0));
                return 9;
            case 0x67:
            {
                byte m = ReadByte(HL);
                WriteByte(HL, (byte)((A << 4) | (m >> 4)));
                A = (byte)((A & 0xF0) | (m & 0x0F));
                WZ = (ushort)(HL + 1);
                F = (byte)((F & FlagC) | SzxyParityTable[A]);
                return 18;
            }
            case 0x6F:
            {
                byte m = ReadByte(HL);
                WriteByte(HL, (byte)((m << 4) | (A & 0x0F)));
                A = (byte)((A & 0xF0) | (m >> 4));
                WZ = (ushort)(HL + 1);
                F = (byte)((F & FlagC) | SzxyParityTable[A]);
                return 18;
            }
            default:
                return 8;
        }
    }

    private int ExecuteEdBlock(byte op)
    {
        switch (op)
        {
            case 0xA0: return BlockLoad(1, false);
            case 0xA8: return BlockLoad(-1, false);
            case 0xB0: return BlockLoad(1, true);
            case 0xB8: return BlockLoad(-1, true);
            case 0xA1: return BlockCompare(1, false);
            case 0xA9: return BlockCompare(-1, false);
            case 0xB1: return BlockCompare(1, true);
            case 0xB9: return BlockCompare(-1, true);
            case 0xA2: return BlockIn(1, false);
            case 0xAA: return BlockIn(-1, false);
            case 0xB2: return BlockIn(1, true);
            case 0xBA: return BlockIn(-1, true);
            case 0xA3: return BlockOut(1, false);
            case 0xAB: return BlockOut(-1, false);
            case 0xB3: return BlockOut(1, true);
            case 0xBB: return BlockOut(-1, true);
            default: return 8;
        }
    }

    private int BlockLoad(int step, bool repeat)
    {
        byte val = ReadByte(HL);
        WriteByte(DE, val);
        HL = (ushort)(HL + step);
        DE = (ushort)(DE + step);
        BC--;
        int n = val + A;
        F = (byte)((F & (FlagS | FlagZ | FlagC))
            | (n & FlagX)
            | ((n & 0x02) != 0 ? FlagY : 0)
            | (BC != 0 ? FlagPV : 0));
        if (repeat && BC != 0)
        {
            PC -= 2;
            WZ = (ushort)(PC + 1);
            return 21;
        }
        return 16;
    }

    private int BlockCompare(int step, bool repeat)
    {
        byte val = ReadByte(HL);
        HL = (ushort)(HL + step);
        BC--;
        int diff = A - val;
        int half = (A & 0x0F) - (val & 0x0F);
        int n = diff - (half < 0 ? 1 : 0);
        F = (byte)((F & FlagC)
            | (diff & FlagS)
            | ((byte)diff == 0 ? FlagZ : 0)
            | (half < 0 ? FlagH : 0)
            | FlagN
            | (BC != 0 ? FlagPV : 0)
            | (n & FlagX)
            | ((n & 0x02) != 0 ? FlagY : 0));
        if (repeat && BC != 0 && (byte)diff != 0)
        {
            PC -= 2;
            WZ = (ushort)(PC + 1);
            return 21;
        }
        WZ = (ushort)(WZ + step);
        return 16;
    }

    private int BlockIn(int step, bool repeat)
    {
        byte val = _memory.In(C);
        WZ = (ushort)(BC + step);
        WriteByte(HL, val);
        B--;
        HL = (ushort)(HL + step);
        int k = val + ((C + step) & 0xFF);
        byte p = SzxyParityTable[(k & 7) ^ B];
        F = (byte)(SzxyTable[B]
            | ((val & 0x80) != 0 ? FlagN : 0)
            | (k > 0xFF ? (FlagH | FlagC) : 0)
            | (p & FlagPV));
        if (repeat && B != 0)
        {
            PC -= 2;
            return 21;
        }
        return 16;
    }

    private int BlockOut(int step, bool repeat)
    {
        byte val = ReadByte(HL);
        B--;
        _memory.Out(C, val);
        HL = (ushort)(HL + step);
        WZ = (ushort)(BC + step);
        int k = val + L;
        byte p = SzxyParityTable[(k & 7) ^ B];
        F = (byte)(SzxyTable[B]
            | ((val & 0x80) != 0 ? FlagN : 0)
            | (k > 0xFF ? (FlagH | FlagC) : 0)
            | (p & FlagPV));
        if (repeat && B != 0)
        {
            PC -= 2;
            return 21;
        }
        return 16;
    }
}
