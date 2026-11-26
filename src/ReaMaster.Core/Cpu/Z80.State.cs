using System.IO;

namespace ReaMaster.Core.Cpu;

public sealed partial class Z80
{
    public void SaveState(BinaryWriter writer)
    {
        writer.Write(AF);
        writer.Write(BC);
        writer.Write(DE);
        writer.Write(HL);
        writer.Write(AFShadow);
        writer.Write(BCShadow);
        writer.Write(DEShadow);
        writer.Write(HLShadow);
        writer.Write(IX);
        writer.Write(IY);
        writer.Write(SP);
        writer.Write(PC);
        writer.Write(WZ);
        writer.Write(I);
        writer.Write(R);
        writer.Write(Iff1);
        writer.Write(Iff2);
        writer.Write(InterruptMode);
        writer.Write(Halted);
        writer.Write(IntLine);
        writer.Write(IntVector);
        writer.Write(NmiPending);
        writer.Write(_eiDelay);
    }

    public void LoadState(BinaryReader reader)
    {
        AF = reader.ReadUInt16();
        BC = reader.ReadUInt16();
        DE = reader.ReadUInt16();
        HL = reader.ReadUInt16();
        AFShadow = reader.ReadUInt16();
        BCShadow = reader.ReadUInt16();
        DEShadow = reader.ReadUInt16();
        HLShadow = reader.ReadUInt16();
        IX = reader.ReadUInt16();
        IY = reader.ReadUInt16();
        SP = reader.ReadUInt16();
        PC = reader.ReadUInt16();
        WZ = reader.ReadUInt16();
        I = reader.ReadByte();
        R = reader.ReadByte();
        Iff1 = reader.ReadBoolean();
        Iff2 = reader.ReadBoolean();
        InterruptMode = reader.ReadByte();
        Halted = reader.ReadBoolean();
        IntLine = reader.ReadBoolean();
        IntVector = reader.ReadByte();
        NmiPending = reader.ReadBoolean();
        _eiDelay = reader.ReadBoolean();
    }
}
