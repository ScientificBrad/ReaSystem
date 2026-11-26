# Known Limitations & Future Investigations

1. **Peripherals**:
   - Standard 2-button Master System controllers (Ports 1 & 2), keyboard, and XInput USB gamepads are fully supported.
   - **Light Phaser** (light gun) and **SegaScope 3D Glasses** (shutter glasses) are not yet implemented; H-counter latching on TH transitions is already wired in `SmsIoBus`/`Vdp` as groundwork for future Light Phaser support.
2. **YM2413 FM Sound Synthesis**:
   - Optional Japanese YM2413 FM sound unit implements ports `$F0`/`$F1`/`$F2` and a lightweight 9-channel sine synthesis engine so FM-aware software detects and plays FM channels. Full authentic 2-operator OPLL instrument patch ROMs and rhythm mode synthesis are planned for a future release.
3. **Headerless ROM Identification**:
   - Legitimate early/homebrew/Korean Master System ROMs without a `TMR SEGA` header cannot be 100% distinguished from headerless Game Gear ROMs without a checksum database. ReaMaster explicitly marks such ROMs as `PlatformConfidence.Ambiguous` (`[Headerless]` in the title bar) and runs them strictly in Master System mode.
4. **Hardware Verification Test Suites (ZEXALL-SMS / SMSVDPTest)**:
   - External homebrew test ROMs (ZEXALL-SMS, SMSVDPTest) were not present in the local workspace and were not downloaded automatically. ReaMaster's Z80 and VDP behaviour is verified by 45 built-in xUnit hardware tests; running external test ROMs can be done directly by opening them in `ReaMaster.exe`.
5. **Commercial Game Testing Scope**:
   - Only the two locally supplied `.sms` BIOS/game images in `ROMS/` were available for automated boot verification. Broader commercial cartridge testing requires user-supplied `.sms` images.
6. **Scanline-Level Timing**:
   - VDP rendering executes per-scanline (`228` CPU cycles/line) rather than per-dot (mid-scanline CRAM/scroll changes are latched at scanline boundaries). This is sufficient for the vast majority of Master System software, though rare mid-scanline raster tricks (e.g., certain European demos) may show minor line alignment differences.
