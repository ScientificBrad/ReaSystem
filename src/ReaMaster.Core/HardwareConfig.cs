namespace ReaMaster.Core;

public enum VideoStandard
{
    Ntsc = 0,
    Pal = 1
}

public enum SmsModel
{
    /// <summary>Original Sega Master System (1986) with Sega 315-5124 VDP.</summary>
    MasterSystem1 = 0,

    /// <summary>Sega Master System II (1990) with Sega 315-5246 VDP.</summary>
    MasterSystem2 = 1
}

public enum ConsoleRegion
{
    Export = 0,
    Japan = 1
}

public sealed record HardwareConfig(
    VideoStandard VideoStandard = VideoStandard.Ntsc,
    SmsModel Model = SmsModel.MasterSystem2,
    ConsoleRegion Region = ConsoleRegion.Export,
    bool FmSoundEnabled = false)
{
    public const double NtscCpuClockHz = 3_579_545.0;
    public const double PalCpuClockHz = 3_546_893.0;
    public const int CyclesPerScanline = 228;
    public const int NtscScanlines = 262;
    public const int PalScanlines = 313;

    public double CpuClockHz => VideoStandard == VideoStandard.Pal ? PalCpuClockHz : NtscCpuClockHz;
    public int ScanlinesPerFrame => VideoStandard == VideoStandard.Pal ? PalScanlines : NtscScanlines;
    public int CyclesPerFrame => ScanlinesPerFrame * CyclesPerScanline;
    public double FrameRateHz => CpuClockHz / CyclesPerFrame;

    public static HardwareConfig DefaultNtsc => new(VideoStandard.Ntsc, SmsModel.MasterSystem2, ConsoleRegion.Export, false);
    public static HardwareConfig DefaultPal => new(VideoStandard.Pal, SmsModel.MasterSystem2, ConsoleRegion.Export, false);
}
