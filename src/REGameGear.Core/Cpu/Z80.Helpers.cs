namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private static byte[] BuildSzxyTable()
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            byte flags = (byte)(i & (FlagS | FlagY | FlagX));
            if (i == 0)
            {
                flags |= FlagZ;
            }
            table[i] = flags;
        }
        return table;
    }

    private static byte[] BuildSzxyParityTable()
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            byte flags = (byte)(i & (FlagS | FlagY | FlagX));
            if (i == 0)
            {
                flags |= FlagZ;
            }
            int bits = 0;
            int v = i;
            while (v != 0)
            {
                bits += v & 1;
                v >>= 1;
            }
            if ((bits & 1) == 0)
            {
                flags |= FlagPV;
            }
            table[i] = flags;
        }
        return table;
    }

    private void IncrementR()
    {
        R = (byte)((R & 0x80) | ((R + 1) & 0x7F));
    }

    private byte FetchOpcode()
    {
        IncrementR();
        return _memory.Read(PC++);
    }

    private byte ReadByte(ushort address)
    {
        return _memory.Read(address);
    }

    private void WriteByte(ushort address, byte value)
    {
        _memory.Write(address, value);
    }

    private byte FetchByte()
    {
        return _memory.Read(PC++);
    }

    private ushort FetchWord()
    {
        byte lo = _memory.Read(PC++);
        byte hi = _memory.Read(PC++);
        return (ushort)(lo | (hi << 8));
    }

    private ushort ReadWord(ushort address)
    {
        byte lo = _memory.Read(address);
        byte hi = _memory.Read((ushort)(address + 1));
        return (ushort)(lo | (hi << 8));
    }

    private void WriteWord(ushort address, ushort value)
    {
        _memory.Write(address, (byte)value);
        _memory.Write((ushort)(address + 1), (byte)(value >> 8));
    }

    private void Push(ushort value)
    {
        SP--;
        _memory.Write(SP, (byte)(value >> 8));
        SP--;
        _memory.Write(SP, (byte)value);
    }

    private ushort Pop()
    {
        byte lo = _memory.Read(SP++);
        byte hi = _memory.Read(SP++);
        return (ushort)(lo | (hi << 8));
    }

    private bool CheckCondition(int cc)
    {
        return cc switch
        {
            0 => (F & FlagZ) == 0,
            1 => (F & FlagZ) != 0,
            2 => (F & FlagC) == 0,
            3 => (F & FlagC) != 0,
            4 => (F & FlagPV) == 0,
            5 => (F & FlagPV) != 0,
            6 => (F & FlagS) == 0,
            7 => (F & FlagS) != 0,
            _ => false
        };
    }

    private byte GetReg8(int index)
    {
        return index switch
        {
            0 => B,
            1 => C,
            2 => D,
            3 => E,
            4 => H,
            5 => L,
            6 => ReadByte(HL),
            7 => A,
            _ => 0
        };
    }

    private void SetReg8(int index, byte value)
    {
        switch (index)
        {
            case 0: B = value; break;
            case 1: C = value; break;
            case 2: D = value; break;
            case 3: E = value; break;
            case 4: H = value; break;
            case 5: L = value; break;
            case 6: WriteByte(HL, value); break;
            case 7: A = value; break;
        }
    }

    private ushort GetRegPair(int index)
    {
        return index switch
        {
            0 => BC,
            1 => DE,
            2 => HL,
            3 => SP,
            _ => 0
        };
    }

    private void SetRegPair(int index, ushort value)
    {
        switch (index)
        {
            case 0: BC = value; break;
            case 1: DE = value; break;
            case 2: HL = value; break;
            case 3: SP = value; break;
        }
    }

    private ushort GetRegPairAf(int index)
    {
        return index switch
        {
            0 => BC,
            1 => DE,
            2 => HL,
            3 => AF,
            _ => 0
        };
    }

    private void SetRegPairAf(int index, ushort value)
    {
        switch (index)
        {
            case 0: BC = value; break;
            case 1: DE = value; break;
            case 2: HL = value; break;
            case 3: AF = value; break;
        }
    }
}
