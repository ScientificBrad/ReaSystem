namespace ReaMaster.Core.Vdp;

public sealed partial class Vdp
{
    // Standard TMS9918 16-colour fixed palette for legacy modes (Mode 0/1/2/3)
    private static readonly uint[] TmsPalette =
    {
        0xFF000000u, 0xFF000000u, 0xFF21C842u, 0xFF5EDC78u,
        0xFF5455EDu, 0xFF7D76FCu, 0xFFD4524Du, 0xFF42EBF5u,
        0xFFFC5554u, 0xFFFF7978u, 0xFFD4C154u, 0xFFE6CE80u,
        0xFF21B03Bu, 0xFFC95BBAu, 0xFFCCCCCCu, 0xFFFFFFFFu
    };

    /// <summary>
    /// Converts a 6-bit Master System CRAM entry (--BBGGRR) to 32-bit ARGB (0xFFRRGGBB).
    /// </summary>
    public static uint ConvertSmsColor(byte rawSms)
    {
        uint r = (uint)((rawSms & 0x03) * 85);
        uint g = (uint)(((rawSms >> 2) & 0x03) * 85);
        uint b = (uint)(((rawSms >> 4) & 0x03) * 85);
        return 0xFF000000u | (r << 16) | (g << 8) | b;
    }

    private uint GetColor(int index)
    {
        return ConvertSmsColor(Cram[index & 0x1F]);
    }

    private void RenderScanline(int line, int activeHeight)
    {
        if (!IsMode4)
        {
            RenderLegacyScanline(line);
            return;
        }

        uint backdrop = GetColor(16 + (_registers[7] & 0x0F));
        bool displayEnabled = (_registers[1] & 0x40) != 0;

        if (!displayEnabled)
        {
            Array.Fill(Framebuffer, backdrop, line * ScreenWidth, ScreenWidth);
            return;
        }

        RenderMode4Background(line, activeHeight);
        RenderMode4Sprites(line, activeHeight);

        // R0 bit 5: mask left 8-pixel column with backdrop colour
        if ((_registers[0] & 0x20) != 0)
        {
            for (int x = 0; x < 8; x++)
            {
                _lineBuffer[x] = backdrop;
            }
        }

        Array.Copy(_lineBuffer, 0, Framebuffer, line * ScreenWidth, ScreenWidth);
    }

    private void RenderMode4Background(int line, int activeHeight)
    {
        bool extended = activeHeight > DefaultScreenHeight;
        int nameTableBase;
        if (extended)
        {
            nameTableBase = ((_registers[2] & 0x0C) << 10) | 0x0700;
        }
        else
        {
            nameTableBase = (_registers[2] & 0x0E) << 10;
        }

        // Sega 315-5124 (SMS1) quirk: bit 0 of R2 acts as a mask on address bit 10 of name table
        int nameTableMask = (Model == SmsModel.MasterSystem1 && !extended && (_registers[2] & 0x01) == 0)
            ? ~0x0400
            : ~0;

        bool lockTop = (_registers[0] & 0x40) != 0 && line < 16;
        bool lockRight = (_registers[0] & 0x80) != 0;
        byte scrollX = lockTop ? (byte)0 : _registers[8];
        int fineX = scrollX & 7;
        int startTileX = (32 - (scrollX >> 3)) & 31;
        int vScrollWrap = extended ? 256 : 224;

        for (int col = 0; col < 32; col++)
        {
            int screenTileX = col * 8 + fineX;
            int yScroll = (lockRight && col >= 24) ? 0 : _latchedScrollY;
            int bgY = (line + yScroll) % vScrollWrap;
            int tileRow = bgY >> 3;
            int fineY = bgY & 7;

            int mapCol = (startTileX + col) & 31;
            int mapAddr = ((nameTableBase + (tileRow * 32 + mapCol) * 2) & nameTableMask) & 0x3FFF;
            ushort entry = (ushort)(Vram[mapAddr] | (Vram[(mapAddr + 1) & 0x3FFF] << 8));

            int tileIndex = entry & 0x01FF;
            bool hFlip = (entry & 0x0200) != 0;
            bool vFlip = (entry & 0x0400) != 0;
            int paletteBase = (entry & 0x0800) != 0 ? 16 : 0;
            bool priority = (entry & 0x1000) != 0;

            int rowInTile = vFlip ? (7 - fineY) : fineY;
            int tileAddr = (tileIndex * 32 + rowInTile * 4) & 0x3FFF;

            byte p0 = Vram[tileAddr];
            byte p1 = Vram[tileAddr + 1];
            byte p2 = Vram[tileAddr + 2];
            byte p3 = Vram[tileAddr + 3];

            for (int px = 0; px < 8; px++)
            {
                int sx = (screenTileX + px) & 0xFF;
                int bit = hFlip ? px : (7 - px);
                int colorIdx = ((p0 >> bit) & 1)
                    | (((p1 >> bit) & 1) << 1)
                    | (((p2 >> bit) & 1) << 2)
                    | (((p3 >> bit) & 1) << 3);

                _bgColorIndices[sx] = (byte)colorIdx;
                _bgPriority[sx] = priority;
                _lineBuffer[sx] = GetColor(paletteBase + colorIdx);
            }
        }
    }

    private void RenderMode4Sprites(int line, int activeHeight)
    {
        Array.Clear(_spriteDrawn);

        int satBase = (_registers[5] & 0x7E) << 7;
        int patternBase = (_registers[6] & 0x04) << 11;
        bool tallSprites = (_registers[1] & 0x02) != 0;
        bool zoomed = (_registers[1] & 0x01) != 0;
        int spriteHeight = (tallSprites ? 16 : 8) * (zoomed ? 2 : 1);
        int spriteWidth = zoomed ? 16 : 8;
        int xShift = (_registers[0] & 0x08) != 0 ? -8 : 0;
        bool allowD0Terminator = activeHeight == DefaultScreenHeight;

        int spritesOnLine = 0;

        for (int i = 0; i < 64; i++)
        {
            byte rawY = Vram[(satBase + i) & 0x3FFF];
            if (allowD0Terminator && rawY == 0xD0)
            {
                break;
            }

            int y = rawY >= 0xF0 ? rawY - 256 : rawY;
            int spriteTop = y + 1;
            int dy = line - spriteTop;
            if (dy < 0 || dy >= spriteHeight)
            {
                continue;
            }

            spritesOnLine++;
            if (spritesOnLine > 8)
            {
                _status |= 0x40;
                break;
            }

            int xnAddr = (satBase + 0x80 + i * 2) & 0x3FFF;
            int spriteX = Vram[xnAddr] + xShift;
            int tileIndex = Vram[(xnAddr + 1) & 0x3FFF];
            if (tallSprites)
            {
                tileIndex &= 0xFE;
            }

            int rowInSprite = zoomed ? (dy >> 1) : dy;
            int tileAddr = (patternBase + tileIndex * 32 + rowInSprite * 4) & 0x3FFF;

            byte p0 = Vram[tileAddr];
            byte p1 = Vram[tileAddr + 1];
            byte p2 = Vram[tileAddr + 2];
            byte p3 = Vram[tileAddr + 3];

            for (int px = 0; px < spriteWidth; px++)
            {
                int sx = spriteX + px;
                if (sx < 0 || sx >= ScreenWidth)
                {
                    continue;
                }

                int bit = 7 - (zoomed ? (px >> 1) : px);
                int colorIdx = ((p0 >> bit) & 1)
                    | (((p1 >> bit) & 1) << 1)
                    | (((p2 >> bit) & 1) << 2)
                    | (((p3 >> bit) & 1) << 3);

                if (colorIdx == 0)
                {
                    continue;
                }

                if (_spriteDrawn[sx])
                {
                    _status |= 0x20;
                    continue;
                }

                _spriteDrawn[sx] = true;

                if (!_bgPriority[sx] || _bgColorIndices[sx] == 0)
                {
                    _lineBuffer[sx] = GetColor(16 + colorIdx);
                }
            }
        }
    }

    private void RenderLegacyScanline(int line)
    {
        uint backdrop = TmsPalette[_registers[7] & 0x0F];
        bool displayEnabled = (_registers[1] & 0x40) != 0;
        if (!displayEnabled)
        {
            Array.Fill(Framebuffer, backdrop, line * ScreenWidth, ScreenWidth);
            return;
        }

        bool m2 = (_registers[0] & 0x02) != 0;
        int nameTableBase = (_registers[2] & 0x0F) << 10;
        int tileRow = line >> 3;
        int fineY = line & 7;

        int colorTableBase = m2 ? ((_registers[3] & 0x80) << 6) : (_registers[3] << 6);
        int patternBase = m2 ? ((_registers[4] & 0x04) << 11) : ((_registers[4] & 0x07) << 11);
        int section = tileRow >> 3;

        for (int col = 0; col < 32; col++)
        {
            byte tile = Vram[(nameTableBase + tileRow * 32 + col) & 0x3FFF];
            int patternOffset = m2 ? ((section << 8) | tile) : tile;
            byte pattern = Vram[(patternBase + patternOffset * 8 + fineY) & 0x3FFF];
            byte colorByte = m2
                ? Vram[(colorTableBase + patternOffset * 8 + fineY) & 0x3FFF]
                : Vram[(colorTableBase + (tile >> 3)) & 0x3FFF];

            int fg = (colorByte >> 4) & 0x0F;
            int bg = colorByte & 0x0F;
            uint fgColor = fg == 0 ? backdrop : TmsPalette[fg];
            uint bgColor = bg == 0 ? backdrop : TmsPalette[bg];

            for (int px = 0; px < 8; px++)
            {
                bool set = ((pattern >> (7 - px)) & 1) != 0;
                _lineBuffer[col * 8 + px] = set ? fgColor : bgColor;
            }
        }

        Array.Copy(_lineBuffer, 0, Framebuffer, line * ScreenWidth, ScreenWidth);
    }
}
