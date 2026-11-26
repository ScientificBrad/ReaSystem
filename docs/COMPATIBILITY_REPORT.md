# Compatibility Report

## Local ROM Verification Summary

Only two legally supplied Master System ROMs were present in `D:\Emulation\MasterSystem\ROMS\`. Both were tested via automated execution across **PAL** and **NTSC** configurations (300 frames each).

> **Verification Note**: Results below reflect **automated execution** (boot, VDP display enable, non-blank framebuffer rendering, IRQ activity). Full end-to-end manual gameplay was not performed in this headless automated session.

| Filename | SHA-256 | Platform | Region | Mapper | PAL Boot | NTSC Boot | Graphics | Audio | Notes |
|---|---|---|---|---|---|---|---|---|---|
| `[BIOS] Alex Kidd in Miracle World (BIOS Version) (World) (Sega Ages).sms` | `AAF39841BE10F9CD6908A95A7451C3A0C8AC77125EB412B7A41CAD260C888AB5` | Master System (Confirmed) | SMS Export | Sega (BIOS) | Pass | Pass | Active Mode 4 (>2 unique colours rendered) | PSG active | Automated 300-frame boot verification passed in PAL & NTSC |
| `[BIOS] Sonic The Hedgehog (Europe).sms` | `C51EC80B7A609C5EE3D203CEEE2B602AE4DFB4479CAF15DC1D030C40C0364E93` | Master System (Confirmed) | SMS Export | Sega (BIOS) | Pass | Pass | Active Mode 4 (>2 unique colours rendered) | PSG active | Automated 300-frame boot verification passed in PAL & NTSC |

## Commercial Titles Not Present Locally

The following titles from the target compatibility list were **not present** in `D:\Emulation\MasterSystem\ROMS\` and therefore were not tested:
- Alex Kidd in Miracle World (standalone cartridge)
- Sonic the Hedgehog (standalone cartridge), Sonic the Hedgehog 2, Sonic Chaos
- Wonder Boy, Wonder Boy III: The Dragon's Trap
- Castle of Illusion, Land of Illusion
- Golden Axe, Streets of Rage
- Out Run, Hang-On, Space Harrier
- Phantasy Star, R-Type, Shinobi, Fantasy Zone, Psycho Fox, Master of Darkness, Micro Machines

## Negative Compatibility Verification (Automated)

| Test Case | Expected Result | Actual Result |
|---|---|---|
| Game Gear ROM (`.gg`) | Rejected (`DetectedPlatform.GameGear`) | Pass |
| Game Gear ROM renamed to `.sms` (region codes 5, 6, 7) | Rejected (`DetectedPlatform.GameGear`) | Pass |
| ZIP archive containing `.gg` | Rejected (`DetectedPlatform.GameGear`) | Pass |
| Mega Drive / Genesis ROM renamed to `.sms` | Rejected (`DetectedPlatform.MegaDrive`) | Pass |
| Game Boy ROM renamed to `.sms` | Rejected (`DetectedPlatform.GameBoy`) | Pass |
| NES (`NES\x1A`) ROM renamed to `.sms` | Rejected (`DetectedPlatform.Nes`) | Pass |
| Empty / truncated / corrupted ROM | Rejected (`DetectedPlatform.Unknown`) | Pass |
| Headerless legitimate SMS ROM | Loaded as Master System with `PlatformConfidence.Ambiguous` | Pass |
