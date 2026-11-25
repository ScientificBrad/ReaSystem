# ReaGear

Sega Game Gear & Master System emulator written in C# (.NET 8).

## Features
- Z80 CPU core with full instruction set, interrupt modes (IM 0/1/2), NMI, and cycle-accurate prefix/refresh handling
- Game Gear Mode 4 VDP (160×144, 12-bit RGB444 CRAM) and Master System compatibility mode (256×192, 6-bit RGB222 CRAM)
- SN76489 stereo PSG (3 tone channels, 16-bit LFSR noise, stereo panning) with Win32 `waveOut` audio
- Sega and Codemasters cartridge mappers with `.sav` battery-backed SRAM persistence
- Optional Game Gear BIOS (`BOOTROM/bios.gg`) and Master System BIOS support

## Controls
- **Arrow Keys**: D-Pad
- **Z**: Button 1
- **X**: Button 2
- **Enter**: Start (Game Gear) / Pause NMI (Master System)
- **Ctrl+O**: Open ROM (`.gg`, `.sms`, `.bin`) or drag-and-drop onto the window
- **Ctrl+R**: Reset
- **Ctrl+P**: Pause / Resume
- **Ctrl+M**: Mute Audio

## Build & Run
```powershell
dotnet build -c Release REGameGear.sln
dotnet test -c Release REGameGear.sln
```

Standalone executable: `Release\REGameGear.exe`

## Structure
- `src/REGameGear.Core` — Emulation core (CPU, memory/mappers, VDP, PSG, input)
- `src/REGameGear.App` — Windows desktop frontend
- `TESTS/REGameGear.Tests` — Unit and integration test suite
- `Release/` — Published standalone `REGameGear.exe`
- `BOOTROM/` — Optional local BIOS ROM (not distributed)
- `ROMs/` — Local game ROMs (not distributed)
