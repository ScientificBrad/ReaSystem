namespace REGameGear.Core.Vdp;

public sealed partial class Vdp
{
    private uint GetColor(int index)
    {
        if (IsSmsMode)
        {
            byte rawSms = Cram[index & 0x1F];
            uint sr = (uint)((rawSms & 0x03) * 85);
            uint sg = (uint)(((rawSms >> 2) & 0x03) * 85);
            uint sb = (uint)(((rawSms >> 4) & 0x03) * 85);
            return 0xFF000000u | (sr << 16) | (sg << 8) | sb;
        }

        int offset = (index & 0x1F) * 2;
        ushort raw = (ushort)(Cram[offset] | (Cram[offset + 1] << 8));
        int r4 = raw & 0x0F;
        int g4 = (raw >> 4) & 0x0F;
        int b4 = (raw >> 8) & 0x0F;
        uint r = (uint)((r4 << 4) | r4);
        uint g = (uint)((g4 << 4) | g4);
        uint b = (uint)((b4 << 4) | b4);
        return 0xFF000000u | (r << 16) | (g << 8) | b;
    }

    private void RenderScanline(int line)
    {
        uint backdrop = GetColor(16 + (_registers[7] & 0x0F));
        bool displayEnabled = (_registers[1] & 0x40) != 0;

        if (!displayEnabled)
        {
            Array.Fill(SmsFramebuffer, backdrop, line * 256, 256);
            if (line >= ViewportY && line < ViewportY + Height)
            {
                int rowOffset = (line - ViewportY) * Width;
                Array.Fill(Framebuffer, backdrop, rowOffset, Width);
            }
            return;
        }

        RenderBackground(line, backdrop);
        RenderSprites(line);

        if ((_registers[0] & 0x20) != 0)
        {
            for (int x = 0; x < 8; x++)
            {
                _lineBuffer[x] = backdrop;
            }
        }

        Array.Copy(_lineBuffer, 0, SmsFramebuffer, line * 256, 256);

        if (line >= ViewportY && line < ViewportY + Height)
        {
            int rowOffset = (line - ViewportY) * Width;
            Array.Copy(_lineBuffer, ViewportX, Framebuffer, rowOffset, Width);
        }
    }

    private void RenderBackground(int line, uint backdrop)
    {
        int nameTableBase = (_registers[2] & 0x0E) << 10;
        bool lockTop = (_registers[0] & 0x40) != 0 && line < 16;
        bool lockRight = (_registers[0] & 0x80) != 0;
        byte scrollX = lockTop ? (byte)0 : _registers[8];
        int fineX = scrollX & 7;
        int startTileX = (32 - (scrollX >> 3)) & 31;

        for (int col = 0; col < 32; col++)
        {
            int screenTileX = col * 8 + fineX;
            int yScroll = (lockRight && col >= 24) ? 0 : _latchedScrollY;
            int bgY = (line + yScroll) % 224;
            int tileRow = bgY >> 3;
            int fineY = bgY & 7;

            int mapCol = (startTileX + col) & 31;
            int mapAddr = (nameTableBase + (tileRow * 32 + mapCol) * 2) & 0x3FFF;
            ushort entry = (ushort)(Vram[mapAddr] | (Vram[mapAddr + 1] << 8));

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
                _lineBuffer[sx] = colorIdx == 0 && paletteBase == 0
                    ? GetColor(0)
                    : GetColor(paletteBase + colorIdx);
            }
        }
    }

    private void RenderSprites(int line)
    {
        Array.Clear(_spriteDrawn);

        int satBase = (_registers[5] & 0x7E) << 7;
        int patternBase = (_registers[6] & 0x04) << 11;
        bool tallSprites = (_registers[1] & 0x02) != 0;
        bool zoomed = (_registers[1] & 0x01) != 0;
        int spriteHeight = (tallSprites ? 16 : 8) * (zoomed ? 2 : 1);
        int spriteWidth = zoomed ? 16 : 8;
        int xShift = (_registers[0] & 0x08) != 0 ? -8 : 0;

        int spritesOnLine = 0;

        for (int i = 0; i < 64; i++)
        {
            byte rawY = Vram[(satBase + i) & 0x3FFF];
            if (rawY == 0xD0)
            {
                break;
            }

            int y = rawY >= 0xE0 ? rawY - 256 : rawY;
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
            int tileIndex = Vram[xnAddr + 1];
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
                if (sx < 0 || sx >= 256)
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
}
