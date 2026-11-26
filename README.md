<div align="center">

# ReaMaster

**Standalone Sega Master System (1986) & Sega Master System II (1990) Emulator**

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](#build--release)
[![Tests](https://img.shields.io/badge/Hardware%20Tests-45%20Passed-2EA043)](docs/TEST_RESULTS.md)
[![Hardware](https://img.shields.io/badge/VDP-315--5124%20%26%20315--5246-E60012)](docs/HARDWARE_ACCURACY.md)

*A dedicated, hardware-focused Sega Master System emulator written in C# (.NET 8) — native 256×192 / 224 / 240 Mode 4 & TMS9918 video, Z80A CPU, PAL/NTSC auto-timing, mono SN76489 PSG, optional YM2413 FM, and mouse-driven Light Phaser support.*

<br/>

![ReaMaster Gameplay Demo](docs/media/demo.gif)

[Watch H.264 Gameplay Video (`demo.mp4`)](docs/media/demo.mp4)

</div>

---

## Screenshots

Captured directly from `ReaMaster.Core` at 2× nearest-neighbor scale with left 8-pixel overscan border cropping enabled:

| Sonic the Hedgehog (NTSC) | Alex Kidd in Miracle World (NTSC) | Chase H.Q. (PAL) |
| :---: | :---: | :---: |
| ![Sonic the Hedgehog](docs/media/sonic.png) | ![Alex Kidd in Miracle World](docs/media/alex_kidd.png) | ![Chase H.Q.](docs/media/chase_hq.png) |
| **Operation Wolf (PAL)** | **Wonder Boy III (NTSC)** | **R-Type (NTSC)** |
| ![Operation Wolf](docs/media/operation_wolf.png) | ![Wonder Boy III](docs/media/wonder_boy_iii.png) | ![R-Type](docs/media/r_type.png) |

---

## Key Features

- **Zilog Z80A CPU**: Full documented & undocumented instruction set (`CB`, `ED`, `DD`, `FD`, `DDCB`, `FDCB`), `IM 0/1/2`, `EI` delay, `HALT`, refresh register `R`, and console Pause button via `NMI` (`$0066`).
- **Sega 315-5124 (SMS1) & 315-5246 (SMS2) VDP**:
  - Native `256×192` Mode 4 + extended `256×224` and `256×240` modes on 315-5246.
  - 32-byte 6-bit RGB222 CRAM, 16 KB VRAM with read prefetch buffer, hardware scrolling, sprite priority, collision & >8 overflow flags, scanline (`R10`) & VBlank interrupts, and legacy TMS9918 modes.
  - Automatic **Crop Left 8-Pixel Border** (`R0` bit 5 overscan mask) and tear-free DWM VSync (`DwmFlush`) presentation.
- **PAL & NTSC Hardware Timing**:
  - Automatically selects **PAL** (`3.546893 MHz`, 313 scanlines, ~49.70 Hz) or **NTSC** (`3.579545 MHz`, 262 scanlines, ~59.92 Hz) by region, with manual override and hardware-accurate V-counter jump tables.
- **Audio**:
  - Mono SN76489-compatible PSG (3 tone channels + 16-bit LFSR noise) with Win32 `waveOut` output and volume/mute controls.
  - Optional Japanese **YM2413 (OPLL) FM Sound Unit** on ports `$F0`/`$F1`/`$F2`.
- **Controllers & Peripherals**:
  - Dual Master System controller ports (`$DC`/`$DD`) with Export vs Japan `$3F` TR/TH region detection.
  - Keyboard, plug-and-play **XInput USB gamepads**, **Swap Controller Ports (P1 ↔ P2)**, and **Mouse-driven Sega Light Phaser** with on-screen reticle (`Ctrl+L`).
- **Cartridges, BIOS & Validation**:
  - Sega, Codemasters, Korean (`$A000`), and unbanked mappers; `.sms` and `.zip` archive support.
  - Battery-backed `.sav` SRAM persistence and deterministic `.rms` (`RMST0001`) save states.
  - Optional user-supplied Master System BIOS (`BOOTROM/bios.sms`) or direct cartridge boot.
  - Strict platform validation rejecting Game Gear (`.gg` and renamed `.sms`), Mega Drive, Game Boy, NES, and corrupted ROMs.
- **Built-in Debugger**: Live Z80A registers, VDP registers/line status, and 32-colour CRAM palette viewer (`F9`).

---

## Controls & Shortcuts

| Input / Action | Default Binding |
| :--- | :--- |
| **Player 1 D-Pad** | `Arrow Keys` / XInput Pad 1 |
| **Player 1 Button 1 / Button 2** | `Z` / `X` (XInput `A`/`X` & `B`) |
| **Console Pause Button (NMI)** | `Enter` / XInput `Start` |
| **Player 2 D-Pad** | `W` `A` `S` `D` / XInput Pad 2 |
| **Player 2 Button 1 / Button 2** | `F` / `G` |
| **Light Phaser (Mouse on Port 1)** | `Ctrl+L` to toggle — Mouse = Aim, `Left Click` = Trigger, `Right Click` = Grenade |
| **Open ROM / Reset / Pause** | `Ctrl+O` / `Ctrl+R` / `Ctrl+P` |
| **Save State / Load State** | `F5` / `F7` |
| **Fullscreen / Screenshot / Debugger** | `F11` (or `Alt+Enter`) / `F12` / `F9` |

---

## Build & Release

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows x64.

```powershell
# Build solution
dotnet build -c Release ReaMaster.sln

# Run full automated hardware & validation test suite (45 tests)
dotnet test -c Release ReaMaster.sln

# Publish standalone self-contained releases\ReaMaster.exe
powershell -ExecutionPolicy Bypass -File tools\build-release.ps1
```

---

## Project Structure & Documentation

```text
ReaMaster.sln
├── src/
│   ├── ReaMaster.Core/       # Emulation core (Z80A, MemoryBus, SmsIoBus, VDP, PSG, YM2413, Input, Cartridges)
│   └── ReaMaster.Desktop/    # Windows frontend, waveOut audio, XInput, Light Phaser, Debugger
├── tests/
│   └── ReaMaster.Tests/      # 45 automated CPU, VDP, timing, audio, mapper, save-state & negative tests
├── docs/                     # Hardware specs, compatibility report, audit & media
├── tools/                    # Release packaging script
└── BOOTROM/                  # Optional local user-supplied bios.sms (not distributed)
```

### Technical Documentation
- [Hardware Accuracy Reference](docs/HARDWARE_ACCURACY.md)
- [Compatibility Report](docs/COMPATIBILITY_REPORT.md)
- [Test Results](docs/TEST_RESULTS.md)
- [Game Gear Removal Audit](docs/GAMEGEAR_REMOVAL_AUDIT.md)
- [Known Limitations](docs/KNOWN_LIMITATIONS.md)
- [Changelog](docs/CHANGELOG.md)
