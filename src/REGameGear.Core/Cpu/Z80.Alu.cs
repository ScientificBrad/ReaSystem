namespace REGameGear.Core.Cpu;

public sealed partial class Z80
{
    private void ExecuteAlu(int op, byte value)
    {
        switch (op)
        {
            case 0: AddA(value, 0); break;
            case 1: AddA(value, F & FlagC); break;
            case 2: SubA(value, 0); break;
            case 3: SubA(value, F & FlagC); break;
            case 4: AndA(value); break;
            case 5: XorA(value); break;
            case 6: OrA(value); break;
            case 7: CpA(value); break;
        }
    }

    private void AddA(byte value, int carry)
    {
        int a = A;
        int sum = a + value + carry;
        byte result = (byte)sum;
        int half = (a & 0x0F) + (value & 0x0F) + carry;
        bool overflow = ((~(a ^ value) & (a ^ result)) & 0x80) != 0;
        A = result;
        F = (byte)(SzxyTable[result]
            | (half > 0x0F ? FlagH : 0)
            | (overflow ? FlagPV : 0)
            | (sum > 0xFF ? FlagC : 0));
    }

    private void SubA(byte value, int carry)
    {
        int a = A;
        int diff = a - value - carry;
        byte result = (byte)diff;
        int half = (a & 0x0F) - (value & 0x0F) - carry;
        bool overflow = (((a ^ value) & (a ^ result)) & 0x80) != 0;
        A = result;
        F = (byte)(SzxyTable[result]
            | FlagN
            | (half < 0 ? FlagH : 0)
            | (overflow ? FlagPV : 0)
            | (diff < 0 ? FlagC : 0));
    }

    private void AndA(byte value)
    {
        A &= value;
        F = (byte)(SzxyParityTable[A] | FlagH);
    }

    private void XorA(byte value)
    {
        A ^= value;
        F = SzxyParityTable[A];
    }

    private void OrA(byte value)
    {
        A |= value;
        F = SzxyParityTable[A];
    }

    private void CpA(byte value)
    {
        int a = A;
        int diff = a - value;
        byte result = (byte)diff;
        int half = (a & 0x0F) - (value & 0x0F);
        bool overflow = (((a ^ value) & (a ^ result)) & 0x80) != 0;
        F = (byte)((result & FlagS)
            | (result == 0 ? FlagZ : 0)
            | (value & (FlagY | FlagX))
            | FlagN
            | (half < 0 ? FlagH : 0)
            | (overflow ? FlagPV : 0)
            | (diff < 0 ? FlagC : 0));
    }

    private byte Inc8(byte value)
    {
        byte result = (byte)(value + 1);
        F = (byte)((F & FlagC)
            | SzxyTable[result]
            | ((value & 0x0F) == 0x0F ? FlagH : 0)
            | (value == 0x7F ? FlagPV : 0));
        return result;
    }

    private byte Dec8(byte value)
    {
        byte result = (byte)(value - 1);
        F = (byte)((F & FlagC)
            | SzxyTable[result]
            | FlagN
            | ((value & 0x0F) == 0x00 ? FlagH : 0)
            | (value == 0x80 ? FlagPV : 0));
        return result;
    }

    private void Daa()
    {
        byte a = A;
        bool n = (F & FlagN) != 0;
        bool c = (F & FlagC) != 0;
        bool h = (F & FlagH) != 0;
        byte diff = 0;

        if (h || (a & 0x0F) > 9)
        {
            diff |= 0x06;
        }

        bool newC = c;
        if (c || a > 0x99)
        {
            diff |= 0x60;
            newC = true;
        }

        byte result = n ? (byte)(a - diff) : (byte)(a + diff);
        bool newH = n ? (h && (a & 0x0F) < 6) : ((a & 0x0F) > 9);

        A = result;
        F = (byte)(SzxyParityTable[result]
            | (n ? FlagN : 0)
            | (newH ? FlagH : 0)
            | (newC ? FlagC : 0));
    }

    private ushort Add16(ushort left, ushort right)
    {
        WZ = (ushort)(left + 1);
        int sum = left + right;
        ushort result = (ushort)sum;
        int half = (left & 0x0FFF) + (right & 0x0FFF);
        F = (byte)((F & (FlagS | FlagZ | FlagPV))
            | ((result >> 8) & (FlagY | FlagX))
            | (half > 0x0FFF ? FlagH : 0)
            | (sum > 0xFFFF ? FlagC : 0));
        return result;
    }

    private void AdcHl(ushort value)
    {
        WZ = (ushort)(HL + 1);
        int carry = F & FlagC;
        int left = HL;
        int sum = left + value + carry;
        ushort result = (ushort)sum;
        int half = (left & 0x0FFF) + (value & 0x0FFF) + carry;
        bool overflow = ((~(left ^ value) & (left ^ result)) & 0x8000) != 0;
        HL = result;
        F = (byte)(((result >> 8) & (FlagS | FlagY | FlagX))
            | (result == 0 ? FlagZ : 0)
            | (half > 0x0FFF ? FlagH : 0)
            | (overflow ? FlagPV : 0)
            | (sum > 0xFFFF ? FlagC : 0));
    }

    private void SbcHl(ushort value)
    {
        WZ = (ushort)(HL + 1);
        int carry = F & FlagC;
        int left = HL;
        int diff = left - value - carry;
        ushort result = (ushort)diff;
        int half = (left & 0x0FFF) - (value & 0x0FFF) - carry;
        bool overflow = (((left ^ value) & (left ^ result)) & 0x8000) != 0;
        HL = result;
        F = (byte)(((result >> 8) & (FlagS | FlagY | FlagX))
            | (result == 0 ? FlagZ : 0)
            | FlagN
            | (half < 0 ? FlagH : 0)
            | (overflow ? FlagPV : 0)
            | (diff < 0 ? FlagC : 0));
    }
}
