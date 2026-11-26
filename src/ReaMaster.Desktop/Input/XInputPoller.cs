using System;
using System.Runtime.InteropServices;

namespace ReaMaster.Desktop.Input;

/// <summary>
/// Polls up to two XInput USB/wireless controllers for Master System Ports 1 and 2.
/// </summary>
public sealed class XInputPoller
{
    private const ushort DpadUp = 0x0001;
    private const ushort DpadDown = 0x0002;
    private const ushort DpadLeft = 0x0004;
    private const ushort DpadRight = 0x0008;
    private const ushort StartBtn = 0x0010;
    private const ushort ButtonA = 0x1000;
    private const ushort ButtonB = 0x2000;
    private const ushort ButtonX = 0x4000;
    private const short ThumbDeadzone = 8000;

    private bool _prevStart;

    public bool TryPoll(int userIndex, out bool up, out bool down, out bool left, out bool right, out bool button1, out bool button2, out bool pauseEdge)
    {
        up = down = left = right = button1 = button2 = pauseEdge = false;
        try
        {
            if (XInputGetState(userIndex, out XInputState state) != 0)
            {
                return false;
            }

            ushort b = state.Gamepad.wButtons;
            up = (b & DpadUp) != 0 || state.Gamepad.sThumbLY > ThumbDeadzone;
            down = (b & DpadDown) != 0 || state.Gamepad.sThumbLY < -ThumbDeadzone;
            left = (b & DpadLeft) != 0 || state.Gamepad.sThumbLX < -ThumbDeadzone;
            right = (b & DpadRight) != 0 || state.Gamepad.sThumbLX > ThumbDeadzone;
            button1 = (b & (ButtonA | ButtonX)) != 0;
            button2 = (b & ButtonB) != 0;

            bool startNow = (b & StartBtn) != 0;
            if (userIndex == 0)
            {
                pauseEdge = startNow && !_prevStart;
                _prevStart = startNow;
            }

            return true;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputGamepad
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint dwPacketNumber;
        public XInputGamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern int XInputGetState(int dwUserIndex, out XInputState pState);
}
