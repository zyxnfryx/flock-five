using UnityEngine;

namespace FlockFive
{
    public partial class FlockFiveApp
    {
        // b125 (Brandon, build 124 live iPhone): "Tap a card to hold it, then tap Draw." covered the
        // lower half of the dealt fan: "This is now hidden and unplayable." The phone band seated
        // the hold line from PokerHandRow (the flat row model), but a dealt hand paints as the fan
        // just above DEAL, and a held card slides up to the row. These are the painted bounds.

        // Every pixel a dealt hand can paint on the hold step: the five fan cards at their roll,
        // with the sway, the hover puff, and the end-card corners; and the row a held card slides
        // to, with its kept-mark leaf. GUI space (y down).
        public static Rect PokerHoldPaint(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var row = PokerTableRow(w, h, safe);
            if (row.width < 2f) return default;
            int n = BirdPoker.HandSize;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            void Add(float x, float y)
            {
                if (x < xMin) xMin = x;
                if (x > xMax) xMax = x;
                if (y < yMin) yMin = y;
                if (y > yMax) yMax = y;
            }
            // Sway: bob and drift ride a share of the row card height; the turn about the wrist
            // moves a card by up to its distance from the wrist (under two fan cards) times the turn.
            float sway = (PokerSwayBobY + PokerSwayBobY2) * row.height;
            float drift = PokerSwayDriftX * row.height;
            float turnRad = (PokerSwayTurnDeg + PokerSwayTurnDeg2) * Mathf.Deg2Rad;
            float mag = Mathf.Lerp(6f, 16f, (n - 1) / 4f) + PokerSwayTurnDeg + PokerSwayTurnDeg2;
            for (int i = 0; i < n; i++)
            {
                var r = PokerFanRestFor(w, h, safe, i, n, row, 0f);
                float t = n <= 1 ? 0.5f : i / (float)(n - 1);
                float roll = Mathf.Lerp(-mag, mag, t);
                float turn = turnRad * r.height * 2f;
                // Hover puff: 1.12 about the center x, top raised 18 px a 180 px card.
                float puffW = r.width * 1.12f, puffH = r.height * 1.12f;
                var puff = new Rect(r.center.x - puffW * 0.5f, r.y - 18f * Mathf.Max(1f, r.height / 180f), puffW, puffH);
                var piv = new Vector2(r.center.x, r.yMax);
                float rad = roll * Mathf.Deg2Rad, c = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                for (int k = 0; k < 4; k++)
                {
                    float x = (k & 1) == 0 ? puff.xMin : puff.xMax;
                    float y = (k & 2) == 0 ? puff.yMin : puff.yMax;
                    float dx = x - piv.x, dy = y - piv.y;
                    float rx = piv.x + dx * c - dy * sn;
                    float ry = piv.y + dx * sn + dy * c;
                    Add(rx - drift - turn, ry - sway - turn);
                    Add(rx + drift + turn, ry + sway + turn);
                }
            }
            // A held card: the row seat, the hold lift above it, and the kept-mark leaf.
            float lift = Mathf.Max(row.height * 0.14f, 14f * s) + 2f * s;
            float leaf = row.width / n * 0.38f * 1.55f * 0.42f;
            Add(row.xMin, row.yMin - Mathf.Max(lift, leaf));
            Add(row.xMax, row.yMax);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        // Where the FLOCK FIVE POKER wordmark stops painting. DrawSplashWord extrudes each letter
        // 11 layers of 1.25 s (scaled by the word's fit, at most 1) down and right of the face, so
        // the navy block runs about 13.75 s past the POKER face bottom (chrome.Below), farther than
        // the halo rect (Below + 6 s). The 1206x2622 stills with the iPhone insets showed that
        // block touching the top of the hold tip.
        public static float PokerLogoInkBottom(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            return Mathf.Max(chrome.Halo.yMax, chrome.Below + 11f * 1.25f * s);
        }

        // The lowest a poker plate's top may start: under the logo halo, PAY TABLE, and the trophy.
        public static float PokerHoldTop(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            float top = Mathf.Max(chrome.Below, PokerLogoInkBottom(w, h, safe));
            if (chrome.PayTab.width > 2f)
            {
                top = Mathf.Max(top, chrome.PayTab.yMax);
                var chip = PokerFivesIconBox(chrome.PayTab, s, w);
                if (chip.height > 2f) top = Mathf.Max(top, chip.yMax);
            }
            return top + PokerCapClearGap * s;
        }

        // Under the logo halo, the wordmark, and PAY TABLE (and under Back / the coin row).
        // The trophy is not in this floor: Brandon, 2026-12-03, the hold tip may overlap the
        // achievements icon on the right so it can be the full width of the screen, a little
        // lower than the side seat.
        public static float PokerHoldPayTop(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            float gap = PokerHoldGap * s;
            var chrome = LayoutPokerChrome(w, h, safe, s);
            float top = Mathf.Max(PokerHoldCeil(w, h, safe), Mathf.Max(PokerLogoInkBottom(w, h, safe), chrome.Title.yMax) + gap);
            if (chrome.PayTab.width > 2f && chrome.PayTab.yMax + gap > top)
                top = chrome.PayTab.yMax + gap;
            return top;
        }

        // The hold plate. Brandon, 2026-11-29: off the logo, the cards, BET/DEAL/DRAW, the rails
        // and the coins. Brandon, 2026-12-03: it may sit a little lower, overlap the achievements
        // trophy on the right, and use the full width of the screen. The lane is under PAY TABLE
        // and the logo, above the painted fan and held row, at the phone band's width (or the
        // iPad class width). The 3-row band is used when it fits; otherwise the plate fills that
        // lane and PokerHoldCap walks the text down until the line fits. A short phone (375x667)
        // still falls back under the fan, left of DRAW, if the lane cannot hold the line at 18 pt.
        // Brandon, 2026-12-04: on iPhone the plate may cover PAY TABLE when the lane under it is
        // too short (see below); the side and low seats are the fallbacks after that.
        public static Rect PokerHoldSeat(float w, float h, Rect safe, Rect plate)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            // Native phones first lay this out in points and scale it. That point seat may
            // already be the narrow side or low plate. This reseat is against the painted
            // page at this size, so the upper lane uses the phone band's full width.
            if (TipPill.PhoneField(w, h))
            {
                int pk = TipPill.PointScale(w, h);
                float inset = TipPill.PhoneSideInset * pk;
                float bw = w - inset * 2f;
                if (bw < 48f)
                {
                    inset = Mathf.Max(0f, (w - 48f) * 0.5f);
                    bw = w - inset * 2f;
                }
                plate = new Rect(inset, plate.y, bw, TipPill.PhoneBandHeight(h / (float)pk) * pk);
            }
            float s = DeviceFit.Ui(w, h);
            float gap = PokerHoldGap * s;
            var paint = PokerHoldPaint(w, h, safe);
            float bottom = paint.height > 2f ? paint.yMin - gap : plate.yMax;
            float top = PokerHoldPayTop(w, h, safe);
            if (bottom - top >= plate.height)
                return new Rect(plate.x, top + (bottom - top - plate.height) * 0.5f, plate.width, plate.height);
            var wide = new Rect(plate.x, top, plate.width, Mathf.Max(1f, bottom - top));
            int k = TipPill.PointScale(w, h);
            if (PokerHoldCapFor(w, h, safe, wide) >= PokerHoldReadableCap * k)
                return TipPill.Snap(wide);
            // Point phones (402, 360, 412): the lane under PAY TABLE is only about 40 px,
            // too short for 18 pt.
            // Brandon, 2026-12-04 (t466): on iPhone the hold tip may cover PAY TABLE ("it occurs
            // after the cards are dealt, but before the cards are kept"). When the lane under PAY
            // TABLE cannot hold the line at 18 pt (the 1206x2622 safe-area insets, the point
            // phones), the full-width plate takes the lane under the wordmark ink instead, over
            // PAY TABLE and the trophy, above the painted cards. The tip paints in front of both.
            // iPad keeps PAY TABLE in the floor.
            if (TipPill.PhoneField(w, h))
            {
                float over = PokerHoldOverPayTop(w, h, safe);
                if (bottom - over >= plate.height)
                    return TipPill.Snap(new Rect(plate.x, over + (bottom - over - plate.height) * 0.5f, plate.width, plate.height));
                var overPay = new Rect(plate.x, over, plate.width, Mathf.Max(1f, bottom - over));
                if (PokerHoldCapFor(w, h, safe, overPay) >= PokerHoldReadableCap * k)
                    return TipPill.Snap(overPay);
            }
            var side = Fit(PokerHoldSide(w, h, safe), plate);
            if (PokerHoldCapFor(w, h, safe, side) >= PokerHoldReadableCap * k)
                return side;
            var low = Fit(PokerHoldLow(w, h, safe), plate);
            return PokerHoldCapFor(w, h, safe, low) > PokerHoldCapFor(w, h, safe, side) ? low : side;
        }

        // A space, cut to the band's left edge and at most the band's height, centered in it.
        static Rect Fit(Rect space, Rect plate)
        {
            float left = Mathf.Max(space.x, plate.x);
            float ph = Mathf.Min(plate.height, space.height);
            return new Rect(left, space.y + (space.height - ph) * 0.5f, Mathf.Max(8f, space.xMax - left), ph);
        }

        // Under the painted fan, left of DRAW, above the bottom safe inset.
        public static Rect PokerHoldLow(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            float gap = PokerHoldGap * s;
            var paint = PokerHoldPaint(w, h, safe);
            var draw = PokerDealRect(w, h, safe);
            float top = paint.yMax + gap;
            float bottom = h - TipPill.SafeBottom(h, safe) - gap;
            float right = (draw.width > 2f ? draw.xMin : w) - gap;
            return new Rect(0f, top, Mathf.Max(8f, right), Mathf.Max(1f, bottom - top));
        }

        // True when a plate of this height fits under PAY TABLE and the logo, above the cards.
        // The trophy may be overlapped (Brandon, 2026-12-03).
        public static bool PokerHoldBandFits(float w, float h, Rect safe, float plateH)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var paint = PokerHoldPaint(w, h, safe);
            if (paint.height <= 2f) return true;
            return paint.yMin - PokerHoldGap * s - PokerHoldPayTop(w, h, safe) >= plateH;
        }

        // Under the wordmark ink and the title (and Back / coins), with PAY TABLE not in the floor.
        // The iPhone hold plate may start here (Brandon 2026-12-04, t466).
        public static float PokerHoldOverPayTop(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            float gap = PokerHoldGap * s;
            var chrome = LayoutPokerChrome(w, h, safe, s);
            return Mathf.Max(PokerHoldCeil(w, h, safe), Mathf.Max(PokerLogoInkBottom(w, h, safe), chrome.Title.yMax) + gap);
        }

        // Under the logo halo (and Back / coins), left of PAY TABLE and the trophy, above the
        // painted fan and held row. Seat trims it to the band's left edge.
        public static Rect PokerHoldSide(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            float gap = PokerHoldGap * s;
            var chrome = LayoutPokerChrome(w, h, safe, s);
            var paint = PokerHoldPaint(w, h, safe);
            float top = PokerHoldOverPayTop(w, h, safe);
            float bottom = paint.height > 2f ? paint.yMin - gap : top;
            float right = chrome.PayTab.width > 2f ? chrome.PayTab.xMin : w;
            var trophy = PokerFivesIconBox(chrome.PayTab, s, w);
            if (trophy.width > 2f && trophy.xMin < right) right = trophy.xMin;
            right -= gap;
            return new Rect(0f, top, Mathf.Max(8f, right), Mathf.Max(1f, bottom - top));
        }

        // Text size for the hold line: the class cap, walked down until the line (wrapped at
        // the plate's text width) fits the plate. Field pixels.
        public static int PokerHoldCap(float w, float h, Rect safe)
            => PokerHoldCapFor(w, h, safe, TipPill.Snap(TipFrame(w, h, safe, "poker.hold")));

        // Text box inside the hold plate, in field pixels. When the plate overlaps the
        // trophy the words stop short of it (the plate may still cover the icon).
        public static float PokerHoldInner(float w, float h, Rect safe, Rect plate)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float pad = TipTextPad(w, h, safe, "poker.hold");
            float left = plate.x + pad;
            float right = plate.xMax - pad;
            // The tip paints in front of the achievements chip, so its words may cross the trophy
            // (Brandon 2026-12-03); nothing clips the text box any more.
            float inner = right - left;
            if (inner < 48f) inner = 48f;
            return inner;
        }

        public static int PokerHoldCapFor(float w, float h, Rect safe, Rect plate)
        {
            int k = TipPill.PointScale(w, h);
            float ptH = h / k;
            int cap = TipPill.Cap(ptH);
            float inner = PokerHoldInner(w, h, safe, plate) / k;
            float hp = plate.height / k;
            while (cap > 12 && PokerHoldTextH(inner, cap) > hp - 6f)
                cap--;
            return cap * k;
        }

        // Rows (greedy by words, TipPill glyph widths, which run wider than the drawn face)
        // times the row pitch, plus the text pad. Points.
        public static float PokerHoldTextH(float inner, int cap)
            => TipPill.TextPad(cap) * 2f + cap * 1.25f * PokerHoldRows(inner, cap);

        // Two rows read best as "Tap a card to hold it," / "then tap Draw." (Brandon's wrap). The
        // greedy wrap puts "then" on row one when the plate is wide, so break after the comma
        // whenever the first phrase fits the column.
        public static string PokerHoldBreak(GUIStyle st, string text, string shown, int px, float colW)
        {
            const string first = "Tap a card to hold it,";
            if (text != PokerHoldLine || TipPill.CountLines(shown) != 2) return shown;
            if (CaptionLayout.LineWidth(st, first, px) > colW) return shown;
            return first + "\n" + text.Substring(first.Length + 1);
        }

        public static int PokerHoldRows(float inner, int cap)
        {
            var words = PokerHoldLine.Split(' ');
            int rows = 1;
            float cur = 0f, space = TipPill.GlyphEm(' ') * cap;
            foreach (var wd in words)
            {
                float ww = TipPill.TextWidth(wd, cap);
                float add = cur <= 0f ? ww : cur + space + ww;
                if (add > inner && cur > 0f) { rows++; cur = ww; }
                else cur = add;
            }
            return rows;
        }

        public const int PokerHoldReadableCap = 18; // StandardCaptionBox's lesson floor (lo)

        // Under the Back medal and the coin row (glow included).
        public static float PokerHoldCeil(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            float glow = BackMedalGlowPad(chrome.Back.height);
            float top = chrome.Back.yMax + glow;
            if (chrome.Coins.yMax > top) top = chrome.Coins.yMax;
            return top + PokerHoldGap * s;
        }

        public const float PokerHoldGap = 4f;

        // Brandon, 2026-12-04: on iPhone the hold tip covers PAY TABLE and the achievements trophy
        // it overlaps, so no gold corner or trophy rim shows past the plate's right edge. The band
        // keeps its seat, height, and text column; the painted plate spans the screen width, the
        // same on both sides so the words stay centered. When it covers PAY TABLE (a square button
        // 6 px from the edge), the plate runs flush to both screen edges with square ends, because
        // a rounded corner would leave PAY TABLE's top corner showing. Over the trophy alone the
        // rounded corners cover the round icon. iPad and plates that touch neither are unchanged.
        public static Rect PokerHoldCover(float w, float h, Rect safe, Rect band, out bool flush)
        {
            flush = false;
            if (band.width < 2f || band.height < 2f || !TipPill.PhoneField(w, h)) return band;
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            var trophy = PokerFivesIconBox(chrome.PayTab, s, w);
            bool onPay = chrome.PayTab.width > 2f && band.Overlaps(chrome.PayTab);
            bool onTrophy = trophy.width > 2f && band.Overlaps(trophy);
            float right = band.xMax;
            if (onPay && chrome.PayTab.xMax > right) right = chrome.PayTab.xMax;
            if (onTrophy && trophy.xMax > right) right = trophy.xMax;
            if (right <= band.xMax + 0.5f) return band;
            flush = onPay;
            return new Rect(0f, band.y, w, band.height);
        }

        // The part of a control the hold plate does not cover, cut along y. A control the plate
        // covers top to bottom returns an empty rect, so a tap on the tip does not reach it.
        public static Rect PokerHoldUncovered(Rect hit, Rect plate)
        {
            if (hit.width < 2f || hit.height < 2f || plate.width < 2f || plate.height < 2f) return hit;
            if (!hit.Overlaps(plate)) return hit;
            if (plate.xMin > hit.xMin + 0.5f || plate.xMax < hit.xMax - 0.5f) return hit;
            float above = Mathf.Max(0f, plate.yMin - hit.yMin);
            float below = Mathf.Max(0f, hit.yMax - plate.yMax);
            if (above < 1f && below < 1f) return default;
            if (above >= below) return new Rect(hit.x, hit.y, hit.width, above);
            return new Rect(hit.x, plate.yMax, hit.width, below);
        }
    }
}
