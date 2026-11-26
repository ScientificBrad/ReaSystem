using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace ReaMaster.Core.Cartridge;

public enum DetectedPlatform
{
    MasterSystem = 0,
    GameGear = 1,
    MegaDrive = 2,
    GameBoy = 3,
    Nes = 4,
    Unknown = 5
}

public enum PlatformConfidence
{
    ConfirmedSms = 0,
    Ambiguous = 1,
    Rejected = 2
}

public sealed class UnsupportedRomException : InvalidOperationException
{
    public UnsupportedRomException(string message, DetectedPlatform detectedPlatform)
        : base(message)
    {
        DetectedPlatform = detectedPlatform;
    }

    public DetectedPlatform DetectedPlatform { get; }
}

public sealed record RomInspectionResult(
    byte[] RomData,
    string Sha256,
    DetectedPlatform Platform,
    PlatformConfidence Confidence,
    MapperType Mapper,
    string RegionLabel,
    bool HasSegaHeader,
    int HeaderOffset,
    bool IsBiosImage,
    string Notes);

/// <summary>
/// Identifies and validates Sega Master System ROM images.
/// Rejects Game Gear (even if renamed to .sms), Mega Drive, Game Boy, NES, empty, and corrupted ROMs.
/// </summary>
public static class RomIdentifier
{
    private static readonly byte[] SegaMagic = "TMR SEGA"u8.ToArray();
    private static readonly byte[] NesMagic = { 0x4E, 0x45, 0x53, 0x1A }; // "NES\x1A"
    private static readonly byte[] MegaDriveMagic1 = "SEGA MEGA DRIVE"u8.ToArray();
    private static readonly byte[] MegaDriveMagic2 = "SEGA GENESIS"u8.ToArray();
    private static readonly byte[] GameBoyLogo =
    {
        0xCE, 0xED, 0x66, 0x66, 0xCC, 0x0D, 0x00, 0x0B,
        0x03, 0x73, 0x00, 0x83, 0x00, 0x0C, 0x00, 0x0D
    };

    // Known Korean-mapper SMS ROM SHA-256 hashes can be added here as verified.
    private static readonly HashSet<string> KnownKoreanMapperHashes = new(StringComparer.OrdinalIgnoreCase);

    public static RomInspectionResult LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("ROM path is empty.", nameof(path));
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("ROM file not found.", path);
        }

        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".zip")
        {
            return LoadFromZip(path);
        }

        byte[] data = File.ReadAllBytes(path);
        return Inspect(data, Path.GetFileName(path));
    }

    private static RomInspectionResult LoadFromZip(string zipPath)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        ZipArchiveEntry? smsEntry = archive.Entries.FirstOrDefault(e =>
            !string.IsNullOrEmpty(e.Name) &&
            e.Name.EndsWith(".sms", StringComparison.OrdinalIgnoreCase));

        if (smsEntry is null)
        {
            ZipArchiveEntry? ggEntry = archive.Entries.FirstOrDefault(e =>
                !string.IsNullOrEmpty(e.Name) &&
                e.Name.EndsWith(".gg", StringComparison.OrdinalIgnoreCase));

            if (ggEntry is not null)
            {
                throw new UnsupportedRomException(
                    $"Archive contains Game Gear ROM '{ggEntry.Name}'. ReaMaster only supports Sega Master System cartridges.",
                    DetectedPlatform.GameGear);
            }

            throw new UnsupportedRomException(
                "ZIP archive does not contain a Sega Master System (.sms) ROM image.",
                DetectedPlatform.Unknown);
        }

        using var ms = new MemoryStream();
        using (var stream = smsEntry.Open())
        {
            stream.CopyTo(ms);
        }

        return Inspect(ms.ToArray(), smsEntry.Name);
    }

    public static RomInspectionResult Inspect(byte[] rawRom, string? fileName = null)
    {
        if (rawRom is null)
        {
            throw new ArgumentNullException(nameof(rawRom));
        }

        if (rawRom.Length == 0)
        {
            throw new UnsupportedRomException("ROM image is empty.", DetectedPlatform.Unknown);
        }

        string ext = string.IsNullOrWhiteSpace(fileName) ? string.Empty : Path.GetExtension(fileName).ToLowerInvariant();
        switch (ext)
        {
            case ".gg":
                throw new UnsupportedRomException(
                    "Game Gear (.gg) cartridges are not supported. ReaMaster is a dedicated Sega Master System emulator.",
                    DetectedPlatform.GameGear);
            case ".md" or ".gen" or ".smd":
                throw new UnsupportedRomException(
                    "Mega Drive / Genesis cartridges are not supported by ReaMaster.",
                    DetectedPlatform.MegaDrive);
            case ".gb" or ".gbc":
                throw new UnsupportedRomException(
                    "Game Boy cartridges are not supported by ReaMaster.",
                    DetectedPlatform.GameBoy);
            case ".nes":
                throw new UnsupportedRomException(
                    "NES cartridges are not supported by ReaMaster.",
                    DetectedPlatform.Nes);
        }

        // Strip 512-byte copier header if present (size is multiple of 1024 + 512 and > 512)
        byte[] rom = rawRom;
        if (rom.Length > 512 && (rom.Length % 1024) == 512)
        {
            rom = rawRom[512..];
        }

        // Reject other console binary signatures regardless of file extension
        if (MatchesAt(rom, 0x000, NesMagic))
        {
            throw new UnsupportedRomException(
                "Detected NES (iNES) ROM header. ReaMaster only supports Sega Master System cartridges.",
                DetectedPlatform.Nes);
        }

        if (MatchesAt(rom, 0x100, MegaDriveMagic1) || MatchesAt(rom, 0x100, MegaDriveMagic2))
        {
            throw new UnsupportedRomException(
                "Detected Sega Mega Drive / Genesis ROM header. ReaMaster only supports Sega Master System cartridges.",
                DetectedPlatform.MegaDrive);
        }

        if (MatchesAt(rom, 0x104, GameBoyLogo))
        {
            throw new UnsupportedRomException(
                "Detected Game Boy Nintendo logo header. ReaMaster only supports Sega Master System cartridges.",
                DetectedPlatform.GameBoy);
        }

        if (rom.Length < 1024)
        {
            throw new UnsupportedRomException(
                $"ROM image is too small ({rom.Length} bytes) to be a valid Sega Master System cartridge.",
                DetectedPlatform.Unknown);
        }

        string sha256 = Convert.ToHexString(SHA256.HashData(rom));
        bool isBios = !string.IsNullOrWhiteSpace(fileName) &&
                      fileName.Contains("[BIOS]", StringComparison.OrdinalIgnoreCase);

        // Check standard Sega "TMR SEGA" header locations: 0x7FF0, 0x3FF0, 0x1FF0
        int headerOffset = FindSegaHeader(rom);
        if (headerOffset >= 0 && headerOffset + 16 <= rom.Length)
        {
            byte regionAndSize = rom[headerOffset + 0x0F];
            int regionCode = (regionAndSize >> 4) & 0x0F;

            // Region codes 5 (GG Japan), 6 (GG Export), 7 (GG International) are Game Gear cartridges
            if (regionCode is 5 or 6 or 7)
            {
                string ggRegion = regionCode switch
                {
                    5 => "Game Gear Japan",
                    6 => "Game Gear Export",
                    _ => "Game Gear International"
                };
                throw new UnsupportedRomException(
                    $"Detected {ggRegion} cartridge header (region code {regionCode}). Game Gear cartridges are rejected even when renamed to .sms.",
                    DetectedPlatform.GameGear);
            }

            string regionLabel = regionCode switch
            {
                3 => "SMS Japan",
                4 => "SMS Export",
                _ => $"SMS (Header Region 0x{regionCode:X})"
            };

            MapperType mapper = DetectMapper(rom, hasSegaHeader: true, sha256);
            return new RomInspectionResult(
                rom,
                sha256,
                DetectedPlatform.MasterSystem,
                PlatformConfidence.ConfirmedSms,
                mapper,
                regionLabel,
                HasSegaHeader: true,
                HeaderOffset: headerOffset,
                IsBiosImage: isBios,
                Notes: $"Verified TMR SEGA header at 0x{headerOffset:X4} ({regionLabel}).");
        }

        // Check for Codemasters header (checksum + inverse == 0 at 0x7FE6..0x7FE9)
        if (IsCodemastersRom(rom))
        {
            return new RomInspectionResult(
                rom,
                sha256,
                DetectedPlatform.MasterSystem,
                PlatformConfidence.Ambiguous,
                MapperType.Codemasters,
                "Export (Codemasters)",
                HasSegaHeader: false,
                HeaderOffset: -1,
                IsBiosImage: isBios,
                Notes: "Detected Codemasters checksum header (no TMR SEGA header; platform inferred as Master System).");
        }

        // Reject obviously corrupted non-multiple-of-1KB sizes when headerless
        if ((rom.Length % 1024) != 0)
        {
            throw new UnsupportedRomException(
                $"Headerless ROM has invalid size ({rom.Length} bytes; not a multiple of 1 KB).",
                DetectedPlatform.Unknown);
        }

        // Legitimate older / homebrew / Korean headerless SMS ROM
        MapperType fallbackMapper = DetectMapper(rom, hasSegaHeader: false, sha256);
        return new RomInspectionResult(
            rom,
            sha256,
            DetectedPlatform.MasterSystem,
            PlatformConfidence.Ambiguous,
            fallbackMapper,
            "Unknown (Headerless)",
            HasSegaHeader: false,
            HeaderOffset: -1,
            IsBiosImage: isBios,
            Notes: "No TMR SEGA header present; platform cannot be guaranteed from header alone (loaded as Master System).");
    }

    private static MapperType DetectMapper(byte[] rom, bool hasSegaHeader, string sha256)
    {
        if (KnownKoreanMapperHashes.Contains(sha256))
        {
            return MapperType.Korean;
        }

        if (rom.Length <= 0xC000 && !hasSegaHeader)
        {
            return MapperType.Unbanked;
        }

        if (rom.Length <= 0x8000)
        {
            return MapperType.Unbanked;
        }

        if (!hasSegaHeader && IsCodemastersRom(rom))
        {
            return MapperType.Codemasters;
        }

        return MapperType.Sega;
    }

    public static int FindSegaHeader(byte[] rom)
    {
        int[] offsets = { 0x7FF0, 0x3FF0, 0x1FF0 };
        foreach (int offset in offsets)
        {
            if (MatchesAt(rom, offset, SegaMagic))
            {
                return offset;
            }
        }
        return -1;
    }

    public static bool IsCodemastersRom(byte[] rom)
    {
        if (rom.Length < 0x8000)
        {
            return false;
        }

        if (FindSegaHeader(rom) >= 0)
        {
            return false;
        }

        ushort checksum = (ushort)(rom[0x7FE6] | (rom[0x7FE7] << 8));
        ushort inverse = (ushort)(rom[0x7FE8] | (rom[0x7FE9] << 8));
        return checksum != 0 && (ushort)(checksum + inverse) == 0;
    }

    private static bool MatchesAt(byte[] data, int offset, byte[] pattern)
    {
        if (offset < 0 || offset + pattern.Length > data.Length)
        {
            return false;
        }

        for (int i = 0; i < pattern.Length; i++)
        {
            if (data[offset + i] != pattern[i])
            {
                return false;
            }
        }

        return true;
    }
}
