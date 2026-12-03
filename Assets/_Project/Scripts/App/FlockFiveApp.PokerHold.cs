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

        // The lowest a poker plate's top may start: under the logo halo, PAY TABLE, and the trophy.
        public static float PokerHoldTop(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            float top = Mathf.Max(chrome.Below, chrome.Halo.yMax);
            if (chrome.PayTab.width > 2f)
            {
                top = Mathf.Max(top, chrome.PayTab.yMax);
                var chip = PokerFivesIconBox(chrome.PayTab, s, w);
                if (chip.height > 2f) top = Mathf.Max(top, chip.yMax);
            }
            return top + PokerCapClearGap * s;
        }

        // The hold plate. Brandon, 2026-11-29: the phone band may not cover the logo, the cards,
        // BET/DEAL/DRAW, the rail icons or the coins. Round 2 seated it under Back and the coins,
        // over the FLOCK FIVE POKER logo and PAY TABLE; it now seats in the open space between the
        // logo / PAY TABLE / trophy cluster (PokerHoldTop) and the painted fan (PokerHoldPaint),
        // centered there. If the full 3-row band does not fit that gap, the plate drops to the
        // two-row class plate (the line wraps to two rows at full width, same text cap), and only
        // if even that does not fit does it shrink to the gap.
        public static Rect PokerHoldSeat(float w, float h, Rect safe, Rect plate)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            float top = PokerHoldTop(w, h, safe);
            var paint = PokerHoldPaint(w, h, safe);
            float bottom = paint.height > 2f ? paint.yMin - PokerHoldGap * s : plate.yMax;
            float room = bottom - top;
            float ph = plate.height;
            if (room < ph)
            {
                float small = PokerHoldSmallHeight(w, h);
                ph = room >= small ? small : Mathf.Max(room, 1f);
            }
            float y = top + Mathf.Max(0f, room - ph) * 0.5f;
            return new Rect(plate.x, y, plate.width, ph);
        }

        // The two-row class plate at this field, in the field's own pixels.
        public static float PokerHoldSmallHeight(float w, float h)
        {
            int k = TipPill.PointScale(w, h);
            float ptH = h / k;
            float rows = Mathf.Max(TipPill.Height(ptH), TipPill.TwoLineBlock(TipPill.Cap(ptH)) + 8f);
            return rows * k;
        }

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
    }
}
