using UnityEngine;

namespace FlockFive
{
    // Garden HUD seats. The hive plate stays bottom-right. Restart sits in the top
    // bar on the full halo quad (HiveArtRight). The garden skep is drawn so its
    // straw column shares the restart spiral's right edge, and the glow stops
    // on that column. Both rects are at rest (the welcome pulse is not part of
    // the seat). Draw them inside the HUD
    // shake matrix as-is. A world pin or a hit test applies Shake once, with the
    // same offset the matrix uses, so the hive moves with the restart.
    public static class CornerAnchor
    {
        public const float SizeRef = 72f;
        public const float InsetRef = 40f;
        // Air inside the safe area, above the home-indicator inset. Scaled by screen.
        public const float BottomMarginRef = 72f;
        // b103 (Brandon): on tablets the buttons sit on a fixed small buffer above the bottom safe edge, not
        // 72 ref px, so they never ride up into the lowest (ad) branch row. Phones are exactly as before.
        public const float TabletBottomMarginRef = 18f;
        public static float BottomMargin(float scale, float window)
            => Mathf.Lerp(BottomMarginRef, TabletBottomMarginRef, DeviceFit.Wide(window)) * scale;

        // b108 (Brandon): the one edge inset the Back medal sits at (left). Every top-right chip and full-width
        // banner on a page uses the mirror of it, so a right-hand pill is never flush with the display edge.
        public static float EdgeInset(Rect safe) => Mathf.Max(16f, safe.xMin + 10f);
        public static float EdgeInsetRight(float screenW, Rect safe)
            => Mathf.Max(16f, (screenW - safe.xMax) + 10f);

        // b131 (Brandon): Restart sits in the top bar, never in the playfield, so it cannot steal a
        // branch or perch tap. Its hit rect stays above PlayfieldTopGui (the highest reach of any
        // branch, bird or perch-pad hit) and inside the safe area, right of the streak stamp seat.
        public static void Garden(float screenW, float screenH, Rect safe,
            out float scale, out float top, out float bot, out Rect restart, out Rect hive)
        {
            GardenCore(screenW, screenH, safe, out scale, out top, out bot, out var seat, out hive);
            restart = TopBarRestart(screenW, screenH, safe, scale, top, hive);
        }

        // The old bottom-left restart seat. Garden lesson banners still centre on it (b102).
        public static Rect GardenBottomSeat(float screenW, float screenH, Rect safe)
        {
            GardenCore(screenW, screenH, safe, out _, out _, out _, out var seat, out _);
            return seat;
        }

        // HitBranch: nearest perch pad within 3.45 (empty branch while sending), birds within 1.05,
        // plus Physics2D overlap 2.6 around branch colliders. Conservative top of all of it, in world y.
        public const float BranchReachWorld = 3.45f + 0.6f;
        public static float TallFor(float w, float h) => Mathf.Max(1f, WorldBuilder.PortraitAspect / Mathf.Max(0.05f, w / Mathf.Max(1f, h)));
        public static float PlayfieldTopGui(float w, float h)
            => PlayfieldTopGui(w, h, 0f);

        // Top of the branch reach after the corner buttons have pushed the rows down.
        public static float PlayfieldTopGui(float w, float h, float safeTopNorm)
            => WorldToGui(w, h, 0f, GardenFit.TopRowFor(w, h, safeTopNorm) + BranchReachWorld).y;

        // Hive plate inset from the safe-area edge. Home and Restart use this same pad.
        public static float HiveEdgePad(float scale) => InsetRef * scale;

        // 44 pt on a phone. Height / 852 is the point scale (1179x2556 is 3x of 393x852).
        public static float PhoneCornerPx(float h)
        {
            float pt = h / 852f;
            if (pt < 1f) pt = 1f;
            return 44f * pt;
        }

        // 44 pt minimum tap target, in px (Screen.dpi when known, else 1 px per pt).
        public static float MinTapPx(float dpi) => 44f * (dpi > 1f ? dpi / 163f : 1f);

        // Right edge of the widest feeder layout (3 feeders: Triple + BulbHalf), plus air, in world x.
        // Every feeder count stays left of it, so Restart never moves between gardens.
        public const float FeederRightWorld = FeederRow.Triple + FeederRow.BulbHalf + 0.12f;
        public static float FeederRightGui(float w, float h) => WorldToGui(w, h, FeederRightWorld, 0f).x;

        // Right edge of the hive hit plate: InsetRef inside safe.xMax, clamped to the
        // screen. The plate is the tap target. The halo drawn around it is wider.
        public static float RightEdge(float screenW, Rect safe, float scale)
        {
            float edge = safe.xMax - InsetRef * scale;
            if (edge > screenW) edge = screenW;
            if (edge < 0f) edge = 0f;
            return edge;
        }

        // DrawHiveGlow's old pad. The restart rect still sits on this quad.
        public const float HiveGlowPadFrac = 0.18f;

        // HSV straw/orange columns of the button textures (right edge is exclusive).
        // fx_restart.png 751 wide, last straw column 739. fx_hive.png 1024, straw x 113..910.
        public const float RestartArtFrac = 740f / 751f;
        public const float HiveArtFrac = 911f / 1024f;
        public const float HiveArtLeftFrac = 113f / 1024f;

        // Right edge of the restart spiral the straw mask counts.
        public static float RestartGlyphRight(Rect restart)
        {
            return restart.xMin + restart.width * RestartArtFrac;
        }

        // Square the hive texture is drawn in so its straw column lands on the restart glyph.
        public static Rect HiveAlignedDraw(Rect hive, Rect restart)
        {
            float w = hive.width;
            float target = RestartGlyphRight(restart);
            float x = target - HiveArtFrac * w;
            return new Rect(x, hive.y, w, hive.height);
        }

        // Straw texels only. Right edge is the painted mask; the clear pad to the
        // right of the skep is not a hit.
        public static Rect HiveStrawHit(Rect draw)
        {
            if (draw.width < 2f) return draw;
            float x0 = draw.xMin + draw.width * HiveArtLeftFrac;
            float x1 = draw.xMin + draw.width * HiveArtFrac;
            return Rect.MinMaxRect(x0, draw.yMin, x1, draw.yMax);
        }

        // Glow disc ends on the straw's right texel, so the orange mask cannot
        // stick out past the skep.
        public static float HiveGlowOutset(float width)
        {
            return -width * (1f - HiveArtFrac);
        }

        // Resting halo quad's right edge (before the glyph pull). The welcome
        // pulse scales the halo for a fraction of a second; the seat stays on
        // this quad so Restart does not breathe, and does not jump when the
        // hive is hidden.
        public static float HiveArtRight(Rect hive)
        {
            if (hive.width < 2f) return hive.xMax;
            return hive.xMax + hive.width * HiveGlowPadFrac;
        }

        // Counted hive straw right edge for a texture drawn in `draw`.
        public static float HiveGlyphRight(Rect draw)
        {
            if (draw.width < 2f) return draw.xMax;
            return draw.xMin + draw.width * HiveArtFrac;
        }

        // Top-right corner. Outer right and top padding match the hive plate's inset
        // from the safe edge. Phones are 44 pt. iPad keeps its previous size.
        // Feeders and the top branches drop (ContentDrop) so this seat does not cover them.
        public static Rect TopBarRestart(float w, float h, Rect safe, float scale, float top, Rect hive)
        {
            if (safe.width < 2f || safe.height < 2f) safe = new Rect(0f, 0f, w, h);
            float safeTop = PhoneArea.GuiTopInset(h, safe);
            // Same inset the hive plate keeps from the safe edge, on the right and the top.
            float edge = HiveEdgePad(scale);
            float size = TallPhone(w, h) ? PhoneCornerPx(h) : LegacyIpadSize(w, h, scale, top, hive, safeTop);
            float y = safeTop + edge;
            float right = safe.xMax - edge;
            if (right > w) right = w;
            if (right < size) right = size;
            if (y < 0f) y = 0f;
            return new Rect(right - size, y, size, size);
        }

        // iPad seat size from before the padding move. The right edge was the hive halo;
        // the size itself stays, and the seat is then placed on the hive's edge pad.
        static float LegacyIpadSize(float w, float h, float scale, float top, Rect hive, float safeTop)
        {
            float pad = 6f * scale;
            float field = WorldToGui(w, h, 0f, WorldBuilder.RowY0Base(TallFor(w, h)) + BranchReachWorld).y;
            float limit = Mathf.Min(top, field) - pad;
            float y = safeTop + pad;
            float vert = limit - y;
            if (vert < 0f) vert = 0f;
            float size = Mathf.Min(SizeRef * scale, vert);
            float right = HiveArtRight(hive);
            if (right > w) right = w;
            if (right < 0f) right = 0f;
            float feeder = FeederRightGui(w, h);
            float gutter = right - (feeder + pad);
            if (size > gutter) size = gutter;
            float clear = right - feeder;
            if (clear < 0f) clear = 0f;
            // A tip laying out in points (TipPill.Evaluating > 1) reads the dpi in points too.
            float tap = Mathf.Max(MinTapPx(0f), MinTapPx(Screen.dpi / Mathf.Max(1, TipPill.Evaluating)));
            if (size < tap) size = tap < clear ? tap : clear;
            if (size > vert) size = vert;
            if (size < 0f) size = 0f;
            return size;
        }

        // fx_restart.png. ScaleToFit letterboxes this in the square seat.
        public const float RestartArtW = 751f;
        public const float RestartArtH = 685f;

        // Kept for the 28b6afaf comparison helpers (HomeIconAt28) and older tests.
        public static int HomeWordPx(float buttonSide)
        {
            int px = Mathf.Clamp(Mathf.RoundToInt(buttonSide * 0.30f), 13, 28);
            if (px > 12) px -= 1;
            return px;
        }

        // Bold "Restart" runs about 3.45 em (R .72, e/s/a .56, r .39, t .33).
        public const float RestartWordEm = 3.45f;
        public const float HomeWordEm = 2.20f;

        // Caption under the tile. 15 pt, then the same point scale as the phone seat.
        public const float CornerLabelPt = 15f;
        public const float HomeGlyphFrac = 0.82f;
        public const float RestartGlyphFrac = 0.82f;

        public static int CornerLabelFontPx(float screenH)
        {
            float pt = screenH / 852f;
            if (pt < 1f) pt = 1f;
            return Mathf.Max(1, Mathf.RoundToInt(CornerLabelPt * pt));
        }

        // Kept for Build123DriveTests restart-word-ring-scales (11->1, 27->2).
        public static int RestartWordPx(float buttonSide)
        {
            int px = HomeWordPx(buttonSide);
            int wide = Mathf.FloorToInt((buttonSide * 0.94f - 2f) / RestartWordEm);
            if (px > wide) px = wide;
            return Mathf.Max(8, px);
        }

        // Outline ring for the corner words. One pixel at point sizes, thicker on native pixels.
        public static int RestartWordRing(int px) => Mathf.Max(1, Mathf.RoundToInt(px * 0.07f));

        public static float CornerLabelHeight(int fontPx) => fontPx * 1.35f + 4f;

        public static float CornerLabelInk(string word, int fontPx)
        {
            if (string.IsNullOrEmpty(word) || fontPx < 1) return 0f;
            if (word == "Restart") return fontPx * RestartWordEm;
            if (word == "Home") return fontPx * HomeWordEm;
            return fontPx * 0.62f * word.Length;
        }

        // Under the tile, centered on it, then pulled inside the screen.
        public static Rect CornerLabelRect(Rect button, string word, float screenW, float screenH)
        {
            int font = CornerLabelFontPx(screenH);
            float ink = CornerLabelInk(word, font);
            float labH = CornerLabelHeight(font);
            float gap = Mathf.Max(3f, font * 0.18f);
            float y = button.yMax + gap;
            float x = button.center.x - ink * 0.5f;
            if (x < 1f) x = 1f;
            if (screenW > 2f && x + ink > screenW - 1f) x = Mathf.Max(1f, screenW - 1f - ink);
            return new Rect(x, y, ink, labH);
        }

        // Plate plus the caption under it, so a tap on the word still hits the button.
        public static Rect CornerHit(Rect button, float screenW, float screenH, string word)
        {
            if (button.width < 2f) return button;
            var cap = CornerLabelRect(button, word, screenW, screenH);
            float x0 = Mathf.Min(button.xMin, cap.xMin);
            float y0 = Mathf.Min(button.yMin, cap.yMin);
            float x1 = Mathf.Max(button.xMax, cap.xMax);
            float y1 = Mathf.Max(button.yMax, cap.yMax);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static Rect SpriteBox(Rect button, float texW, float texH, float scale)
        {
            float w = texW * scale;
            float h = texH * scale;
            return new Rect(button.center.x - w * 0.5f, button.center.y - h * 0.5f, w, h);
        }

        // What ScaleToFit drew at 28b6afaf: the texture fitted inside the seat.
        public static Rect RestartIconAt28(Rect button)
        {
            if (button.width < 2f) return button;
            float scale = Mathf.Min(button.width / RestartArtW, button.height / RestartArtH);
            return SpriteBox(button, RestartArtW, RestartArtH, scale);
        }

        // Padded fit-inside so the full swirl, arrowhead included, sits on the gold tile.
        // The old cover * 1.08 draw overflowed the seat and was clipped by GUI.BeginGroup.
        public static Rect RestartIcon(Rect button)
        {
            if (button.width < 2f) return button;
            float inner = Mathf.Min(button.width, button.height) * RestartGlyphFrac;
            float scale = Mathf.Min(inner / RestartArtW, inner / RestartArtH);
            return SpriteBox(button, RestartArtW, RestartArtH, scale);
        }

        public static bool IconFitsSeat(Rect icon, Rect button, float slop = 0.05f)
        {
            if (icon.width < 2f || icon.height < 2f || button.width < 2f) return false;
            return icon.xMin >= button.xMin - slop
                && icon.yMin >= button.yMin - slop
                && icon.xMax <= button.xMax + slop
                && icon.yMax <= button.yMax + slop;
        }

        // 28b6afaf had no house. The only mark on the plate was the word.
        public static Rect HomeIconAt28(Rect button)
        {
            float side = HomeWordPx(button.height);
            return new Rect(button.center.x - side * 0.5f, button.center.y - side * 0.5f, side, side);
        }

        // House fills the gold tile. The word sits under the tile, not on it.
        public static void HomeMark(Rect button, float screenW, float screenH, out Rect icon, out Rect word)
        {
            word = CornerLabelRect(button, "Home", screenW, screenH);
            if (button.width < 2f)
            {
                icon = button;
                return;
            }
            float side = Mathf.Min(button.width, button.height) * HomeGlyphFrac;
            icon = new Rect(button.center.x - side * 0.5f, button.center.y - side * 0.5f, side, side);
        }

        public static Rect RestartWordRect(Rect button, float screenW, float screenH)
        {
            return CornerLabelRect(button, "Restart", screenW, screenH);
        }

        // How far (world Y) to lower feeders and the top branches so they clear the corner
        // buttons and the caption under Restart (the longer word).
        public static void ContentDrop(float w, float h, float safeTopNorm, out float feederDrop, out float branchDrop)
        {
            feederDrop = 0f;
            branchDrop = 0f;
            if (w < 2f || h < 2f) return;
            if (safeTopNorm < 0f) safeTopNorm = 0f;
            if (safeTopNorm > 0.45f) safeTopNorm = 0.45f;
            float safeTop = safeTopNorm * h;
            var safe = new Rect(0f, 0f, w, Mathf.Max(2f, h - safeTop));
            Garden(w, h, safe, out _, out _, out _, out var restart, out _);
            var caption = CornerLabelRect(restart, "Restart", w, h);
            float clearY = Mathf.Max(restart.yMax + 8f, caption.yMax + 6f);
            float world = GuiYToWorld(w, h, clearY);
            float tall = TallFor(w, h);
            float crown = WorldBuilder.FeederYNatural(tall, safeTopNorm) + WorldBuilder.FeederCrown;
            if (crown > world) feederDrop = crown - world;
            float reach = WorldBuilder.RowY0Base(tall) + BranchReachWorld;
            if (reach > world) branchDrop = reach - world;
            // Gift limbs stay put. The row drop stops before the lowest wood covers them.
            float low = WorldBuilder.RowY0Base(tall) - (WorldBuilder.Rows - 1) * WorldBuilder.RowGapFor(tall);
            float room = (low + BranchHit.MainY0) - (WorldBuilder.GiftY + BranchHit.GiftY1) - 0.02f;
            if (room < 0f) room = 0f;
            if (branchDrop > room) branchDrop = room;
        }

        public static float GuiYToWorld(float w, float h, float guiY)
        {
            float win = w / Mathf.Max(1f, h);
            float want = DeviceFit.PlayAspect(win);
            float py = 0f, ph = h;
            if (Mathf.Abs(win - want) >= 0.03f && win <= want)
            {
                ph = h * win / want;
                py = (h - ph) * 0.5f;
            }
            return WorldBuilder.CamRestY - (guiY - py - ph * 0.5f) * WorldBuilder.CamOrtho / (ph * 0.5f);
        }

        // Narrower than a phone (9:16). iPad 820 and its pillar column are not this.
        public static bool TallPhone(float w, float h)
        {
            if (h < 1f) return false;
            return w / h < DeviceFit.PhoneAspect - 0.02f;
        }

        // Top-left home, the same size and top inset as restart.
        // screenH 0 uses the live phone height. The gear owns that corner, so
        // Home steps to the right of the gear hit when the two would overlap.
        public static Rect TopBarHome(Rect restart, float screenW, Rect safe)
        {
            float h = PhoneArea.H > 2f ? PhoneArea.H : 0f;
            return TopBarHome(restart, screenW, safe, h);
        }

        public static Rect TopBarHome(Rect restart, float screenW, Rect safe, float screenH)
        {
            if (restart.width < 2f) return default;
            if (safe.width < 2f) safe = new Rect(0f, 0f, screenW, restart.yMax);
            float h = screenH > 2f ? screenH : (PhoneArea.H > 2f ? PhoneArea.H : screenW * DeviceFit.PhoneAspect);
            float pad = HiveEdgePad(DeviceFit.Ui(screenW, h));
            float left = safe.xMin + pad;
            if (left < 0f) left = 0f;
            return new Rect(left, restart.y, restart.width, restart.height);
        }

        static void GardenCore(float screenW, float screenH, Rect safe,
            out float scale, out float top, out float bot, out Rect restart, out Rect hive)
        {
            scale = DeviceFit.Ui(screenW, screenH);
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, screenW, screenH);
            float safeTop = PhoneArea.GuiTopInset(screenH, safe);
            float safeBot = safe.yMin;
            if (safeTop < 0f) safeTop = 0f;
            if (safeBot < 0f) safeBot = 0f;
            top = 72f * scale + safeTop;
            float size = SizeRef * scale;
            float inset = InsetRef * scale;
            float margin = BottomMargin(scale, DeviceFit.TestWindow ?? (Application.isBatchMode ? DeviceFit.PhoneAspect : DeviceFit.WindowAspect(screenW, screenH)));
            // Whole icon inside the safe glass: bottom inset, then this margin.
            float y = screenH - safeBot - margin - size;
            if (y < safeTop) y = safeTop;
            if (y < 0f) y = 0f;
            bot = screenH - y;
            float left = safe.xMin + inset;
            float right = RightEdge(screenW, safe, scale) - size;
            float hiveY = y;
            float hiveSize = size;
            if (left < 0f) left = 0f;
            if (right < 0f) right = 0f;
            // b105 (Brandon): the corner buttons must never sit on the bottom ad (gift) branch or its
            // arrow sign. This is the base layout for every window, not a tablet path: phones and the
            // ~0.56-aspect iPad compat window put the 72-ref-px margin right on the ad row.
            // Leaves the lesson banner (centred on this rect, seated above the bottom safe edge) room to cover it.
            float room = screenH - safeBot - (14f * scale + 8f);
            float adTop, adBot;
            AdRowBand(screenW, screenH, out var signL, out var signR, out var branchL, out var branchR, out adTop, out adBot);
            float pad = 4f * scale;
            bool hits = Hits(restart0(left, y, size, pad), signL, signR, branchL, branchR)
                || Hits(restart0(right, y, size, pad), signL, signR, branchL, branchR);
            if (hits)
            {
                float below = adBot + 6f * scale;
                // Packed gifts can sit below the authored ad seat. Allow for
                // the lesson banner centred on the hive row, within safe bounds.
                if (TallPhone(screenW, screenH))
                {
                    float band = screenH * (1f - GardenFit.HudFraction);
                    below = Mathf.Max(below, Mathf.Min(band + 12f * scale, room - size));
                }
                float avail = room - below;
                if (avail >= size * 0.6f)
                {
                    y = below;
                    size = Mathf.Min(size, avail);
                    hiveY = y;
                    hiveSize = size;
                }
                else
                {
                    // Sitting above the sign lands on a bird limb once the bottom inset
                    // has used up the ground band. Stay under the gift wood instead.
                    float aboveY = Mathf.Max(0f, adTop - 6f * scale - size * 0.28f - size);
                    var above = new Rect(right, aboveY, size, size);
                    if (!OverlapsBirdRow(above, screenW, screenH))
                    {
                        y = aboveY;
                        hiveY = y;
                        hiveSize = size;
                    }
                    else
                    {
                        float gap = Mathf.Clamp(6f * scale, 10f, 12f);
                        float yb = adBot + gap;
                        float limit = screenH - Mathf.Max(0f, safe.yMin);
                        float fit = limit - yb;
                        if (fit < hiveSize)
                        {
                            if (fit < 8f) fit = 8f;
                            hiveSize = fit;
                        }
                        hiveY = yb;
                    }
                }
                bot = screenH - y;
            }
            float hiveW = hiveY == y ? size : hiveSize;
            right = RightEdge(screenW, safe, scale) - hiveW;
            if (right < 0f) right = 0f;
            restart = new Rect(left, y, size, size);
            hive = new Rect(right, hiveY, hiveW, hiveW);
        }

        static Rect restart0(float x, float y, float size, float pad)
            => new Rect(x - pad, y - pad, size + pad * 2f, size + pad * 2f);

        // How far a perched bird's crown sits above its branch pivot.
        public static float BirdAbovePivot(bool gift)
        {
            var ys = gift ? WorldBuilder.SeatYGift : WorldBuilder.SeatYMain;
            float y = ys[0];
            for (int i = 1; i < ys.Length; i++)
                if (ys[i] > y) y = ys[i];
            float half = (1024f / 280f) * BranchView.BirdScale.y * 0.5f;
            return y + BranchView.RestLift + half;
        }

        public const int GardenArtMax = 28;

        static float SafeTopNormOf(float h, Rect safe)
        {
            if (safe.height < 2f || h < 2f) return 0f;
            float n = Mathf.Max(0f, h - safe.yMax) / h;
            if (n > 0.40f) n = 0f;
            return n;
        }

        // Every play row (wood plus perched birds), both gift limbs, both watch-ad
        // signs, and the hive. GUI y grows downward. The caller owns dst.
        public static int CopyGardenArt(float w, float h, Rect safe, Rect[] dst)
            => CopyGardenArt(w, h, safe, dst, true);

        public static int CopyGardenArt(float w, float h, Rect safe, Rect[] dst, bool includeHive)
        {
            if (dst == null || dst.Length < 1 || w < 8f || h < 8f) return 0;
            int n = 0;
            float safeTop = SafeTopNormOf(h, safe);
            float tall = TallFor(w, h);
            float y0 = WorldBuilder.RowY0For(tall, w, h, safeTop);
            float win = w / Mathf.Max(1f, h);
            float want = DeviceFit.PlayAspect(win);
            float limb = WorldBuilder.ColumnXFor(want);
            float fy = WorldBuilder.FeederYFor(tall, safeTop, w, h);
            GardenFit.FitRows(tall, WorldBuilder.Rows + 1, WorldBuilder.FeederShelfFor(fy),
                GardenFit.HudFloor(null, w, h, safe), ref y0, out float gap);
            float crown = BirdAbovePivot(false);
            for (int row = 0; row < WorldBuilder.Rows; row++)
            {
                float wy = y0 - row * gap;
                if (n >= dst.Length) return n;
                dst[n++] = GuiBox(w, h, -limb + BranchHit.MainX0, wy + crown, -limb + BranchHit.MainX1, wy + BranchHit.MainY0);
                if (n >= dst.Length) return n;
                dst[n++] = GuiBox(w, h, limb - BranchHit.MainX1, wy + crown, limb - BranchHit.MainX0, wy + BranchHit.MainY0);
            }
            float gy = y0 - WorldBuilder.Rows * gap;
            float giftCrown = BirdAbovePivot(true);
            if (n < dst.Length)
                dst[n++] = GuiBox(w, h, -limb + BranchHit.GiftX0, gy + giftCrown, -limb + BranchHit.GiftX1, gy + BranchHit.GiftY0);
            if (n < dst.Length)
                dst[n++] = GuiBox(w, h, limb - BranchHit.GiftX1, gy + giftCrown, limb - BranchHit.GiftX0, gy + BranchHit.GiftY0);
            GiftSigns(w, h, limb, gy, out var signL, out var signR);
            if (n < dst.Length) dst[n++] = signL;
            if (n < dst.Length) dst[n++] = signR;
            Garden(w, h, safe, out _, out _, out _, out var restart, out var hive);
            if (includeHive && hive.width > 2f && hive.height > 2f && n < dst.Length) dst[n++] = hive;
            if (restart.width > 2f && n < dst.Length) dst[n++] = restart;
            var home = TopBarHome(restart, w, safe, h);
            if (home.width > 2f && n < dst.Length) dst[n++] = home;
            if (n < dst.Length)
                dst[n++] = GuiBox(w, h, -FeederRightWorld, fy + WorldBuilder.FeederCrown, FeederRightWorld, fy - 1.6f);
            return n;
        }

        // top is the highest art edge (smallest GUI y). bottom is the lowest
        // (largest GUI y). feederBottom is the tray under the bulbs.
        public static void GardenArtSpan(float w, float h, Rect safe, out float top, out float bottom, out float feederBottom)
        {
            top = h;
            bottom = 0f;
            feederBottom = 0f;
            var buf = new Rect[GardenArtMax];
            int n = CopyGardenArt(w, h, safe, buf, false);
            for (int i = 0; i < n; i++)
            {
                if (buf[i].width < 2f || buf[i].height < 2f) continue;
                if (buf[i].yMin < top) top = buf[i].yMin;
                if (buf[i].yMax > bottom) bottom = buf[i].yMax;
            }
            if (n < 1) { top = 0f; bottom = h; }
            float safeTop = SafeTopNormOf(h, safe);
            float fy = WorldBuilder.FeederYFor(TallFor(w, h), safeTop, w, h) - 1.48f;
            feederBottom = WorldToGui(w, h, 0f, fy).y;
        }

        // True when a GUI rect meets a bird-row limb (not the gift wood). Positions come
        // from the same world-to-GUI map as the branches, so a safe-area lift is visible.
        public static bool OverlapsBirdRow(Rect gui, float w, float h)
        {
            float tall = TallFor(w, h);
            // Base row, not RowY0For: that calls ContentDrop, which calls Garden again.
            float y0 = WorldBuilder.RowY0Base(tall);
            float win = w / Mathf.Max(1f, h);
            float limb = WorldBuilder.ColumnXFor(DeviceFit.PlayAspect(win));
            float gap = WorldBuilder.RowGapFor(tall);
            for (int row = 0; row < WorldBuilder.Rows; row++)
            {
                float wy = y0 - row * gap;
                if (gui.Overlaps(LimbGui(w, h, limb, wy)) || gui.Overlaps(LimbGui(w, h, -limb, wy)))
                    return true;
            }
            return false;
        }

        static Rect LimbGui(float w, float h, float limbX, float wy)
        {
            return GuiBox(w, h,
                limbX + BranchHit.MainX0, wy + BranchHit.MainY1,
                limbX + BranchHit.MainX1, wy + BranchHit.MainY0);
        }

        static bool Hits(Rect r, Rect a, Rect b, Rect c, Rect d)
            => r.Overlaps(a) || r.Overlaps(b) || r.Overlaps(c) || r.Overlaps(d);

        // Where the play camera puts world (wx, wy) in GUI space (y down), for a window of this size.
        // Mirrors WorldBuilder.MakeCamera + PortraitLock.Apply: the 9:16 play rect is letter/pillar-boxed.
        public static Vector2 WorldToGui(float screenW, float screenH, float wx, float wy)
        {
            float win = screenW / Mathf.Max(1f, screenH);
            float want = DeviceFit.PlayAspect(win);
            float px = 0f, py = 0f, pw = screenW, ph = screenH;
            if (Mathf.Abs(win - want) >= 0.03f)
            {
                if (win > want) { pw = screenW * want / win; px = (screenW - pw) * 0.5f; }
                else { ph = screenH * win / want; py = (screenH - ph) * 0.5f; }
            }
            float sx = px + pw * 0.5f + wx / (WorldBuilder.CamOrtho * want) * (pw * 0.5f);
            float sy = py + ph * 0.5f - (wy - WorldBuilder.CamRestY) / WorldBuilder.CamOrtho * (ph * 0.5f);
            return new Vector2(sx, sy);
        }

        static Rect GuiBox(float w, float h, float x0, float y0, float x1, float y1)
        {
            var a = WorldToGui(w, h, x0, y0);
            var b = WorldToGui(w, h, x1, y1);
            float xa = Mathf.Min(a.x, b.x), xb = Mathf.Max(a.x, b.x);
            float ya = Mathf.Min(a.y, b.y), yb = Mathf.Max(a.y, b.y);
            return new Rect(xa, ya, xb - xa, yb - ya);
        }

        // 1126x530 at 200 PPU, scale 0.26. Include the sign's tilt and idle bob.
        static void GiftSigns(float w, float h, float edge, float gy, out Rect left, out Rect right)
        {
            float x = edge - WorldBuilder.GiftSignIn;
            float y = gy + WorldBuilder.GiftSignUp;
            const float dx = 0.85f, dy = 0.50f;
            left = GuiBox(w, h, -x - dx, y + dy, -x + dx, y - dy);
            right = GuiBox(w, h, x - dx, y + dy, x + dx, y - dy);
        }

        // Static ad seat used to position the HUD before fitting a particular board.
        public static void AdRowBand(float w, float h, out Rect signL, out Rect signR, out Rect branchL, out Rect branchR,
            out float top, out float bottom)
        {
            float win = w / Mathf.Max(1f, h);
            float want = DeviceFit.PlayAspect(win);
            float woodHalf = WorldBuilder.WoodHalfOf(WorldBuilder.WoodScaleX);
            float edge = WorldBuilder.ColumnXFor(want);
            float gy = WorldBuilder.GiftY;
            GiftSigns(w, h, edge, gy, out signL, out signR);
            branchL = GuiBox(w, h, -edge - woodHalf, gy + 0.87f, -edge + woodHalf, gy - 0.95f);
            branchR = GuiBox(w, h, edge - woodHalf, gy + 0.87f, edge + woodHalf, gy - 0.95f);
            top = Mathf.Min(Mathf.Min(signL.yMin, signR.yMin), Mathf.Min(branchL.yMin, branchR.yMin));
            bottom = Mathf.Max(Mathf.Max(signL.yMax, signR.yMax), Mathf.Max(branchL.yMax, branchR.yMax));
        }

        // Same T*R the garden OnGUI matrix applies: rotate around the screen
        // center, then translate by the shake offset.
        public static Vector2 ShakePoint(Vector2 p, Vector2 offset, float twistDeg, Vector2 pivot)
        {
            var v = p - pivot;
            float rad = twistDeg * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(
                pivot.x + v.x * c - v.y * s,
                pivot.y + v.x * s + v.y * c) + offset;
        }

        public static Rect Shake(Rect r, Vector2 offset)
        {
            return new Rect(r.x + offset.x, r.y + offset.y, r.width, r.height);
        }

        public static Rect Shake(Rect r, Vector2 offset, float twistDeg, Vector2 pivot)
        {
            if (Mathf.Abs(twistDeg) < 0.001f) return Shake(r, offset);
            Vector2 a = ShakePoint(new Vector2(r.xMin, r.yMin), offset, twistDeg, pivot);
            Vector2 b = ShakePoint(new Vector2(r.xMax, r.yMin), offset, twistDeg, pivot);
            Vector2 c = ShakePoint(new Vector2(r.xMin, r.yMax), offset, twistDeg, pivot);
            Vector2 d = ShakePoint(new Vector2(r.xMax, r.yMax), offset, twistDeg, pivot);
            float x0 = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x));
            float y0 = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));
            float x1 = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x));
            float y1 = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            return new Rect(x0, y0, Mathf.Max(1f, x1 - x0), Mathf.Max(1f, y1 - y0));
        }
    }
}
