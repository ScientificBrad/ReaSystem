namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private ushort GetIndexReg(bool isIy) => isIy ? IY : IX;

    private void SetIndexReg(bool isIy, ushort value)
    {
        if (isIy)
        {
            IY = value;
        }
        else
        {
            IX = value;
        }
    }

    private byte GetIndexHigh(bool isIy) => (byte)(GetIndexReg(isIy) >> 8);
    private byte GetIndexLow(bool isIy) => (byte)GetIndexReg(isIy);

    private void SetIndexHigh(bool isIy, byte value)
    {
        ushort reg = GetIndexReg(isIy);
        SetIndexReg(isIy, (ushort)((value << 8) | (reg & 0x00FF)));
    }

    private void SetIndexLow(bool isIy, byte value)
    {
        ushort reg = GetIndexReg(isIy);
        SetIndexReg(isIy, (ushort)((reg & 0xFF00) | value));
    }

    private byte GetIndexReg8(int index, bool isIy)
    {
        return index switch
        {
            4 => GetIndexHigh(isIy),
            5 => GetIndexLow(isIy),
            _ => GetReg8(index)
        };
    }

    private void SetIndexReg8(int index, bool isIy, byte value)
    {
        if (index == 4)
        {
            SetIndexHigh(isIy, value);
        }
        else if (index == 5)
        {
            SetIndexLow(isIy, value);
        }
        else
        {
            SetReg8(index, value);
        }
    }

    private int ExecuteIndexPrefix(bool isIy)
    {
        int prefixCycles = 4;

        while (true)
        {
            byte op = FetchOpcode();

            if (op == 0xDD)
            {
                isIy = false;
                prefixCycles += 4;
                continue;
            }

            if (op == 0xFD)
            {
                isIy = true;
                prefixCycles += 4;
                continue;
            }

            if (op == 0xCB)
            {
                return prefixCycles + ExecuteIndexCb(GetIndexReg(isIy));
            }

            if (op == 0xED)
            {
                return prefixCycles + ExecuteEd();
            }

            return prefixCycles + ExecuteIndexedOp(op, isIy);
        }
    }

    private int ExecuteIndexedOp(byte op, bool isIy)
    {
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;

        if (x == 1 && op != 0x76)
        {
            if (y == 6)
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                WriteByte(addr, GetReg8(z));
                return 15;
            }
            if (z == 6)
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                SetReg8(y, ReadByte(addr));
                return 15;
            }
            if (y == 4 || y == 5 || z == 4 || z == 5)
            {
                SetIndexReg8(y, isIy, GetIndexReg8(z, isIy));
                return 4;
            }
            return ExecuteMain(op);
        }

        if (x == 2)
        {
            if (z == 6)
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                ExecuteAlu(y, ReadByte(addr));
                return 15;
            }
            if (z == 4 || z == 5)
            {
                ExecuteAlu(y, GetIndexReg8(z, isIy));
                return 4;
            }
            return ExecuteMain(op);
        }

        switch (op)
        {
            case 0x09:
                SetIndexReg(isIy, Add16(GetIndexReg(isIy), BC));
                return 11;
            case 0x19:
                SetIndexReg(isIy, Add16(GetIndexReg(isIy), DE));
                return 11;
            case 0x29:
            {
                ushort reg = GetIndexReg(isIy);
                SetIndexReg(isIy, Add16(reg, reg));
                return 11;
            }
            case 0x39:
                SetIndexReg(isIy, Add16(GetIndexReg(isIy), SP));
                return 11;
            case 0x21:
                SetIndexReg(isIy, FetchWord());
                return 10;
            case 0x22:
            {
                ushort addr = FetchWord();
                WriteWord(addr, GetIndexReg(isIy));
                WZ = (ushort)(addr + 1);
                return 16;
            }
            case 0x23:
                SetIndexReg(isIy, (ushort)(GetIndexReg(isIy) + 1));
                return 6;
            case 0x24:
                SetIndexHigh(isIy, Inc8(GetIndexHigh(isIy)));
                return 4;
            case 0x25:
                SetIndexHigh(isIy, Dec8(GetIndexHigh(isIy)));
                return 4;
            case 0x26:
                SetIndexHigh(isIy, FetchByte());
                return 7;
            case 0x2A:
            {
                ushort addr = FetchWord();
                SetIndexReg(isIy, ReadWord(addr));
                WZ = (ushort)(addr + 1);
                return 16;
            }
            case 0x2B:
                SetIndexReg(isIy, (ushort)(GetIndexReg(isIy) - 1));
                return 6;
            case 0x2C:
                SetIndexLow(isIy, Inc8(GetIndexLow(isIy)));
                return 4;
            case 0x2D:
                SetIndexLow(isIy, Dec8(GetIndexLow(isIy)));
                return 4;
            case 0x2E:
                SetIndexLow(isIy, FetchByte());
                return 7;
            case 0x34:
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                WriteByte(addr, Inc8(ReadByte(addr)));
                return 19;
            }
            case 0x35:
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                WriteByte(addr, Dec8(ReadByte(addr)));
                return 19;
            }
            case 0x36:
            {
                ushort addr = (ushort)(GetIndexReg(isIy) + (sbyte)FetchByte());
                WZ = addr;
                WriteByte(addr, FetchByte());
                return 15;
            }
            case 0xE1:
                SetIndexReg(isIy, Pop());
                return 10;
            case 0xE3:
            {
                ushort top = ReadWord(SP);
                WriteWord(SP, GetIndexReg(isIy));
                SetIndexReg(isIy, top);
                WZ = top;
                return 19;
            }
            case 0xE5:
                Push(GetIndexReg(isIy));
                return 11;
            case 0xE9:
                PC = GetIndexReg(isIy);
                return 4;
            case 0xF9:
                SP = GetIndexReg(isIy);
                return 6;
            default:
                return ExecuteMain(op);
        }
    }
}
