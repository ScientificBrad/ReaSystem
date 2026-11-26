using System;
using System.Runtime.InteropServices;

namespace ReaMaster.Desktop.Audio;

/// <summary>
/// Low-latency Win32 waveOut mono 16-bit PCM audio driver for Master System PSG (+ optional FM).
/// </summary>
public sealed class WaveOutAudio : IDisposable
{
    private const int BufferCount = 6;
    private const int SamplesPerBuffer = 1024;

    private readonly IntPtr _handle;
    private readonly short[][] _buffers = new short[BufferCount][];
    private readonly GCHandle[] _bufferHandles = new GCHandle[BufferCount];
    private readonly GCHandle[] _headerHandles = new GCHandle[BufferCount];
    private readonly WaveHdr[] _headers = new WaveHdr[BufferCount];
    private int _nextBuffer;
    private bool _disposed;

    public WaveOutAudio(int sampleRate)
    {
        var format = new WaveFormatEx
        {
            wFormatTag = 1,
            nChannels = 1, // Master System native mono output
            nSamplesPerSec = (uint)sampleRate,
            wBitsPerSample = 16,
            nBlockAlign = 2,
            nAvgBytesPerSec = (uint)(sampleRate * 2),
            cbSize = 0
        };

        int result = waveOutOpen(out _handle, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0)
        {
            _handle = IntPtr.Zero;
            return;
        }

        int hdrSize = Marshal.SizeOf<WaveHdr>();
        for (int i = 0; i < BufferCount; i++)
        {
            _buffers[i] = new short[SamplesPerBuffer];
            _bufferHandles[i] = GCHandle.Alloc(_buffers[i], GCHandleType.Pinned);
            _headers[i] = new WaveHdr
            {
                lpData = _bufferHandles[i].AddrOfPinnedObject(),
                dwBufferLength = (uint)(SamplesPerBuffer * sizeof(short))
            };
            _headerHandles[i] = GCHandle.Alloc(_headers[i], GCHandleType.Pinned);
            waveOutPrepareHeader(_handle, _headerHandles[i].AddrOfPinnedObject(), hdrSize);
        }
    }

    public float Volume { get; set; } = 0.85f;

    public void Submit(ReadOnlySpan<short> samples)
    {
        if (_handle == IntPtr.Zero || _disposed || samples.Length == 0)
        {
            return;
        }

        float gain = Math.Clamp(Volume, 0f, 1f);
        int offset = 0;
        int hdrSize = Marshal.SizeOf<WaveHdr>();
        while (offset < samples.Length)
        {
            int idx = _nextBuffer;
            WaveHdr hdr = Marshal.PtrToStructure<WaveHdr>(_headerHandles[idx].AddrOfPinnedObject());
            if ((hdr.dwFlags & 0x00000010) != 0) // WHDR_INQUEUE
            {
                break;
            }

            int copyLen = Math.Min(SamplesPerBuffer, samples.Length - offset);
            short[] dst = _buffers[idx];
            for (int i = 0; i < copyLen; i++)
            {
                dst[i] = (short)Math.Clamp((int)(samples[offset + i] * gain), short.MinValue, short.MaxValue);
            }

            hdr.dwBufferLength = (uint)(copyLen * sizeof(short));
            Marshal.StructureToPtr(hdr, _headerHandles[idx].AddrOfPinnedObject(), false);
            waveOutWrite(_handle, _headerHandles[idx].AddrOfPinnedObject(), hdrSize);

            _nextBuffer = (idx + 1) % BufferCount;
            offset += copyLen;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        if (_handle != IntPtr.Zero)
        {
            waveOutReset(_handle);
            int hdrSize = Marshal.SizeOf<WaveHdr>();
            for (int i = 0; i < BufferCount; i++)
            {
                if (_headerHandles[i].IsAllocated)
                {
                    waveOutUnprepareHeader(_handle, _headerHandles[i].AddrOfPinnedObject(), hdrSize);
                    _headerHandles[i].Free();
                }
                if (_bufferHandles[i].IsAllocated)
                {
                    _bufferHandles[i].Free();
                }
            }
            waveOutClose(_handle);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WaveFormatEx lpFormat, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

    [DllImport("winmm.dll")]
    private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

    [DllImport("winmm.dll")]
    private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

    [DllImport("winmm.dll")]
    private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

    [DllImport("winmm.dll")]
    private static extern int waveOutReset(IntPtr hWaveOut);

    [DllImport("winmm.dll")]
    private static extern int waveOutClose(IntPtr hWaveOut);
}
