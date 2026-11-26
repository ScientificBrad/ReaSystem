# ReaMaster

Standalone Sega Master System (1986) and Sega Master System II (1990) emulator written in C# (.NET 8).

ReaMaster is a dedicated Master System emulator separated cleanly from the inherited ReaGear (Game Gear) codebase. All Game Gear-specific hardware, compatibility modes, and branding have been removed from the production runtime.

## Features
- **CPU**: Zilog Z80A core with full documented/undocumented instruction set, interrupt modes (IM 0/1/2), NMI, HALT, refresh register, and cycle-accurate prefix timing.
- **Video (VDP)**: Selectable **Sega 315-5124 (Master System I)** and **Sega 315-5246 (Master System II)** revisions, native `256×192` Mode 4 output, extended `256×224` and `256×240` modes on 315-5246, 32-byte 6-bit RGB222 CRAM, 16 KB VRAM, hardware scrolling, sprite priority/collision/overflow, scanline/VBlank interrupts, and legacy TMS9918 modes.
- **Timing**: Independently selectable **NTSC** (3.579545 MHz, 262 scanlines, ~59.92 Hz) and **PAL** (3.546893 MHz, 313 scanlines, ~49.70 Hz) with accurate V-counter jump tables and high-resolution `Stopwatch` pacing.
- **Audio**: Mono SN76489-compatible PSG (3 tone channels + 16-bit LFSR noise) with Win32 `waveOut` output and optional Japanese YM2413 FM sound unit (`$F0`/`$F1`/`$F2`).
- **Controllers**: Two Master System controller ports (`$DC`/`$DD`), `$3F` I/O port direction/region control (Export vs Japan), physical console Pause button via Z80 NMI, keyboard + XInput USB gamepad support.
- **Cartridges & Validation**: Sega, Codemasters, Korean, and unbanked mappers, `.sms` and `.zip` support, battery-backed `.sav` SRAM, deterministic `.rms` save states, and strict platform validation rejecting Game Gear (even when renamed to `.sms`), Mega Drive, Game Boy, NES, and corrupted ROMs.
- **BIOS**: Optional user-supplied Master System BIOS (`BOOTROM/bios.sms` or custom path) plus direct cartridge boot.
- **Desktop Frontend**: Recent games, fullscreen (`F11` / `Alt+Enter`), integer scaling, 4:3 aspect ratio correction, volume/mute control, PNG screenshots (`F12`), FPS counter, and live Z80/VDP/CRAM debugger (`F9`).

## Controls
- **Player 1**: Arrow Keys = D-Pad | `Z` = Button 1 | `X` = Button 2 | `Enter` = Console Pause (NMI)
- **Player 2**: `W A S D` = D-Pad | `F` = Button 1 | `G` = Button 2
- **USB / XInput Controllers**: Plug-and-play support for Player 1 & Player 2 (Start = Console Pause NMI)
- **Shortcuts**: `Ctrl+O` Open ROM | `Ctrl+R` Reset | `Ctrl+P` Pause/Resume | `Ctrl+M` Mute | `F5`/`F7` Save/Load State | `F9` Debugger | `F11` Fullscreen | `F12` Screenshot

## Build & Release
```powershell
dotnet build -c Release ReaMaster.sln
dotnet test -c Release ReaMaster.sln
powershell -ExecutionPolicy Bypass -File tools\build-release.ps1
```

Standalone Windows executable: `releases\ReaMaster.exe`

## Repository Structure
- `ReaMaster.sln` — .NET 8 solution
- `src/ReaMaster.Core/` — Emulation core (Z80A, MemoryBus, SmsIoBus, VDP, PSG, YM2413, Input, Cartridges, RomIdentifier)
- `src/ReaMaster.Desktop/` — Windows desktop frontend and debugger
- `tests/ReaMaster.Tests/` — Automated hardware, integration, and negative validation test suite
- `docs/` — Hardware accuracy, compatibility, Game Gear removal audit, test results, and limitations
- `tools/` — Release build scripts
- `releases/` — Published standalone `ReaMaster.exe`
