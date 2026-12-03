using UnityEngine;

namespace FlockFive
{
    // One rounded pill for every tutorial and coach message.
    // Size, radius, type, and the bottom band come from the field height, so a
    // short line (Nice!) and a long one share the plate. The four portrait
    // classes are knots on that curve: 104/22 at 780, 114/24 at 874, 120/26 at
    // 915, and 160/34 at 1180 (the 360, 402, 412, and 820 windows). A single
    // proportion of width or height cannot land on all four, so the curve is
    // the rule and no message picks its own numbers.
    //
    // The settings sheet is a menu (Sound, Privacy, Animate). It has no coach
    // sentence, so it does not paint a pill. Restart confirm does.
    public static class TipPill
    {
        public const int MaxLines = 2;
        // A class-size face that does not fit two rows wraps further, up to this.
        public const int LineCap = 6;
        public const float RefHeight = 114f;
        public const float RefRadius = 18f; // 402 x 874 class
        public const float RefGap = 50f;    // px above the bottom safe inset at that class
        // One plate for every tip, including Nice!, the crown line, and nap.
        // Those three used to paint solid (CaptionStyles ink 1). The rest used
        // this alpha, so the shared plate matches the majority.
        public const float PlateAlpha = CaptionStyles.BannerAlpha;
        // One motion: about a quarter-second fade in, a short fade out.
        public const float FadeIn = 0.25f;
        public const float FadeOut = 0.12f;

        // Floor: pill bottom sits Gap px above the bottom safe inset.
        // Raised: one pill higher. The single alternate when a tip must clear
        // a control (the gift Watch disc). The gift coach uses Floor; that
        // band sits under the disc. Raised is here so every such tip shares
        // one lift instead of a private offset.
        public enum Band
        {
            Floor = 0,
            Raised = 1,
        }

        static readonly float[] FieldH = { 780f, 874f, 915f, 1180f };
        static readonly float[] PillH = { 104f, 114f, 120f, 160f };
        static readonly float[] CapPx = { 22f, 24f, 26f, 34f };

        public static int Height(float fieldH) => Mathf.RoundToInt(Curve(fieldH, FieldH, PillH));

        public static int Cap(float fieldH) => Mathf.RoundToInt(Curve(fieldH, FieldH, CapPx));

        public static float Radius(float fieldH)
        {
            float h = Height(fieldH);
            float rad = RefRadius * h / RefHeight;
            if (rad < 2f) rad = 2f;
            return rad;
        }

        public static float Gap(float fieldH) => RefGap * Height(fieldH) / RefHeight;

        // Same black edge on every tip, including Nice!. Share of the class cap.
        public const float OutlineFrac = 0.16f;

        public static int Outline(int cap)
        {
            int px = Mathf.RoundToInt((cap < 1 ? 1 : cap) * OutlineFrac);
            if (px < 2) px = 2;
            return px;
        }

        public static float TextPad(int cap)
        {
            float p = (cap < 1 ? 1 : cap) * 0.28f;
            if (p < 6f) p = 6f;
            return p;
        }

        // Phones (the 360, 402, and 412 windows). The 820 column is wider than this.
        public static bool PhoneField(float fieldW) => fieldW > 0f && fieldW < 520f;

        // Phone class for a field of either kind: point-sized (402x874) or native
        // pixels (1206x2622). The class thresholds above are in points.
        public static bool PhoneField(float fieldW, float fieldH)
        {
            int k = PointScale(fieldW, fieldH);
            return PhoneField(fieldW / k);
        }

        // Live build 124 on iPhone (Brandon, 2026-12-03): the game lays out in native
        // pixels, so a 1206x2622 phone failed PhoneField (< 520) and every tip fell to
        // the generic plate seated for wide fields. The class tables here, the phone
        // band, and the tip tests are in points (402x874, 360x780, 412x915, 820x1180).
        // PointScale is the whole number of field pixels per point: 1 for a field that
        // is already in points, 3 for 1206x2622 / 1179x2556 / 1080x2400, 2 for a
        // 2360-tall iPad pillar. Tips lay out at field / k and scale back up by k.
        public static int PointScale(float fieldW, float fieldH)
        {
            if (fieldW < 2f || fieldH < 2f) return 1;
            bool tablet = LiveTablet(fieldW, fieldH, out bool known);
            if (!known) tablet = fieldW / fieldH > 0.54f;
            // Phones: about 400 points wide. Tablets: the 1180 tall class.
            float k = tablet ? fieldH / 1180f : fieldW / 400f;
            int n = Mathf.RoundToInt(k);
            return n < 2 ? 1 : n;
        }

        // The live field knows whether it is the iPad pillar. A 750x1334 iPhone SE and
        // a pillar have the same shape, so shape alone is the fallback for other fields.
        static bool LiveTablet(float fieldW, float fieldH, out bool known)
        {
            known = false;
            if (!Application.isPlaying) return false;
            if (Mathf.Abs(fieldW - PhoneArea.W) > 0.5f || Mathf.Abs(fieldH - PhoneArea.H) > 0.5f) return false;
            known = true;
            return PhoneArea.Pillar;
        }

        // Points <-> field pixels. Integer k keeps snapped rects on whole pixels.
        public static Rect ToPoints(Rect r, int k)
        {
            if (k <= 1) return r;
            float d = k;
            return new Rect(r.x / d, r.y / d, r.width / d, r.height / d);
        }

        public static Rect FromPoints(Rect r, int k)
        {
            if (k <= 1) return r;
            return new Rect(r.x * k, r.y * k, r.width * k, r.height * k);
        }

        // Set while a tip lays out in points, so the few inputs that read the live
        // device (Screen.dpi in the corner tap floor) answer in points too.
        public static int Evaluating = 1;

        // Full-width phone band. Side inset is inside 12–16. The text pad is the
        // inner margin, so the text box is the band minus that pad on each side.
        public const float PhoneSideInset = 14f;
        public const float PhoneTextPad = 20f;
        // Flush 820 home plate only. 20 px leaves "Tap poker to bet them."
        // outside a 371 px box. 14 px makes that box about 383.
        public const float HomeFlushTextPad = 14f;
        // Brandon: iPad garden, coach, rule, and gift tips. Cap 30, full wording.
        // One height for that class, tall enough for two rows at this cap.
        public const int IpadGardenCap = 30;
        public static int IpadGardenHeight => Mathf.CeilToInt(TwoLineBlock(IpadGardenCap) + 8f);
        public const float PhoneRadiusMin = 17f;
        public const float PhoneRadiusMax = 20f;

        // Class plate plus one row, so three lines at the class cap fit and the
        // band does not grow when a fourth line would.
        public static int PhoneBandHeight(float fieldH)
        {
            int cap = Cap(fieldH);
            int extra = Mathf.CeilToInt(cap * 1.25f);
            return Height(fieldH) + extra;
        }

        public static float PhoneRadius(float fieldH)
        {
            float rad = Radius(fieldH);
            if (rad < PhoneRadiusMin) rad = PhoneRadiusMin;
            if (rad > PhoneRadiusMax) rad = PhoneRadiusMax;
            return rad;
        }

        // Raised starting seat. Callers lift it further to clear the bottom row,
        // the gift branch, and the hive. Width and height stay on this rect.
        public static Rect PhoneBand(float fieldW, float fieldH, float safeBottom)
        {
            if (fieldW < 8f) fieldW = 8f;
            if (fieldH < 8f) fieldH = 8f;
            if (safeBottom < 0f) safeBottom = 0f;
            float h = PhoneBandHeight(fieldH);
            float inset = PhoneSideInset;
            float w = fieldW - inset * 2f;
            if (w < 48f)
            {
                inset = Mathf.Max(0f, (fieldW - 48f) * 0.5f);
                w = fieldW - inset * 2f;
            }
            float bottom = fieldH - safeBottom - Gap(fieldH) - Height(fieldH);
            float y = bottom - h;
            if (y < 4f) y = 4f;
            return Snap(new Rect(inset, y, w, h));
        }

        // Bold ink, in ems of the cap. Wider than a regular face, so a plate
        // that clears this width also clears the drawn glyphs.
        public static float GlyphEm(char c)
        {
            if (c == ' ' || c == '\t') return 0.36f;
            if (c == '\n' || c == '\r') return 0f;
            if (c == ',' || c == '.' || c == '\'' || c == '!') return 0.36f;
            if (c == '$') return 0.74f;
            if (c >= '0' && c <= '9') return 0.66f;
            if (c >= 'A' && c <= 'Z') return 0.74f;
            return 0.66f;
        }

        public static float TextWidth(string text, int cap)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            int px = cap < 1 ? 1 : cap;
            float em = 0f;
            for (int i = 0; i < text.Length; i++) em += GlyphEm(text[i]);
            return em * px;
        }

        // True when every whitespace-delimited word fits on one row of `inner`.
        // A plate that fails this is what splits "followed" into "follow" / "ed".
        public static bool WordsFit(string text, float inner, int cap)
        {
            if (string.IsNullOrEmpty(text)) return true;
            if (inner < 8f) return false;
            int i = 0;
            while (i < text.Length)
            {
                while (i < text.Length)
                {
                    char c = text[i];
                    if (c != ' ' && c != '\n' && c != '\r' && c != '\t') break;
                    i++;
                }
                if (i >= text.Length) break;
                int j = i + 1;
                while (j < text.Length)
                {
                    char c = text[j];
                    if (c == ' ' || c == '\n' || c == '\r' || c == '\t') break;
                    j++;
                }
                if (TextWidth(text.Substring(i, j - i), cap) > inner + 0.5f) return false;
                i = j;
            }
            return true;
        }

        // shown's lines are whole words of source, in order. A break inside a word fails.
        public static bool WholeWords(string source, string shown)
        {
            if (string.IsNullOrEmpty(shown)) return true;
            if (string.IsNullOrEmpty(source)) return false;
            var words = new string[48];
            int n = TakeTipWords(source, words);
            int at = 0;
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                if (j > i)
                {
                    string line = shown.Substring(i, j - i);
                    int k = 0;
                    while (k < line.Length)
                    {
                        while (k < line.Length && line[k] == ' ') k++;
                        if (k >= line.Length) break;
                        int e = k + 1;
                        while (e < line.Length && line[e] != ' ') e++;
                        string w = line.Substring(k, e - k);
                        if (at >= n || words[at] != w) return false;
                        at++;
                        k = e;
                    }
                }
                if (j >= shown.Length) break;
                i = j + 1;
            }
            return at == n;
        }

        static int TakeTipWords(string text, string[] words)
        {
            int n = 0;
            int i = 0;
            while (i < text.Length && n < words.Length)
            {
                while (i < text.Length)
                {
                    char c = text[i];
                    if (c != ' ' && c != '\n' && c != '\r' && c != '\t') break;
                    i++;
                }
                if (i >= text.Length) break;
                int j = i + 1;
                while (j < text.Length)
                {
                    char c = text[j];
                    if (c == ' ' || c == '\n' || c == '\r' || c == '\t') break;
                    j++;
                }
                words[n++] = text.Substring(i, j - i);
                i = j;
            }
            return n;
        }

        // Side air. Phones keep at least 20 px. The 820 column (field width past
        // a phone) keeps at least 30. A few percent of the field can be more.
        public static float MinInset(float fieldW) => fieldW >= 520f ? 30f : 20f;

        public static float Inset(float fieldW, float fieldH)
        {
            float inset = fieldW * 0.03f;
            float floor = MinInset(fieldW);
            if (inset < floor) inset = floor;
            float cap = fieldW * 0.12f;
            if (cap > 8f && inset > cap) inset = cap;
            return inset;
        }

        // Air between the pill and a control or the garden art it must not cover.
        public static float ClearGap(float fieldH)
        {
            float g = Gap(fieldH) * 0.22f;
            if (g < 8f) g = 8f;
            return g;
        }

        // Extra lift when a glove points at the control under the pill, so the
        // hand stays on that control and off the words.
        public static float GloveClear(float fieldH)
        {
            float g = 28f * Height(fieldH) / RefHeight;
            if (g < 18f) g = 18f;
            return g;
        }

        // Two authored rows plus the text pad. Used to shrink a short ground band.
        public static float TwoLineBlock(int cap)
        {
            if (cap < 1) cap = 1;
            return TextPad(cap) * 2f + cap * 1.25f * 2f;
        }

        // Shrinking a tall class never goes under the 26 phone cap. A phone
        // whose own cap is already 22 or 24 keeps that cap.
        public static int CapFloor(float fieldH)
        {
            int cap = Cap(fieldH);
            return cap >= 26 ? 26 : cap;
        }

        public static float MinBandHeight(float fieldH)
        {
            float block = TwoLineBlock(CapFloor(fieldH)) + 8f;
            float klass = Height(fieldH);
            return block < klass ? block : klass;
        }

        public static int CapForPlate(float fieldH, float plateH)
        {
            int cap = Cap(fieldH);
            int floor = CapFloor(fieldH);
            while (cap > floor && TwoLineBlock(cap) > plateH - 6f)
                cap--;
            return cap;
        }

        // iPad home tips sit in a shorter band than the 160 class. The cap walks
        // down until two lines fit the plate. It is not held at the 26 floor,
        // which is taller than the 820+safe band.
        public static int CapForHome(float fieldH, float plateH)
        {
            int cap = Cap(fieldH);
            while (cap > 12 && TwoLineBlock(cap) > plateH - 6f)
                cap--;
            if (cap < 12) cap = 12;
            return cap;
        }

        // Fit a plate into [bandTop, bandBot] (GUI y down). Full class height
        // when the band allows it; otherwise the band itself, never shorter
        // than two lines at CapFloor unless the band is shorter than that.
        public static Rect InBand(Rect floor, float bandTop, float bandBot, float fieldH)
        {
            if (bandBot < bandTop + 8f) bandBot = bandTop + 8f;
            float avail = bandBot - bandTop;
            float height = floor.height <= avail ? floor.height : avail;
            if (height < 8f) height = 8f;
            float y = bandBot - height;
            if (y < bandTop) y = bandTop;
            return Snap(new Rect(floor.x, y, floor.width, height));
        }

        // The garden plate sits in the ground under the lowest branch and gift
        // limb, above the bottom safe inset. A short band shrinks the plate.
        // It does not move up onto the feeders.
        public static Rect PlaceGarden(float fieldW, float fieldH, float safeBottom, Rect safe)
            => PlaceGarden(fieldW, fieldH, safeBottom, safe, -1f);

        // belowY, when set, keeps the plate under that GUI edge as well as under
        // the branches (the gift coach sits under the Watch disc).
        public static Rect PlaceGarden(float fieldW, float fieldH, float safeBottom, Rect safe, float belowY)
        {
            if (FlockFiveApp.IpadHomeField(fieldW, fieldH))
                return IpadGardenSeat(fieldW, fieldH, safeBottom, safe);
            var pill = Place(fieldW, fieldH, safeBottom, Band.Floor);
            CornerAnchor.GardenArtSpan(fieldW, fieldH, safe, out _, out float artBottom, out _);
            float air = Mathf.Max(6f, ClearGap(fieldH) * 0.35f);
            float safeFloor = fieldH - safeBottom - 4f;
            float gapFloor = fieldH - safeBottom - Gap(fieldH);
            float bandTop = artBottom + air;
            if (belowY > bandTop) bandTop = belowY;
            float bandBot = safeFloor;
            if (gapFloor - pill.height >= bandTop)
                bandBot = gapFloor;
            var seated = InBand(pill, bandTop, bandBot, fieldH);
            // Keep the full width. A hive that meets the ground band lifts the
            // pill, but not up into the first-garden hand.
            seated = LiftOffHive(seated, fieldW, fieldH, safe);
            seated = ClearBottomRow(seated, fieldW, fieldH, safe);
            float floorH = MinBandHeight(fieldH);
            if (seated.height + 0.5f < floorH)
            {
                float y = seated.yMax - floorH;
                if (y < 4f) y = 4f;
                seated = new Rect(seated.x, y, seated.width, floorH);
            }
            return Snap(seated);
        }

        // Horizontal center of the play-row limbs. That span is the playable
        // column, not the pillar window around it.
        public static float PlayColumnCenter(float fieldW, float fieldH, Rect safe)
        {
            var art = new Rect[CornerAnchor.GardenArtMax];
            int n = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art, false);
            int rows = WorldBuilder.Rows * 2;
            float x0 = fieldW;
            float x1 = 0f;
            int seen = 0;
            for (int i = 0; i < n && i < rows; i++)
            {
                if (art[i].width < 2f) continue;
                if (art[i].xMin < x0) x0 = art[i].xMin;
                if (art[i].xMax > x1) x1 = art[i].xMax;
                seen++;
            }
            if (seen == 0) return fieldW * 0.5f;
            return (x0 + x1) * 0.5f;
        }

        // iPad garden class. One height, cap 30. The width is still whatever the
        // art leaves at the bottom seat. That width is centered on the branch
        // column. The first garden has no hive, so the old left-flush dodge
        // looked lopsided. When the hive is up and the centered pill would
        // cover it, the pill stays centered and moves above the hive. If that
        // seat meets the gift wood or the birds, this size keeps the left seat.
        static Rect IpadGardenSeat(float fieldW, float fieldH, float safeBottom, Rect safe)
        {
            int height = IpadGardenHeight;
            CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hive);
            var art = new Rect[CornerAnchor.GardenArtMax];
            int n = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art, true);
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                if (art[i].width < 2f || SameRect(art[i], hive)) continue;
                if (art[i].yMax > low) low = art[i].yMax;
            }
            float y = low + 8f;
            float floor = fieldH - safeBottom - 4f;
            if (y + height > floor) y = Mathf.Max(4f, floor - height);
            var left = IpadGardenLeft(art, n, y, height, fieldW);
            float width = left.width;
            float center = PlayColumnCenter(fieldW, fieldH, safe);
            float x = center - width * 0.5f;
            if (x < 0f) x = 0f;
            if (x + width > fieldW) x = Mathf.Max(0f, fieldW - width);
            var centered = new Rect(x, y, width, height);
            bool hiveUp = FlockFiveApp.GardenHiveOnScreen();
            if (!hiveUp || hive.width < 2f || hive.height < 2f || !centered.Overlaps(hive))
                return Snap(centered);
            float yLift = hive.yMin - 8f - height;
            var lifted = new Rect(x, yLift, width, height);
            bool clear = yLift >= 4f && lifted.yMax <= floor + 0.5f && !IpadGardenHitsWood(lifted, art, n, hive);
            if (clear) return Snap(lifted);
            return Snap(left);
        }

        static Rect IpadGardenLeft(Rect[] art, int n, float y, float height, float fieldW)
        {
            float x0 = 0f;
            float x1 = fieldW;
            for (int pass = 0; pass < 4; pass++)
            {
                var pill = new Rect(x0, y, Mathf.Max(8f, x1 - x0), height);
                bool cut = false;
                for (int i = 0; i < n; i++)
                {
                    if (art[i].width < 2f || !pill.Overlaps(art[i])) continue;
                    if (art[i].center.x >= pill.center.x)
                        x1 = Mathf.Min(x1, art[i].xMin - 4f);
                    else
                        x0 = Mathf.Max(x0, art[i].xMax + 4f);
                    cut = true;
                }
                if (!cut) break;
            }
            if (x1 < x0 + 48f) x1 = x0 + 48f;
            return new Rect(x0, y, x1 - x0, height);
        }

        static bool IpadGardenHitsWood(Rect pill, Rect[] art, int n, Rect hive)
        {
            for (int i = 0; i < n; i++)
            {
                if (art[i].width < 2f || SameRect(art[i], hive)) continue;
                if (pill.Overlaps(art[i])) return true;
            }
            return false;
        }

        static bool SameRect(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 1.5f && Mathf.Abs(a.y - b.y) < 1.5f
                && Mathf.Abs(a.width - b.width) < 1.5f && Mathf.Abs(a.height - b.height) < 1.5f;
        }

        // Full width, lifted so the ground pill does not meet the corner hive.
        static Rect LiftOffHive(Rect pill, float fieldW, float fieldH, Rect safe)
        {
            CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hive);
            if (hive.width < 2f || hive.height < 2f || !pill.Overlaps(hive)) return Snap(pill);
            float y = hive.yMin - 8f - pill.height;
            if (y < 4f) y = 4f;
            // Climbing into the first-garden hand is what shoved the fingertip
            // onto the face. Stay on the floor instead; the hand does not move.
            float hand = FlockFiveApp.FirstGardenHandBottom(fieldW, fieldH);
            if (hand > 8f && y < hand + 8f) return Snap(pill);
            return Snap(new Rect(pill.x, y, pill.width, pill.height));
        }

        // Index 12 is the bottom play row's left limb (row 6, trunk side). Index 13
        // is that row's right limb. A full-width pill that starts inside that wood
        // is dropped to 8 px under the wood, then shortened so it also misses the hive.
        static Rect ClearBottomRow(Rect pill, float fieldW, float fieldH, Rect safe)
        {
            var art = new Rect[CornerAnchor.GardenArtMax];
            int n = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art, false);
            int rows = WorldBuilder.Rows * 2;
            float low = -1f;
            for (int i = 0; i < n && i < rows; i++)
                if (art[i].width > 2f && art[i].yMax > low) low = art[i].yMax;
            if (low < 0f) return Snap(pill);
            float y = pill.y;
            if (y < low + 8f) y = low + 8f;
            float bot = fieldH - SafeBottom(fieldH, safe) - 4f;
            CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hive);
            if (hive.width > 2f && hive.yMin - 8f < bot) bot = hive.yMin - 8f;
            float h = pill.height;
            if (y + h > bot) h = bot - y;
            float minH = MinBandHeight(fieldH);
            if (h < minH) h = minH;
            if (h > Height(fieldH)) h = Height(fieldH);
            if (y + h > bot && bot - minH >= 4f)
            {
                h = minH;
                y = bot - h;
            }
            if (y < 4f) y = 4f;
            return Snap(new Rect(pill.x, y, pill.width, h));
        }

        // Class-sized pill whose top is the caller's own seat. Used by tips that
        // are not on the garden ground (home, daily, album, badger, adopt).
        public static Rect AtAnchor(Rect floor, Rect anchor, float fieldH, float safeBottom)
        {
            float y = anchor.y;
            float limit = fieldH - safeBottom - 4f;
            if (y + floor.height > limit) y = limit - floor.height;
            if (y < 4f) y = 4f;
            return Snap(new Rect(floor.x, y, floor.width, floor.height));
        }

        // Same pill, moved so its bottom clears obstacleTop (GUI y, down).
        // Already clear: the floor rect is returned unchanged.
        public static Rect Above(Rect floor, float obstacleTop, float fieldH)
        {
            if (obstacleTop < 8f) return floor;
            float limit = obstacleTop - ClearGap(fieldH);
            if (floor.yMax <= limit + 0.5f) return floor;
            float y = limit - floor.height;
            if (y < 4f) y = 4f;
            return Snap(new Rect(floor.x, y, floor.width, floor.height));
        }

        // Gift offer uses the same floor band as every other tip. Raised is the
        // one documented lift for a tip that has to clear a control.
        public static Band BandFor(string spot)
        {
            // Every current tip, including ad.hand and an unnamed spot, shares
            // the floor. Raised stays the one lift (see Band) for a control.
            if (string.IsNullOrEmpty(spot)) return Band.Floor;
            return Band.Floor;
        }

        // safeBottom is the bottom inset in GUI pixels (Screen.safeArea.yMin).
        public static float SafeBottom(float fieldH, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f) return 0f;
            float bot = safe.yMin;
            if (bot < 0f) bot = 0f;
            if (fieldH > 2f && bot > fieldH) bot = fieldH;
            return bot;
        }

        public static Rect Place(float fieldW, float fieldH, float safeBottom, Band band)
        {
            if (fieldW < 8f) fieldW = 8f;
            if (fieldH < 8f) fieldH = 8f;
            if (safeBottom < 0f) safeBottom = 0f;
            float h = Height(fieldH);
            float inset = Inset(fieldW, fieldH);
            float w = fieldW - inset * 2f;
            if (w < 48f)
            {
                inset = Mathf.Max(0f, (fieldW - 48f) * 0.5f);
                w = fieldW - inset * 2f;
                if (w < 8f) w = fieldW;
            }
            float bottom = fieldH - safeBottom - Gap(fieldH);
            if (band == Band.Raised) bottom -= h;
            float y = bottom - h;
            if (y < 0f) y = 0f;
            if (y + h > fieldH) y = Mathf.Max(0f, fieldH - h);
            float x = (fieldW - w) * 0.5f;
            return Snap(new Rect(x, y, w, h));
        }

        // One integer rect for every tip. Rounding the far edge on its own was
        // shaving a couple of pixels off some plates and not others.
        public static Rect Snap(Rect r)
        {
            float x = Mathf.Round(r.x);
            float y = Mathf.Round(r.y);
            float w = Mathf.Round(r.width);
            float h = Mathf.Round(r.height);
            if (w < 4f) w = 4f;
            if (h < 4f) h = 4f;
            return new Rect(x, y, w, h);
        }

        public static float InnerWidth(Rect pill, int cap)
        {
            return InnerWidth(pill, cap, 0f);
        }

        // The text box is the pill minus 20 px on each side, on the phone band
        // and on every iPad pill except the flush 820 home plate (14 px).
        // fieldW is accepted so callers can pass the layout they measured.
        public static float InnerWidth(Rect pill, int cap, float fieldW)
        {
            float pad = fieldW < -1f ? TextPad(cap) : PhoneTextPad;
            return InnerWidth(pill, pad);
        }

        // pad is the inset on each side. The text box is the pill minus that twice.
        public static float InnerWidth(Rect pill, float pad)
        {
            float w = pill.width - pad * 2f;
            if (w < 48f) w = pill.width > 16f ? pill.width - 16f : Mathf.Max(8f, pill.width);
            return w;
        }

        // Fixed cap. At most two lines. Authored breaks stay when each row fits.
        public static string Shown(GUIStyle style, string text, float innerW, int cap)
        {
            PaintSize(style, text, innerW, cap, out string shown);
            return shown;
        }

        // The garden pickup reads as two even lines. A three-line fold leaves
        // "pick" on a line by itself.
        public const string BranchPickup = "Tap a branch to pick up its top birds.";
        public const string BranchPickupLines = "Tap a branch to pick up\nits top birds.";

        static string PreferBreak(string text)
        {
            if (text == BranchPickup) return BranchPickupLines;
            return text ?? "";
        }

        // A one-word row under a longer sentence. The author wrote one word, or
        // the word itself is wider than the plate: that is not an orphan.
        public static bool OrphanLine(string shown)
        {
            if (CountLines(shown) < 2) return false;
            int words = 0;
            bool lone = false;
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                int onLine = 0;
                int k = i;
                while (k < j)
                {
                    while (k < j && shown[k] == ' ') k++;
                    if (k >= j) break;
                    onLine++;
                    while (k < j && shown[k] != ' ') k++;
                }
                words += onLine;
                if (onLine == 1) lone = true;
                if (j >= shown.Length) break;
                i = j + 1;
            }
            return lone && words >= 3;
        }

        // The width WrapClass last filled. Draw and the line check both read this
        // after PaintSize, so a short wrap cannot hide a narrower measure.
        public static float LastWrapWidth;

        // Class size. Rows fill fitW, the content width. An authored break stays
        // when each of its rows fits. Otherwise words pack left to right until
        // the next word would pass fitW. The face does not step down.
        public static string WrapClass(GUIStyle style, string text, float fitW, int cap)
        {
            LastWrapWidth = fitW;
            if (string.IsNullOrEmpty(text)) return "";
            if (fitW < 8f) fitW = 8f;
            string prefer = PreferBreak(text);
            if (prefer != text && CaptionLayout.ShownFits(style, prefer, fitW, cap) && !OrphanLine(prefer))
                return prefer;
            if (CaptionLayout.ShownFits(style, text, fitW, cap) && !OrphanLine(text))
                return text;
            string filled = FillRows(style, text, fitW, cap);
            if (CaptionLayout.ShownFits(style, filled, fitW, cap) && WholeWords(text, filled) && !OrphanLine(filled))
                return filled;
            string fallback = filled;
            for (int k = 2; k <= LineCap; k++)
            {
                string rows = CaptionLayout.ForceRows(style, text, cap, k);
                if (string.IsNullOrEmpty(rows)) continue;
                rows = JoinOrphan(style, rows, fitW, cap);
                fallback = rows;
                if (CaptionLayout.ShownFits(style, rows, fitW, cap) && WholeWords(text, rows) && !OrphanLine(rows))
                    return rows;
            }
            return fallback;
        }

        // One row holds every next word that still measures <= fitW.
        static string FillRows(GUIStyle style, string text, float fitW, int cap)
        {
            var words = new string[48];
            int n = TakeTipWords(text, words);
            if (n <= 0) return text ?? "";
            var sb = new System.Text.StringBuilder();
            string row = "";
            for (int i = 0; i < n; i++)
            {
                string trial = row.Length == 0 ? words[i] : row + " " + words[i];
                if (row.Length > 0 && CaptionLayout.LineWidth(style, trial, cap) > fitW + 0.5f)
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(row);
                    row = words[i];
                }
                else
                    row = trial;
            }
            if (row.Length > 0)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(row);
            }
            return sb.ToString();
        }

        // A one-word row joins the neighbor when that row still fits fitW.
        static string JoinOrphan(GUIStyle style, string shown, float fitW, int cap)
        {
            if (string.IsNullOrEmpty(shown) || !OrphanLine(shown)) return shown;
            var parts = new System.Collections.Generic.List<string>();
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                if (j > i) parts.Add(shown.Substring(i, j - i));
                if (j >= shown.Length) break;
                i = j + 1;
            }
            bool moved = true;
            while (moved)
            {
                moved = false;
                for (int p = 0; p < parts.Count; p++)
                {
                    if (WordCount(parts[p]) != 1) continue;
                    if (p > 0)
                    {
                        string joined = parts[p - 1] + " " + parts[p];
                        if (CaptionLayout.ShownFits(style, joined, fitW, cap))
                        {
                            parts[p - 1] = joined;
                            parts.RemoveAt(p);
                            moved = true;
                            break;
                        }
                    }
                    if (p + 1 < parts.Count)
                    {
                        string joined = parts[p] + " " + parts[p + 1];
                        if (CaptionLayout.ShownFits(style, joined, fitW, cap))
                        {
                            parts[p + 1] = joined;
                            parts.RemoveAt(p);
                            moved = true;
                            break;
                        }
                    }
                }
            }
            var sb = new System.Text.StringBuilder();
            for (int p = 0; p < parts.Count; p++)
            {
                if (p > 0) sb.Append('\n');
                sb.Append(parts[p]);
            }
            return sb.ToString();
        }

        static int WordCount(string line)
        {
            int n = 0;
            int k = 0;
            while (k < line.Length)
            {
                while (k < line.Length && line[k] == ' ') k++;
                if (k >= line.Length) break;
                n++;
                while (k < line.Length && line[k] != ' ') k++;
            }
            return n;
        }

        // Plate height for `lines` at the class face. Two lines keep the class
        // plate. A third line adds one row, plus the chrome the class plate
        // already keeps around two lines.
        public static float LinesHeight(int cap, int lines, float classPlateH)
        {
            if (lines < 1) lines = 1;
            if (lines <= 2) return classPlateH;
            if (cap < 1) cap = 1;
            float block = TextPad(cap) * 2f + cap * 1.25f * lines;
            float chrome = classPlateH - TwoLineBlock(cap);
            if (chrome < 0f) chrome = 0f;
            float h = block + chrome;
            if (h < classPlateH) h = classPlateH;
            return h;
        }

        // Grow up into [top, bot]. The bottom stays when the band allows it.
        // Never shorter than the plate that came in.
        public static Rect GrowInto(Rect plate, float need, float top, float bot)
        {
            if (need <= plate.height + 0.5f) return plate;
            if (bot < top + 8f) return plate;
            float h = need;
            float room = bot - top;
            if (h > room) h = room;
            if (h < plate.height) return plate;
            float y = plate.yMax - h;
            if (y < top) y = top;
            if (y + h > bot)
            {
                h = bot - y;
                if (h < plate.height) return plate;
            }
            return new Rect(plate.x, y, plate.width, h);
        }

        // Font the plate draws. Always the class cap. The wrap uses contentW,
        // the same inner width the line check and the label use.
        public static int PaintSize(GUIStyle style, string text, float contentW, int cap, out string shown)
        {
            int px = cap < 1 ? 1 : cap;
            float fitW = contentW;
            if (fitW < 8f) fitW = 8f;
            shown = WrapClass(style, text, fitW, px);
            return px;
        }

        public static float WidestLine(GUIStyle style, string shown, int font)
        {
            float wide = 0f;
            if (string.IsNullOrEmpty(shown)) return wide;
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                if (j > i)
                {
                    float w = CaptionLayout.LineWidth(style, shown.Substring(i, j - i), font);
                    if (w > wide) wide = w;
                }
                if (j >= shown.Length) break;
                i = j + 1;
            }
            return wide;
        }

        public static int CountLines(string shown)
        {
            if (string.IsNullOrEmpty(shown)) return 0;
            int n = 1;
            for (int i = 0; i < shown.Length; i++)
                if (shown[i] == '\n') n++;
            return n;
        }

        static float Curve(float x, float[] xs, float[] ys)
        {
            int n = xs.Length;
            if (n < 2) return ys.Length > 0 ? ys[0] : 0f;
            if (x <= xs[0])
            {
                float span = xs[1] - xs[0];
                float t = span > 0.01f ? (x - xs[0]) / span : 0f;
                return ys[0] + t * (ys[1] - ys[0]);
            }
            if (x >= xs[n - 1])
            {
                float span = xs[n - 1] - xs[n - 2];
                float t = span > 0.01f ? (x - xs[n - 2]) / span : 1f;
                return ys[n - 2] + t * (ys[n - 1] - ys[n - 2]);
            }
            for (int i = 0; i < n - 1; i++)
            {
                if (x > xs[i + 1]) continue;
                float span = xs[i + 1] - xs[i];
                float t = span > 0.01f ? (x - xs[i]) / span : 0f;
                return ys[i] + t * (ys[i + 1] - ys[i]);
            }
            return ys[n - 1];
        }
    }
}
