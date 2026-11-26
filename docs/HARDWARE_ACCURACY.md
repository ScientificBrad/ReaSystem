# Hardware Accuracy Reference

## CPU — Zilog Z80A
- **Clock Rates**: NTSC `3,579,545 Hz` / PAL `3,546,893 Hz`.
- **Instruction Set**: Full documented and undocumented opcodes (main, `CB`, `ED`, `DD`, `FD`, `DDCB`, `FDCB`), verified by automated ALU/DAA/block/prefix/flag unit tests.
- **Interrupts**: Maskable interrupts (`IM 0`, `IM 1`, `IM 2`), `EI` one-instruction delay, `HALT` NOP cycling with `R` increment, and non-maskable interrupts (`NMI` -> `$0066`, `IFF1` -> `IFF2`, restored by `RETN`) wired to the console Pause button.

## Memory Map & Control (`$3E`)
- `$0000-$BFFF`: BIOS ROM (when `$3E` bit 3 = 0 and BIOS image present) or Cartridge ROM/SRAM (when `$3E` bit 6 = 0); open bus returns `$FF`.
- `$C000-$DFFF`: 8 KB System RAM (when `$3E` bit 4 = 0).
- `$E000-$FFFF`: 8 KB System RAM mirror (`address & 0x1FFF`), with Sega mapper registers at `$FFFC-$FFFF`.
- **Direct Boot vs BIOS Boot**:
  - *BIOS-assisted boot*: Maps user-supplied SMS BIOS at `$0000-$BFFF` (`$3E = 0x00`), starts Z80 at `$0000` with `SP = $FFFF`, executes BIOS hardware init, cartridge check, and either boots built-in game or unmaps BIOS (`$3E |= 0x08`) and hands off to cartridge.
  - *Direct cartridge boot*: Unmaps BIOS immediately (`$3E |= 0x08`), initializes `SP = $DFF0` (matching post-BIOS state expected by some cartridges), and executes cartridge at `$0000`.

## Video Display Processor (Sega 315-5124 & 315-5246)
- **VRAM**: 16 KB (`$0000-$3FFF`) with 1-byte read prefetch buffer and auto-incrementing 14-bit address pointer.
- **CRAM**: 32 bytes, 6-bit RGB222 (`--BBGGRR`), direct single-byte writes, mapped to 32-bit RGB via `channel * 85` (`0x00`, `0x55`, `0xAA`, `0xFF`).
- **Resolutions**:
  - `315-5124` (Master System I): `256×192` Mode 4 + legacy TMS9918 modes. Implements the documented R2 bit-0 name table address bit-10 mask quirk.
  - `315-5246` (Master System II): `256×192`, `256×224` (`M2=1, M1=1`), and `256×240` (`M2=1, M3=1`) Mode 4 + legacy TMS9918 modes. In 224/240-line modes, SAT `$D0` terminator is disabled and vertical scroll wraps at 256 lines.
- **Timing & V-Counter**:
  - `228` CPU cycles per scanline.
  - NTSC: `262` scanlines (`59,736` cycles/frame, `59.9227 Hz`), 192-line V-counter jumps `$DA -> $D5`.
  - PAL: `313` scanlines (`71,364` cycles/frame, `49.7015 Hz`), 192-line V-counter jumps `$F2 -> $BA`.
- **Sprites & Interrupts**: 64-entry SAT, 8 sprites/scanline overflow flag (`status & 0x40`), pixel collision flag (`status & 0x20`), 8×8 / 8×16 / zoomed sprites, left-column blanking/shift, top-row X-scroll lock, right-column Y-scroll lock, R10 scanline interrupt counter, and VBlank frame interrupt.

## Audio
- **PSG (SN76489)**: Mono output, 3 square-wave tone channels + 1 16-bit LFSR noise channel (white noise taps at bits 0 and 3), CPU clock / 16 divider, 2 dB/step volume table, constant-high DC output for tone periods 0 and 1 (supporting PCM playback tricks).
- **Optional YM2413 FM**: Exposed on ports `$F0`/`$F1`/`$F2` only when enabled in hardware settings.

## Controllers & I/O (`$3F`, `$DC`, `$DD`)
- Port `$DC` (even `$C0-$FF`): P1 Up/Down/Left/Right/B1/B2, P2 Up/Down.
- Port `$DD` (odd `$C0-$FF`): P2 Left/Right/B1/B2, Reset button, Port A/B TH pins.
- Port `$3F`: Direction and output level control for TR/TH pins. Export consoles echo output TH/TR levels back on `$DC`/`$DD`; Japanese consoles do not echo TH bits (standard SMS region detection mechanism).
