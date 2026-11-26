# Game Gear Removal Audit

This document records every inherited component from **ReaGear** (`REGameGear.sln`) and documents whether it was **Removed**, **Rewritten**, or **Retained** in **ReaMaster**.

## Removed Components
| Original Component | Reason for Removal |
|---|---|
| `REGameGear.sln`, `REGameGear.Core.csproj`, `REGameGear.App.csproj`, `REGameGear.Tests.csproj` | Replaced with dedicated `ReaMaster.sln`, `ReaMaster.Core`, `ReaMaster.Desktop`, `ReaMaster.Tests`. |
| `src/REGameGear.Core/GameGear.cs` | Replaced by `src/ReaMaster.Core/MasterSystem.cs` with zero Game Gear compatibility switching. |
| `src/REGameGear.Core/Memory/GameGearIoBus.cs` | Contained Game Gear ports `$00-$06`, serial/link cable stubs, Start button port `$00`, and GG stereo register `$06`. Replaced by `SmsIoBus.cs`. |
| `src/REGameGear.Core/Peripherals/Input.cs` (`GameGearInput`) | Contained Game Gear Start button and GG port `$00` region bit. Replaced by dual-port `SmsInput.cs` with `$3F` TR/TH direction control. |
| VDP 160×144 LCD viewport (`ViewportX = 48`, `ViewportY = 24`, `Framebuffer[160*144]`, `IsSmsMode`) | Game Gear handheld LCD cropping removed; VDP outputs native Master System `256×192` (and `256×224`/`256×240` on 315-5246). |
| VDP 12-bit 64-byte CRAM & `_cramLatch` | Replaced with authentic Master System 32-byte 6-bit RGB222 CRAM with direct single-byte writes. |
| PSG stereo panning (`_stereoMask`, `WriteStereo`) & stereo `WaveOutAudio` (`nChannels = 2`) | Removed; Master System PSG is mono (`nChannels = 1`). |
| `BOOTROM/bios.gg` auto-loading in `BootRomLocator` | Replaced with `BOOTROM/bios.sms` lookup; `.gg` BIOS files are explicitly rejected. |
| `tests/REGameGear.Tests/ScaffoldTests.cs` | Contained Game Gear scaffold assertions; replaced with SMS hardware and negative validation tests. |
| `Release/REGameGear.exe` | Removed; replaced by `releases/ReaMaster.exe`. |

## Rewritten Components
| Component | Summary of Changes |
|---|---|
| `Vdp.cs` & `Vdp.Render.cs` | Native 256×192/224/240 SMS rendering, 315-5124 vs 315-5246 model support, PAL & NTSC V-counter jump tables, legacy TMS9918 modes, save-state serialization. |
| `Psg.cs` | Mono SN76489 output, configurable PAL/NTSC CPU clock rate, optional YM2413 mix-in, save-state serialization. |
| `MemoryBus.cs` | Full SMS `$3E` memory control (BIOS, cartridge, RAM, I/O enable bits), 8 KB RAM mirroring, save-state serialization. |
| `CartridgeFactory.cs` & `RomIdentifier.cs` | Strict SMS platform validation rejecting Game Gear (including renamed `.sms`), Mega Drive, Game Boy, NES, and corrupted ROMs; `.zip` support; Korean mapper support. |
| `EmulatorForm.cs` & Desktop Frontend | Rebranded as ReaMaster with SMS icon, PAL/NTSC, SMS1/SMS2, Export/Japan, FM Sound, XInput, Save/Load States, Screenshots, Fullscreen, Integer Scaling, 4:3 Aspect Ratio, and Debugger. |

## Retained Components
| Component | Justification |
|---|---|
| `src/ReaMaster.Core/Cpu/Z80*.cs` | The Zilog Z80A CPU architecture is shared identically between Master System and Game Gear. Retained with updated `ReaMaster.Core.Cpu` namespace and added `Z80.State.cs` for deterministic save states. |
| `SegaCartridge.cs`, `CodemastersCartridge.cs`, `LinearCartridge.cs` | Authentic Master System cartridge mappers. Retained with updated namespace, `MapperType`, `Reset()`, and save-state support. |
| `Z80Tests.cs`, `Z80ExtendedTests.cs` | Verified Z80 instruction/timing/flag/interrupt test suite retained intact. |

## Automated Source Audit
A regex scan across `src/**/*.cs` for `REGameGear|ReaGear|GameGear|ViewportX|ViewportY|WriteStereo|_cramLatch|IsSmsMode|bios\.gg` returned **0 matches**.
