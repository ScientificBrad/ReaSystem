# Test Results

**Date**: 2026-11-26  
**Framework**: xUnit (.NET 8.0, `Release` & `Debug` configurations)  
**Result**: **45 Passed, 0 Failed, 0 Skipped** (Duration: ~1.0 s in Release)

## Test Suite Breakdown

| Test Class | Count | Coverage |
|---|---|---|
| `Z80Tests` | 15 | DAA BCD add/sub, DJNZ exact cycles, RES/SET flag preservation, indexed IX/IY timing, chained/ignored DD/FD prefixes |
| `Z80ExtendedTests` | 5 | 16-bit ADC/SBC HL flags, rotates/shifts/RRD/RLD/exchanges, IM0/IM1/IM2 & EI delay & HALT, R register & LD A,R IFF2 parity, LDIR/CPIR/INI/OUTI block ops, NMI & RETN |
| `MemoryAndMapperTests` | 5 | 8 KB RAM mirroring (`$C000-$FFFF`), Sega mapper & 32 KB SRAM banking, Codemasters mapper & 8 KB RAM, Korean `$A000` mapper, BIOS mapping & `$3E` control |
| `VdpTests` | 6 | 6-bit RGB222 CRAM & VRAM read buffer, native 256×192 BG & sprite rendering, sprite collision & >8 overflow flags, line & frame interrupts, SMS1 (315-5124) vs SMS2 (315-5246) extended modes, PAL & NTSC V-counter jumps |
| `PsgTests` | 3 | Mono tone channel oscillation, PAL-clocked 16-bit LFSR noise channel, optional YM2413 `$F2` detection port |
| `RomValidationTests` | 7 (9 cases) | Valid SMS Export/Japan headers, Game Gear rejection (`.gg` and renamed `.sms` for region codes 5/6/7), Mega Drive/Game Boy/NES rejection, empty/corrupted ROM rejection, headerless ambiguity reporting, `.zip` loading & GG-in-ZIP rejection |
| `SystemIntegrationTests` | 7 | Full synthetic SMS ROM (VDP + PSG + VBlank IRQ + P1/P2 input + Pause NMI), `$3F` Export vs Japan region detection, deterministic save-state restore (`RMST0001`), local Sonic BIOS & Alex Kidd BIOS boot in both PAL and NTSC |

## Smoke Test
- **Executable**: `D:\Emulation\MasterSystem\releases\ReaMaster.exe` (71.68 MB self-contained `win-x64` single-file binary).
- **Result**: Launched cleanly, ran for 2 seconds without crash or unhandled exception, and terminated cleanly on close.
