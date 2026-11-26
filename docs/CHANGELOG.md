# Changelog

## [1.0.0] - 2026-11-26

### Added
- Created standalone **ReaMaster** solution (`ReaMaster.sln`, `ReaMaster.Core`, `ReaMaster.Desktop`, `ReaMaster.Tests`).
- Implemented `HardwareConfig` supporting selectable NTSC (60 Hz) and PAL (50 Hz), Master System I (315-5124) and Master System II (315-5246), Export and Japan regions, and optional Japanese YM2413 FM sound.
- Implemented authentic Master System I/O bus (`SmsIoBus`) with `$3E` memory control, `$3F` I/O port direction/level control for Export/Japan region detection, and VDP/PSG/controller port mirroring.
- Implemented dual Master System controller ports (`SmsInput`), console Reset button, console Pause button (Z80 NMI), and XInput USB controller polling.
- Implemented native Master System VDP (32-byte 6-bit RGB222 CRAM, 256×192 + 256×224/256×240 on 315-5246, NTSC & PAL V-counter jump tables, legacy TMS9918 modes, 315-5124 R2 bit-0 name table masking).
- Implemented mono SN76489 PSG with dynamic PAL/NTSC clock rate and optional YM2413 FM sound unit (`$F0`/`$F1`/`$F2`).
- Added Korean cartridge mapper (`KoreanCartridge`) alongside Sega, Codemasters, and Unbanked mappers.
- Added `RomIdentifier` with `.sms` / `.zip` loading, 512-byte copier header stripping, SHA-256 hashing, ambiguity reporting for headerless ROMs, and strict rejection of Game Gear (including renamed `.sms`), Mega Drive, Game Boy, NES, empty, and corrupted ROMs.
- Added deterministic save states (`RMST0001` format, `.rms` files), recent games persistence, fullscreen, integer scaling, 4:3 aspect ratio correction, volume control, PNG screenshots, FPS display, and live Z80/VDP/CRAM debugger.
- Added standalone release script (`tools/build-release.ps1`) producing `releases/ReaMaster.exe`.

### Removed
- Completely removed all Game Gear hardware, 160×144 LCD viewport/cropping, 12-bit 64-byte CRAM, stereo register `$06`, serial/link ports `$00-$06`, GG Start button, GG region register, `IsSmsMode` compatibility switching, and `REGameGear`/`ReaGear` branding from production code.
