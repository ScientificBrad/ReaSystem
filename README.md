<div align="center">

# ReaMaster

**Sega Master System (1986) & Sega Master System II (1990) Emulator for Windows**

[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](https://github.com/ScientificBrad/ReaSystem/releases/latest)
[![Release](https://img.shields.io/badge/Release-v1.0.0-2EA043)](https://github.com/ScientificBrad/ReaSystem/releases/latest)
[![Hardware](https://img.shields.io/badge/VDP-315--5124%20%26%20315--5246-E60012)](#features)

*Standalone EXE, portable ZIP, and one-command Windows install. Built from scratch in C# / .NET 8 with native Master System hardware accuracy — zero Game Gear compatibility hacks.*

<br/>

![ReaMaster Gameplay Demo](docs/media/demo.gif)

[Download Latest Release (v1.0.0)](https://github.com/ScientificBrad/ReaSystem/releases/latest) · [Watch H.264 Gameplay Video](docs/media/demo.mp4)

</div>

---

## Quick Install (Windows)

Run in PowerShell to download, verify SHA-256, install to `%LocalAppData%\Programs\ReaMaster`, and create a Start Menu shortcut:

```powershell
irm https://raw.githubusercontent.com/ScientificBrad/ReaSystem/master/install.ps1 | iex
```

Or download the portable ZIP directly from [Releases](https://github.com/ScientificBrad/ReaSystem/releases/latest) and run `ReaMaster.exe`.

---

## Screenshots

| Sonic the Hedgehog (NTSC) | Alex Kidd in Miracle World (NTSC) | Chase H.Q. (PAL) |
| :---: | :---: | :---: |
| ![Sonic the Hedgehog](docs/media/sonic.png) | ![Alex Kidd in Miracle World](docs/media/alex_kidd.png) | ![Chase H.Q.](docs/media/chase_hq.png) |
| **Operation Wolf (PAL)** | **Wonder Boy III (NTSC)** | **R-Type (NTSC)** |
| ![Operation Wolf](docs/media/operation_wolf.png) | ![Wonder Boy III](docs/media/wonder_boy_iii.png) | ![R-Type](docs/media/r_type.png) |

---

## Features

- **Zilog Z80A CPU**: Complete documented & undocumented instruction set, interrupt modes (`IM 0/1/2`), `HALT`, refresh register `R`, and console Pause button via `NMI` (`$0066`).
- **Sega 315-5124 (SMS1) & 315-5246 (SMS2) VDP**: Native `256×192` Mode 4 plus extended `256×224` / `256×240` on SMS2, 32-byte 6-bit RGB222 CRAM, 16 KB VRAM, hardware scrolling, sprite priority/collision/overflow, scanline & VBlank interrupts, and legacy TMS9918 modes.
- **Tear-Free Video**: DWM VSync (`DwmFlush`) presentation, automatic **Crop Left 8-Pixel Border** (`R0` bit 5), integer scaling, 4:3 aspect ratio correction, fullscreen (`F11`), and PNG screenshots (`F12`).
- **Auto PAL / NTSC Timing**: Automatically detects PAL (`50 Hz`, 313 scanlines) and NTSC (`60 Hz`, 262 scanlines) by ROM region, with manual override under **System**.
- **Audio**: Mono SN76489 PSG (3 tone channels + 16-bit LFSR noise) with Win32 `waveOut` output and optional Japanese **YM2413 FM Sound** (`$F0`/`$F1`/`$F2`).
- **Controllers & Light Phaser**: Dual Master System ports (`$DC`/`$DD`), `$3F` Export/Japan region detection, keyboard + plug-and-play **XInput USB gamepads**, **Swap Controller Ports (P1 ↔ P2)**, and **Mouse-driven Light Phaser** with crosshair overlay (`Ctrl+L`).
- **Cartridges & Saves**: Sega, Codemasters, Korean, and unbanked mappers; `.sms` and `.zip` support; battery-backed `.sav` SRAM; deterministic `.rms` save states (`F5`/`F7`); optional user-supplied `BOOTROM/bios.sms`; strict platform validation rejecting non-Master System ROMs.
- **Built-in Debugger**: Live Z80A registers, VDP state, and 32-colour CRAM palette viewer (`F9`).

---

## Controls & Shortcuts

| Action | Default Binding |
| :--- | :--- |
| **Player 1 D-Pad** | `Arrow Keys` / XInput Pad 1 |
| **Player 1 Button 1 / Button 2** | `Z` / `X` (XInput `A`/`X` & `B`) |
| **Console Pause Button (NMI)** | `Enter` / XInput `Start` |
| **Player 2 D-Pad / B1 / B2** | `W A S D` / `F` / `G` (or XInput Pad 2) |
| **Light Phaser (Mouse on Port 1)** | `Ctrl+L` — Mouse = Aim, `Left Click` = Trigger, `Right Click` = Grenade |
| **Open ROM / Reset / Pause** | `Ctrl+O` / `Ctrl+R` / `Ctrl+P` |
| **Save State / Load State** | `F5` / `F7` |
| **Fullscreen / Screenshot / Debugger** | `F11` (or `Alt+Enter`) / `F12` / `F9` |
