using System;
using System.IO;
using System.IO.Compression;
using ReaMaster.Core.Cartridge;
using Xunit;

namespace ReaMaster.Tests;

public sealed class RomValidationTests
{
    private static byte[] MakeSegaHeaderRom(byte regionCode, int size = 0x8000)
    {
        byte[] rom = new byte[size];
        "TMR SEGA"u8.ToArray().CopyTo(rom, 0x7FF0);
        rom[0x7FFF] = (byte)((regionCode << 4) | 0x0C);
        return rom;
    }

    [Fact]
    public void RomIdentifier_AcceptsValidSmsExportAndJapanHeaders()
    {
        var exportInfo = RomIdentifier.Inspect(MakeSegaHeaderRom(4), "sonic.sms");
        Assert.Equal(DetectedPlatform.MasterSystem, exportInfo.Platform);
        Assert.Equal(PlatformConfidence.ConfirmedSms, exportInfo.Confidence);
        Assert.Equal("SMS Export", exportInfo.RegionLabel);

        var japanInfo = RomIdentifier.Inspect(MakeSegaHeaderRom(3), "alexkidd.sms");
        Assert.Equal(DetectedPlatform.MasterSystem, japanInfo.Platform);
        Assert.Equal(PlatformConfidence.ConfirmedSms, japanInfo.Confidence);
        Assert.Equal("SMS Japan", japanInfo.RegionLabel);
    }

    [Theory]
    [InlineData((byte)5)] // GG Japan
    [InlineData((byte)6)] // GG Export
    [InlineData((byte)7)] // GG International
    public void RomIdentifier_RejectsGameGearCartridges_EvenWhenRenamedToSms(byte ggRegionCode)
    {
        byte[] ggRom = MakeSegaHeaderRom(ggRegionCode);
        var ex = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(ggRom, "disguised_gg.sms"));
        Assert.Equal(DetectedPlatform.GameGear, ex.DetectedPlatform);
    }

    [Fact]
    public void RomIdentifier_RejectsGameGearExtension()
    {
        byte[] rom = MakeSegaHeaderRom(4);
        var ex = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(rom, "game.gg"));
        Assert.Equal(DetectedPlatform.GameGear, ex.DetectedPlatform);
    }

    [Fact]
    public void RomIdentifier_RejectsMegaDriveGameBoyAndNesRoms_EvenWhenRenamedToSms()
    {
        byte[] mdRom = new byte[0x8000];
        "SEGA MEGA DRIVE"u8.ToArray().CopyTo(mdRom, 0x100);
        var mdEx = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(mdRom, "fake.sms"));
        Assert.Equal(DetectedPlatform.MegaDrive, mdEx.DetectedPlatform);

        byte[] gbRom = new byte[0x8000];
        new byte[] { 0xCE, 0xED, 0x66, 0x66, 0xCC, 0x0D, 0x00, 0x0B, 0x03, 0x73, 0x00, 0x83, 0x00, 0x0C, 0x00, 0x0D }
            .CopyTo(gbRom, 0x104);
        var gbEx = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(gbRom, "fake.sms"));
        Assert.Equal(DetectedPlatform.GameBoy, gbEx.DetectedPlatform);

        byte[] nesRom = new byte[0x8000];
        new byte[] { 0x4E, 0x45, 0x53, 0x1A }.CopyTo(nesRom, 0x000);
        var nesEx = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(nesRom, "fake.sms"));
        Assert.Equal(DetectedPlatform.Nes, nesEx.DetectedPlatform);
    }

    [Fact]
    public void RomIdentifier_RejectsEmptyAndCorruptedRoms()
    {
        Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(Array.Empty<byte>(), "empty.sms"));
        Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(new byte[256], "tiny.sms"));
        Assert.Throws<UnsupportedRomException>(() => RomIdentifier.Inspect(new byte[3000], "corrupt.sms"));
    }

    [Fact]
    public void RomIdentifier_ReportsAmbiguityForHeaderlessSmsRom()
    {
        byte[] headerless = new byte[0x8000];
        var info = RomIdentifier.Inspect(headerless, "early_sms.sms");
        Assert.Equal(DetectedPlatform.MasterSystem, info.Platform);
        Assert.Equal(PlatformConfidence.Ambiguous, info.Confidence);
        Assert.False(info.HasSegaHeader);
    }

    [Fact]
    public void RomIdentifier_LoadsSmsFromZipAndRejectsGgZip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "ReaMasterZipTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string smsZip = Path.Combine(tempDir, "valid.zip");
            using (var archive = ZipFile.Open(smsZip, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("test.sms");
                using var s = entry.Open();
                s.Write(MakeSegaHeaderRom(4));
            }

            var smsInfo = RomIdentifier.LoadFromFile(smsZip);
            Assert.Equal(PlatformConfidence.ConfirmedSms, smsInfo.Confidence);

            string ggZip = Path.Combine(tempDir, "invalid_gg.zip");
            using (var archive = ZipFile.Open(ggZip, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("test.gg");
                using var s = entry.Open();
                s.Write(MakeSegaHeaderRom(6));
            }

            var ex = Assert.Throws<UnsupportedRomException>(() => RomIdentifier.LoadFromFile(ggZip));
            Assert.Equal(DetectedPlatform.GameGear, ex.DetectedPlatform);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
