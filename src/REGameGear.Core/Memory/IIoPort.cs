namespace REGameGear.Core.Memory;

public interface IIoPort
{
    byte Read(byte port);
    void Write(byte port, byte value);
}
