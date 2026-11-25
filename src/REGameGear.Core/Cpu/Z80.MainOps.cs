namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private int ExecuteMain(byte op)
    {
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;

        if (x == 1)
        {
            if (op == 0x76)
            {
                Halted = true;
                return 4;
            }
            SetReg8(y, GetReg8(z));
            return (y == 6 || z == 6) ? 7 : 4;
        }

        if (x == 2)
        {
            ExecuteAlu(y, GetReg8(z));
            return z == 6 ? 7 : 4;
        }

        return x == 0 ? ExecuteMainX0(y, z) : ExecuteMainX3(y, z);
    }

    private int ExecuteMainX0(int y, int z)
    {
        int p = y >> 1;
        int q = y & 1;

        switch (z)
        {
            case 0:
                if (y == 0)
                {
                    return 4;
                }
                if (y == 1)
                {
                    (AF, AFShadow) = (AFShadow, AF);
                    return 4;
                }
                if (y == 2)
                {
                    sbyte d = (sbyte)FetchByte();
                    B--;
                    if (B != 0)
                    {
                        PC = (ushort)(PC + d);
                        WZ = PC;
                        return 13;
                    }
                    return 8;
                }
                if (y == 3)
                {
                    sbyte d = (sbyte)FetchByte();
                    PC = (ushort)(PC + d);
                    WZ = PC;
                    return 12;
                }
                {
                    sbyte d = (sbyte)FetchByte();
                    if (CheckCondition(y - 4))
                    {
                        PC = (ushort)(PC + d);
                        WZ = PC;
                        return 12;
                    }
                    return 7;
                }
            case 1:
                if (q == 0)
                {
                    SetRegPair(p, FetchWord());
                    return 10;
                }
                HL = Add16(HL, GetRegPair(p));
                return 11;
            case 2:
                return ExecuteMainX0Z2(y);
            case 3:
                SetRegPair(p, (ushort)(GetRegPair(p) + (q == 0 ? 1 : -1)));
                return 6;
            case 4:
                SetReg8(y, Inc8(GetReg8(y)));
                return y == 6 ? 11 : 4;
            case 5:
                SetReg8(y, Dec8(GetReg8(y)));
                return y == 6 ? 11 : 4;
            case 6:
                SetReg8(y, FetchByte());
                return y == 6 ? 10 : 7;
            default:
                ExecuteMainX0Z7(y);
                return 4;
        }
    }

    private int ExecuteMainX0Z2(int y)
    {
        switch (y)
        {
            case 0:
                WriteByte(BC, A);
                WZ = (ushort)((A << 8) | ((BC + 1) & 0xFF));
                return 7;
            case 1:
                A = ReadByte(BC);
                WZ = (ushort)(BC + 1);
                return 7;
            case 2:
                WriteByte(DE, A);
                WZ = (ushort)((A << 8) | ((DE + 1) & 0xFF));
                return 7;
            case 3:
                A = ReadByte(DE);
                WZ = (ushort)(DE + 1);
                return 7;
            case 4:
            {
                ushort addr = FetchWord();
                WriteWord(addr, HL);
                WZ = (ushort)(addr + 1);
                return 16;
            }
            case 5:
            {
                ushort addr = FetchWord();
                HL = ReadWord(addr);
                WZ = (ushort)(addr + 1);
                return 16;
            }
            case 6:
            {
                ushort addr = FetchWord();
                WriteByte(addr, A);
                WZ = (ushort)((A << 8) | ((addr + 1) & 0xFF));
                return 13;
            }
            default:
            {
                ushort addr = FetchWord();
                A = ReadByte(addr);
                WZ = (ushort)(addr + 1);
                return 13;
            }
        }
    }

    private void ExecuteMainX0Z7(int y)
    {
        switch (y)
        {
            case 0:
            {
                byte c = (byte)(A >> 7);
                A = (byte)((A << 1) | c);
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | c);
                break;
            }
            case 1:
            {
                byte c = (byte)(A & 1);
                A = (byte)((A >> 1) | (c << 7));
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | c);
                break;
            }
            case 2:
            {
                byte c = (byte)(A >> 7);
                A = (byte)((A << 1) | (F & FlagC));
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | c);
                break;
            }
            case 3:
            {
                byte c = (byte)(A & 1);
                A = (byte)((A >> 1) | ((F & FlagC) << 7));
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | c);
                break;
            }
            case 4:
                Daa();
                break;
            case 5:
                A = (byte)~A;
                F = (byte)((F & (FlagS | FlagZ | FlagPV | FlagC)) | (A & (FlagY | FlagX)) | FlagH | FlagN);
                break;
            case 6:
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | FlagC);
                break;
            default:
            {
                byte oldC = (byte)(F & FlagC);
                F = (byte)((F & (FlagS | FlagZ | FlagPV)) | (A & (FlagY | FlagX)) | (oldC != 0 ? FlagH : FlagC));
                break;
            }
        }
    }

    private int ExecuteMainX3(int y, int z)
    {
        int p = y >> 1;
        int q = y & 1;

        switch (z)
        {
            case 0:
                if (CheckCondition(y))
                {
                    PC = Pop();
                    WZ = PC;
                    return 11;
                }
                return 5;
            case 1:
                if (q == 0)
                {
                    SetRegPairAf(p, Pop());
                    return 10;
                }
                switch (p)
                {
                    case 0:
                        PC = Pop();
                        WZ = PC;
                        return 10;
                    case 1:
                        (BC, BCShadow) = (BCShadow, BC);
                        (DE, DEShadow) = (DEShadow, DE);
                        (HL, HLShadow) = (HLShadow, HL);
                        return 4;
                    case 2:
                        PC = HL;
                        return 4;
                    default:
                        SP = HL;
                        return 6;
                }
            case 2:
            {
                ushort addr = FetchWord();
                WZ = addr;
                if (CheckCondition(y))
                {
                    PC = addr;
                }
                return 10;
            }
            case 3:
                return ExecuteMainX3Z3(y);
            case 4:
            {
                ushort addr = FetchWord();
                WZ = addr;
                if (CheckCondition(y))
                {
                    Push(PC);
                    PC = addr;
                    return 17;
                }
                return 10;
            }
            case 5:
                if (q == 0)
                {
                    Push(GetRegPairAf(p));
                    return 11;
                }
                switch (p)
                {
                    case 0:
                    {
                        ushort addr = FetchWord();
                        Push(PC);
                        PC = addr;
                        WZ = addr;
                        return 17;
                    }
                    case 1:
                        return ExecuteIndexPrefix(false);
                    case 2:
                        return ExecuteEd();
                    default:
                        return ExecuteIndexPrefix(true);
                }
            case 6:
                ExecuteAlu(y, FetchByte());
                return 7;
            default:
                Push(PC);
                PC = (ushort)(y * 8);
                WZ = PC;
                return 11;
        }
    }

    private int ExecuteMainX3Z3(int y)
    {
        switch (y)
        {
            case 0:
                PC = FetchWord();
                WZ = PC;
                return 10;
            case 1:
                return ExecuteCb();
            case 2:
            {
                byte port = FetchByte();
                WZ = (ushort)((A << 8) | ((port + 1) & 0xFF));
                _memory.Out(port, A);
                return 11;
            }
            case 3:
            {
                byte port = FetchByte();
                WZ = (ushort)((A << 8) | port);
                WZ++;
                A = _memory.In(port);
                return 11;
            }
            case 4:
            {
                ushort top = ReadWord(SP);
                WriteWord(SP, HL);
                HL = top;
                WZ = top;
                return 19;
            }
            case 5:
                (DE, HL) = (HL, DE);
                return 4;
            case 6:
                Iff1 = false;
                Iff2 = false;
                return 4;
            default:
                Iff1 = true;
                Iff2 = true;
                _eiDelay = true;
                return 4;
        }
    }
}
