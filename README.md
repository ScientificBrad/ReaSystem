# Project 008: Sega Game Gear (1990)

Project root: `D:\Emulation\GameGear`

## Hardware
Z80-family CPU, Sega VDP, PSG sound, 160 x 144 colour display.

## Firmware
- File: `BOOTROM\bios.gg`
- Bytes: **1024**
- MD5: `672e104c3be3a238301aceffc3b23fd6`
- SHA-256: `8c8a21335038285cfa03dc076100c1f0bfadf3e4ff70796f11f3dfaaab60eee2`
- Source: https://raw.githubusercontent.com/interface/retroarch_system/libretro/Sega%20-%20Game%20Gear/bios.gg

**Status:** Optional proprietary 1 KB boot ROM.

Some hardware models have a startup ROM, others effectively boot from cartridge. BIOS is optional for emulation; invalid cartridge headers can halt when enabled.

## Directories
- `BOOTROM\` internal BIOS/firmware where relevant
- `ROMs\` cartridge game images (not bundled)
- `TEST_ROMs\` legally shareable test programs, if available
- `DOCS\` hardware reference links
- `REA\` future reverse-engineering evidence
- `SOURCES\` provenance and download records

## Source and redistribution warning
The original boot firmware images were obtained from a publicly accessible third-party GitHub repository. Public availability does **not** establish authorisation to redistribute proprietary firmware. Do not commit original BIOS or commercial cartridge ROM images to a public repository. See `DOCS\REFERENCE_LINKS.md` for primary documentation.
