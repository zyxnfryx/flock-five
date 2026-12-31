using UnityEngine;

namespace FlockFive
{
    // Shared caption fit. An authored newline is a hard break: the font shrinks
    // until each piece fits on one line. The fitter does not invent a wrap inside
    // a piece ("Honey / badger"). PaintCoachCaption and the badger preview both
    // come through here.
    public struct CoachCaptionPreview
    {
        public string Shown;
        public int Font;
        public float TextW;
        public float TextH;
    }

    public static class CaptionLayout
    {
        static GUIStyle _scratch;
        static GUIContent _content;

        static void Bind(GUIStyle proto, string text, int size, bool wrap)
        {
            if (_scratch == null) _scratch = new GUIStyle();
            if (proto != null)
            {
                _scratch.font = proto.font;
                _scratch.fontStyle = proto.fontStyle;
                _scratch.alignment = proto.alignment;
                _scratch.richText = proto.richText;
            }
            _scratch.wordWrap = wrap;
            _scratch.fontSize = Mathf.Max(1, size);
            if (proto != null && proto.padding != null)
            {
                var pad = proto.padding;
                _scratch.padding = new RectOffset(pad.left, pad.right, pad.top, pad.bottom);
            }
            else
                _scratch.padding = new RectOffset(0, 0, 0, 0);
            if (_content == null) _content = new GUIContent();
            _content.text = text ?? "";
        }

        // Longest authored line, plus a few pixels, at the largest size in
        // [floor, hi] that fits maxW. `line` may already contain newlines.
        public static Vector2 Measure(GUIStyle style, string line, float maxW, int hi, int floor)
        {
            if (hi < 1) hi = 1;
            if (floor < 1) floor = 1;
            if (floor > hi) floor = hi;
            if (string.IsNullOrEmpty(line)) return new Vector2(Mathf.Max(8f, maxW), 32f);
            string measured = line.IndexOf('\n') > 0 ? line : BalanceTwoLines(line);
            int br = measured.IndexOf('\n');
            string top = br > 0 ? measured.Substring(0, br) : measured;
            string bot = br > 0 ? measured.Substring(br + 1) : measured;
            float w = maxW;
            float h = 32f;
            for (int fs = hi; fs >= floor; fs--)
            {
                Bind(style, top, fs, false);
                float wa = _scratch.CalcSize(_content).x;
                Bind(style, bot, fs, false);
                float wb = _scratch.CalcSize(_content).x;
                float need = (wa > wb ? wa : wb) + 8f;
                if (need > maxW && fs > floor) continue;
                float useW = need > maxW ? maxW : need;
                if (useW < 8f) useW = 8f;
                Bind(style, line, fs, true);
                float th = _scratch.CalcHeight(_content, useW);
                Bind(style, top, fs, false);
                int rows = 1;
                for (int ci = 0; ci < measured.Length; ci++)
                    if (measured[ci] == '\n') rows++;
                float two = _scratch.CalcSize(_content).y * rows;
                if (th > two + 1f) th = two;
                w = useW;
                h = th > 1f ? th : 1f;
                break;
            }
            return new Vector2(w, h);
        }

        // Keep every authored line. Shrink until each piece's width fits maxW
        // and the block's height fits maxH. Never splits a piece to make it fit.
        public static string LockBreaks(GUIStyle style, string text, float maxW, float maxH, int lo, int hi, out int font)
        {
            font = 1;
            if (string.IsNullOrEmpty(text)) return text ?? "";
            if (hi < 1) hi = 1;
            if (lo < 1) lo = 1;
            if (lo > hi) lo = hi;
            var parts = text.Split('\n');
            int chosen = lo;
            for (int px = hi; px >= lo; px--)
            {
                if (!WidthsFit(style, parts, maxW, px)) continue;
                if (maxH > 1f && !HeightFits(style, text, maxW, maxH, px)) continue;
                chosen = px;
                break;
            }
            font = chosen;
            return text;
        }

        public static bool LineFits(GUIStyle style, string line, float maxW, int font)
        {
            return LineWidth(style, line, font) <= maxW + 0.5f;
        }

        // Same width CalcSize reports for one unwrapped row. Requests the glyphs
        // first so a dynamic font does not answer with a short guess.
        public static float LineWidth(GUIStyle style, string line, int font)
        {
            if (string.IsNullOrEmpty(line)) return 0f;
            int size = font < 1 ? 1 : font;
            if (style != null && style.font != null)
                style.font.RequestCharactersInTexture(line, size, style.fontStyle);
            Bind(style, line, size, false);
            // The text box is already inset. CalcSize adds the style's own
            // padding on top of that, so a line that fits the box reads as too wide
            // and the authored break is thrown away.
            _scratch.padding = new RectOffset(0, 0, 0, 0);
            // Bold dynamic fonts report a short width on the first CalcSize.
            float a = _scratch.CalcSize(_content).x;
            float b = _scratch.CalcSize(_content).x;
            return a > b ? a : b;
        }

        static bool WidthsFit(GUIStyle style, string[] parts, float maxW, int font)
        {
            if (maxW < 8f) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                if (!LineFits(style, parts[i], maxW, font)) return false;
            }
            return true;
        }

        static bool HeightFits(GUIStyle style, string text, float maxW, float maxH, int font)
        {
            Bind(style, text, font, true);
            return _scratch.CalcHeight(_content, Mathf.Max(8f, maxW)) <= maxH + 1f;
        }

        // Garden bee lesson. Headline plus two short lines. Paint draws a bee
        // icon on the left of this plate. The emoji swap stays for fonts that have it.
        public const string HiveGardenLine =
            "You found a bee!\nTap the hive.";

        public const string HiveGardenEmojiLine =
            "You found a bee! \U0001F41D\nTap the hive.";

        // Inspect coach. Two lines: rarity, then flip or put back.
        public const string AlbumHoneyBlock =
            "Honeycombs show rarity.\nTap to flip! Put it back.";

        public const string LeafLine =
            "Leaves hide birds.\nCollect at a feeder.";

        public const string SparrowLine =
            "Sparrow on a feeder!\nMatch five there.";

        public const string HawkLine =
            "Hawk on a feeder!\nMatch five twice.";

        // First ostrich garden. HeadlineGap inserts the blank line at paint time.
        public const string OstrichLine =
            "Ostrich on a feeder!\nMatch three sets.";

        // b113 (Brandon): exact copy, no emoji (the game font does not draw one). The authored newline
        // ends the headline, so HeadlineGap puts the shared visible gap between the two sentences at
        // paint time. Two rows at most. The first "!" sits inside the headline ("Look out!").
        public const string FireLine =
            "Look out! Lightning!\nStorms burn branches.";

        // Side padding: the fire column is never wider than this share of the screen (8% each side), so the text
        // is not flush with the edges. A long row shrinks the font (down to 60%) or wraps, it never widens past this.
        public const float FireInsetFrac = 0.84f;

        public static bool IsFireLine(string text) =>
            text == FireLine || (text != null && text == FireLineGapped());

        static string FireLineGapped()
        {
            int nl = FireLine.IndexOf('\n');
            if (nl < 0) return FireLine;
            return FireLine.Substring(0, nl) + "\n\n" + FireLine.Substring(nl + 1);
        }

        public const string BeePestLine =
            "Bees on a branch!\nRemove birds to clear.";

        // b103 (Brandon): the "You found a bee! Tap the hive." banner rides this share of screen height
        // lower than the shared top seat, so it clears the title row, the glove and the hive.
        public const float BeeGardenDropFrac = 0.035f;

        public const string CoachPlaceLine =
            "Tap a matching or empty branch.";

        // First garden, the place step. Five birds make a flock. Four do not.
        // One line (Brandon, Dec 31): the two-line plate grew the shared bar and squeezed the rows.
        public const string FirstClearLine =
            "Match five of one color!";

        public const string YoursLine = "It's yours.";

        public const string CoachNowhereLine =
            "Nowhere to go yet.\nTry another branch.";

        // b89: a glove box that touches the caption plate means the caption is
        // repainted over the glove, so the words always read on top.
        public static bool GloveHitsCaption(Rect glove, Rect caption)
        {
            if (glove.width < 1f || glove.height < 1f) return false;
            if (caption.width < 1f || caption.height < 1f) return false;
            return glove.Overlaps(caption);
        }

        // b89 (Brandon): the dark padding inside a banner, above the first row's ink
        // and below the last row's ink, is the same on top and bottom and the same
        // fraction of the font on every device (a bigger font means a thicker band).
        // CalcHeight's line box sits the ink low, so the text is lifted to centre it.
        public const float BannerPadEm = 0.5f;
        public const float BannerInkLiftEm = 0.09f;

        // b89 (Brandon): the blank row HeadlineGap puts between a headline and its body
        // is kept at this fraction of a line. 1 is the old full blank line.
        public const float HeadlineGapKeep = 0.28f;
        // b126 (Brandon): the lightning caption read too snug; its headline gap keeps more of the blank row.
        public const float FireGapKeep = 0.7f;
        public static float GapKeepFor(string text) => IsFireLine(text) ? FireGapKeep : HeadlineGapKeep;
        static GUIContent _gapProbe;

        // Pixels a measured "\n\n" text is shorter than the full blank row. Every measure
        // of a gapped caption subtracts this, and StampBannerText draws the two
        // paragraphs with the smaller gap, so plate and ink stay in step.
        public static float GapCut(GUIStyle st, string text)
        {
            if (st == null || string.IsNullOrEmpty(text)) return 0f;
            int n = 0;
            int at = text.IndexOf("\n\n", System.StringComparison.Ordinal);
            while (at >= 0) { n++; at = text.IndexOf("\n\n", at + 2, System.StringComparison.Ordinal); }
            if (n == 0) return 0f;
            return n * BlankRowH(st) * (1f - GapKeepFor(text));
        }

        public static float BlankRowH(GUIStyle st)
        {
            if (_gapProbe == null) _gapProbe = new GUIContent("Mg");
            return st.CalcSize(_gapProbe).y;
        }

        public static float BannerBandHeight(float textH, int px)
        {
            return textH + 2f * BannerPadEm * px;
        }

        public static float BannerInkLift(int px)
        {
            return BannerInkLiftEm * px;
        }

        // b92 (Brandon QA): the tutorial glove always draws above every caption plate
        // and banner. b89 cut the glove at the plate edge (GL clip) and restamped the
        // words over it, which hid a glove that enters from the side under the band.
        public const bool GloveOverCaptions = true;

        // b94 (Brandon QA build 93): the glove travels in from the lower right, beneath the
        // banner, and never draws across it. These two are the shared rule the runtime and
        // the tests both use.
        public const float GloveBannerGap = 4f;

        // b100 (Brandon): the garden-lesson banner rides this share of screen height above the bottom
        // safe edge (about one banner line), one constant for every garden lesson.
        public const float GardenBannerLiftFrac = 0.045f;

        // Rough reach of a lesson hand around its fingertip, in px at UI scale s. Used to keep a
        // banner seat clear of the target the glove points at.
        public static float GloveReach(float s) => 120f * (s > 0.01f ? s : 1f);

        // b94 (Brandon): a home-screen banner never sits flush against the FLOCK FIVE logo.
        // The gap is a share of the screen height, so iPhone and iPad get the same look.
        public const float LogoGapFrac = 0.025f;
        public static float LogoGap(float screenH) => Mathf.Max(8f, screenH * LogoGapFrac);

        // b124: a full-width band that completely covers `cover` (a control's original seat), `pad` clear around it.
        // Never thinner than `band` (the text's own height); anchored at the top of the cover, extended down over it.
        public static Rect BandCovering(Rect band, Rect cover, float w, float pad)
        {
            if (cover.width < 2f || cover.height < 2f) return band;
            float top = Mathf.Min(band.y, cover.y - pad);
            float bottom = Mathf.Max(band.yMax, cover.yMax + pad);
            return new Rect(0f, top, w, bottom - top);
        }

        // True when the glove's drawn box and the banner share no pixel.
        public static bool GloveClearsBanner(Rect glove, Rect banner)
        {
            if (glove.width < 1f || glove.height < 1f) return true;
            if (banner.width < 1f || banner.height < 1f) return true;
            return !glove.Overlaps(banner);
        }

        // Fingertip y that keeps a hand reaching `above` px over the tip clear of a banner
        // that sits over the target. A banner below the target, or none, leaves the aim alone.
        // The drop is capped so the tip never leaves the thing it points at.
        public static Vector2 AimBelowBanner(Vector2 aim, Rect banner, float above, float gap, float maxDrop)
        {
            if (banner.width < 1f || banner.height < 1f) return aim;
            if (banner.yMin > aim.y) return aim; // banner is under the target: other rule
            float need = banner.yMax + gap + above;
            if (aim.y >= need) return aim;
            float drop = need - aim.y;
            if (drop > maxDrop) drop = maxDrop;
            return new Vector2(aim.x, aim.y + drop);
        }

        // b89: the screen part a glove may paint in when it reaches a caption plate:
        // everything below the plate, or above it, whichever side holds the fingertip.
        public static Rect GloveKeepRect(Rect plate, Vector2 tip, float screenW, float screenH)
        {
            if (plate.width < 1f || plate.height < 1f) return new Rect(0f, 0f, screenW, screenH);
            if (tip.y >= plate.center.y)
                return new Rect(0f, plate.yMax, screenW, Mathf.Max(0f, screenH - plate.yMax));
            return new Rect(0f, 0f, screenW, Mathf.Max(0f, plate.yMin));
        }

        // b89: cut a screen quad (x, y with texture u, v) to the band yMin..yMax.
        // Returns the clipped convex polygon as (x, y, u, v); fewer than 3 is empty.
        public static System.Collections.Generic.List<Vector4> ClipQuadY(Vector3[] pts, Vector2[] uv, float yMin, float yMax)
        {
            var poly = new System.Collections.Generic.List<Vector4>(6);
            for (int i = 0; i < pts.Length; i++) poly.Add(new Vector4(pts[i].x, pts[i].y, uv[i].x, uv[i].y));
            poly = ClipEdge(poly, yMin, true);
            poly = ClipEdge(poly, yMax, false);
            return poly;
        }

        static System.Collections.Generic.List<Vector4> ClipEdge(System.Collections.Generic.List<Vector4> src, float y, bool keepAbove)
        {
            var dst = new System.Collections.Generic.List<Vector4>(src.Count + 2);
            int n = src.Count;
            for (int i = 0; i < n; i++)
            {
                var a = src[i];
                var b = src[(i + 1) % n];
                bool ina = keepAbove ? a.y >= y : a.y <= y;
                bool inb = keepAbove ? b.y >= y : b.y <= y;
                if (ina) dst.Add(a);
                if (ina != inb)
                {
                    float t = (y - a.y) / (b.y - a.y);
                    dst.Add(Vector4.Lerp(a, b, t));
                }
            }
            return dst;
        }

        // Welcome-card body, not a coach tip. DrawWelcome stamps it inside the
        // card (title, amount, this line, Thanks). It is not a TipPill.
        public const string VipPitchLine = "Tap VIP anytime to drop ads.";

        public const string AlbumUpgradeLine = "Your first upgrade is free!\nTap Upgrade.";

        public const string AdoptGreetLine = "Look, a bird followed you home!";

        // The garden bee callout is a shared banner. The plate used to draw a bee
        // sprite on the left; that icon is gone so the words match the other banners.
        public static bool WantsBeeIcon(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return false;
        }

        public static float BeeIconSlot(float lineH)
        {
            if (lineH < 8f) lineH = 8f;
            return lineH * 0.85f + lineH * 0.22f;
        }

        // Plate pad. Unscaled minimums, and larger on a tall phone.
        public const float PadXMin = 28f;
        public const float PadYMin = 18f;

        public static Vector2 BoxPad(float screenH)
        {
            float s = DeviceFit.UiH(screenH);
            float x = Mathf.Max(PadXMin, 16f * s);
            float y = Mathf.Max(PadYMin, 11f * s);
            return new Vector2(x, y);
        }

        public struct SnugPlate
        {
            public int Font;
            public float TextW;
            public float TextH;
            public float LineH;
            public float PadX;
            public float PadY;
            public float PlateW;
            public float PlateH;
        }

        // One line of the coach font, used as the caption's padding unit.
        public static float LineHeight(GUIStyle style, int font)
        {
            if (font < 1) font = 1;
            Bind(style, "Mg", font, false);
            float h = _scratch.CalcSize(_content).y;
            if (h < font * 0.8f) h = font;
            return h;
        }

        // About one line across and 0.6 of a line down. The plate uses this
        // unless the shared BoxPad hang is already larger.
        public static Vector2 TextPad(float lineH)
        {
            if (lineH < 1f) lineH = 1f;
            return new Vector2(lineH * 1f, lineH * 0.6f);
        }

        // Plate that hugs `shown`. Pad is the larger of TextPad and the hang
        // CoachPanelRect already adds, so the hang is part of the padding
        // instead of extra empty plate.
        public static SnugPlate MeasureSnug(GUIStyle style, string shown, int font, float hangX, float hangY)
        {
            var plate = new SnugPlate();
            plate.Font = font < 1 ? 1 : font;
            string text = shown ?? "";
            float lineH = LineHeight(style, plate.Font);
            plate.LineH = lineH;
            float textW = 8f;
            float textH = lineH;
            if (text.Length > 0)
            {
                var parts = text.Split('\n');
                textW = 0f;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length == 0) continue;
                    Bind(style, parts[i], plate.Font, false);
                    float w = _scratch.CalcSize(_content).x;
                    if (w > textW) textW = w;
                }
                if (textW < 8f) textW = 8f;
                Bind(style, text, plate.Font, true);
                float cut = GapCut(_scratch, text);
                textH = _scratch.CalcHeight(_content, textW) - cut;
                int rows = 1;
                for (int i = 0; i < text.Length; i++)
                    if (text[i] == '\n') rows++;
                float stack = lineH * rows - cut;
                if (textH < stack * 0.85f) textH = stack;
                if (textH < lineH) textH = lineH;
            }
            var want = TextPad(lineH);
            float padX = want.x > hangX ? want.x : hangX;
            float padY = want.y > hangY ? want.y : hangY;
            if (hangX < 0f) hangX = 0f;
            if (hangY < 0f) hangY = 0f;
            plate.TextW = textW;
            plate.TextH = textH;
            plate.PadX = padX;
            plate.PadY = padY;
            plate.PlateW = textW + padX * 2f;
            plate.PlateH = textH + padY * 2f;
            return plate;
        }

        // True only when the font draws the bee (U+1F41D). LegacyRuntime does not.
        // Font.HasCharacter misses non-BMP, so this asks for the glyph and checks
        // that both UTF-16 units come back with a real advance.
        public static bool DrawsEmoji(Font font)
        {
            const string mark = "\U0001F41D";
            if (font == null) return false;
            font.RequestCharactersInTexture(mark, 32, FontStyle.Bold);
            if (mark.Length < 2) return false;
            if (!font.GetCharacterInfo(mark[0], out var hi, 32, FontStyle.Bold)) return false;
            if (!font.GetCharacterInfo(mark[1], out var lo, 32, FontStyle.Bold)) return false;
            float adv = hi.advance + lo.advance;
            int wide = hi.glyphWidth > lo.glyphWidth ? hi.glyphWidth : lo.glyphWidth;
            return adv > 8f && wide > 8;
        }

        // Paint-time swap. The cue string stays the plain sentence so a repeat
        // does not restart the fade. The blank line is applied here and again
        // in FitFloor; HeadlineGap is idempotent so the two agree.
        public static string LessonShown(string text, Font font)
        {
            if (text == HiveGardenLine && DrawsEmoji(font)) text = HiveGardenEmojiLine;
            return HeadlineGap(text);
        }

        // One empty line between the first sentence and the rest. A single
        // sentence, including one that already wraps, stays as authored.
        // Trailing marks on the headline (the bee emoji) stay on that line.
        public static string HeadlineGap(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            // The fire headline carries an inner "!". Split on the authored newline so the
            // gap sits between the two lesson sentences, not after "Look out!".
            if (text == FireLine || text == FireLineGapped())
            {
                if (text.IndexOf("\n\n", System.StringComparison.Ordinal) >= 0) return text;
                int nl = text.IndexOf('\n');
                if (nl > 0) return text.Substring(0, nl) + "\n\n" + text.Substring(nl + 1);
            }
            int split = FirstSentenceEnd(text);
            if (split < 0) return text;
            int body = split + 1;
            while (body < text.Length && text[body] != '\n' && text[body] != '\r' && !char.IsLetterOrDigit(text[body]))
                body++;
            int rest = body;
            while (rest < text.Length && (text[rest] == ' ' || text[rest] == '\n' || text[rest] == '\r'))
                rest++;
            if (rest >= text.Length || !HasAlnum(text, rest)) return text;
            string between = text.Substring(body, rest - body);
            if (between.IndexOf("\n\n", System.StringComparison.Ordinal) >= 0) return text;
            string head = text.Substring(0, body).TrimEnd(' ', '\r');
            return head + "\n\n" + text.Substring(rest);
        }

        static int FirstSentenceEnd(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '.' && c != '!' && c != '?') continue;
                int j = i;
                while (j + 1 < text.Length && text[j + 1] == c) j++;
                if (j + 1 < text.Length && char.IsDigit(text[j + 1])) continue;
                return j;
            }
            return -1;
        }

        static bool HasAlnum(string text, int from)
        {
            for (int i = from; i < text.Length; i++)
                if (char.IsLetterOrDigit(text[i])) return true;
            return false;
        }

        // Glass inside the side margins. Plates stay inside this. Text stays
        // inside it minus the shared box pad, so a line cannot run off either edge.
        public static float SafeMargin(float screenW, float screenH)
        {
            float s = screenH > 2f ? DeviceFit.UiH(screenH) : 1f;
            if (s < 1f) s = 1f;
            float m = 8f * s;
            if (m < 18f) m = 18f;
            if (screenW > 2f && m > screenW * 0.2f) m = screenW * 0.2f;
            return m;
        }

        public static float SafePlateWidth(float screenW, float screenH)
        {
            float w = screenW - SafeMargin(screenW, screenH) * 2f;
            if (w < 48f) w = screenW > 48f ? 48f : Mathf.Max(8f, screenW);
            return w;
        }

        public static float SafeTextWidth(float screenW, float screenH)
        {
            float w = SafePlateWidth(screenW, screenH) - BoxPad(screenH).x * 2f;
            if (w < 48f) w = 48f;
            return w;
        }

        // Text width whose snug plate (the larger of TextPad and BoxPad) stays
        // inside the safe plate. SafeTextWidth uses only BoxPad, which is smaller
        // than TextPad at the lesson font, so a line that fills it spills the glass.
        public static float GoldTextWidth(GUIStyle style, float screenW, float screenH, int font)
        {
            if (font < 1) font = 1;
            float hang = BoxPad(screenH).x;
            float want = TextPad(LineHeight(style, font)).x;
            float pad = want > hang ? want : hang;
            float w = SafePlateWidth(screenW, screenH) - pad * 2f - 1f;
            if (w < 48f) w = 48f;
            return w;
        }

        public struct CaptionFit
        {
            public string Shown;
            public int Font;
            public float TextH;
        }

        // What PaintCoachCaption draws: floor font, wraps inside the safe text
        // width, snug plate. Overflow is a rendered line wider than that width,
        // or a plate wider than the safe plate.
        public struct GoldFit
        {
            public string Shown;
            public int Font;
            public float TextW;
            public float TextH;
            public float PlateW;
            public float PlateH;
            public int Lines;
            public bool Overflow;
        }

        public static GoldFit FitGold(GUIStyle style, string text, float screenW, float screenH, int floor, int hi)
        {
            var gold = new GoldFit { Shown = text ?? "", Font = 1, Lines = 1 };
            int size = hi > floor ? hi : floor;
            float maxW = GoldTextWidth(style, screenW, screenH, size);
            var fit = FitFloor(style, text, maxW, 4096f, floor, hi);
            var hang = BoxPad(screenH);
            var snug = MeasureSnug(style, fit.Shown, fit.Font, hang.x, hang.y);
            int lines = 1;
            bool overflow = false;
            string shown = fit.Shown ?? "";
            if (shown.Length > 0)
            {
                var parts = shown.Split('\n');
                lines = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length == 0) continue;
                    lines++;
                    if (!LineFits(style, parts[i], maxW, fit.Font)) overflow = true;
                }
                if (lines < 1) lines = 1;
            }
            if (snug.PlateW > SafePlateWidth(screenW, screenH) + 0.5f) overflow = true;
            gold.Shown = shown;
            gold.Font = fit.Font;
            gold.TextW = snug.TextW;
            gold.TextH = snug.TextH;
            gold.PlateW = snug.PlateW;
            gold.PlateH = snug.PlateH;
            gold.Lines = lines;
            gold.Overflow = overflow;
            return gold;
        }

        // Shrink from hi down to floor. Authored newlines stay. At the floor the
        // fitter wraps a piece onto more lines instead of going smaller. The
        // caller grows the plate when TextH is taller than the seat.
        public static CaptionFit FitFloor(GUIStyle style, string text, float maxW, float maxH, int floor, int hi)
        {
            text = HeadlineGap(text);
            var fit = new CaptionFit { Shown = text ?? "", Font = 1, TextH = 1f };
            if (string.IsNullOrEmpty(text)) return fit;
            if (hi < 1) hi = 1;
            if (floor < 1) floor = 1;
            if (floor > hi) floor = hi;
            if (maxW < 8f) maxW = 8f;
            int chosen = floor;
            string shown = text;
            float textH = 1f;
            for (int px = hi; px >= floor; px--)
            {
                shown = WrapAt(style, text, maxW, px);
                Bind(style, shown, px, true);
                textH = _scratch.CalcHeight(_content, maxW) - GapCut(_scratch, shown);
                if (textH < 1f) textH = 1f;
                chosen = px;
                bool wide = WidthsFit(style, shown.Split('\n'), maxW, px);
                bool tall = maxH <= 1f || textH <= maxH + 1f;
                if (wide && tall) break;
                if (px == floor) break;
            }
            fit.Shown = shown;
            fit.Font = chosen;
            fit.TextH = textH;
            return fit;
        }

        static string WrapAt(GUIStyle style, string text, float maxW, int px)
        {
            var parts = text.Split('\n');
            var sb = new System.Text.StringBuilder();
            for (int p = 0; p < parts.Length; p++)
            {
                if (p > 0) sb.Append('\n');
                sb.Append(WrapPiece(style, parts[p], maxW, px));
            }
            return sb.ToString();
        }

        static string WrapPiece(GUIStyle style, string piece, float maxW, int px)
        {
            if (string.IsNullOrEmpty(piece)) return "";
            if (LineFits(style, piece, maxW, px)) return piece;
            var words = piece.Split(' ');
            var sb = new System.Text.StringBuilder();
            string cur = "";
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.Length == 0) continue;
                string trial = cur.Length == 0 ? w : cur + " " + w;
                if (cur.Length == 0 || LineFits(style, trial, maxW, px))
                    cur = trial;
                else
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(cur);
                    cur = w;
                }
            }
            if (cur.Length > 0)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(cur);
            }
            return sb.Length > 0 ? sb.ToString() : piece;
        }

        // Banner type. One size for every banner: the size the adopt greet already
        // uses (the old shrink loop's start). Banners do not auto-shrink. A long
        // line wraps into at most BannerMaxLines balanced rows and the plate grows.
        public const int BannerMaxLines = 2;
        // Phones used to allow a third row, which grew the bar. Every tip is two lines.
        public static int BannerLineCap(float screenW)
        {
            if (screenW < 0f) return BannerMaxLines;
            return BannerMaxLines;
        }

        // b89 (Brandon): caption text is a fixed share of the screen height. DeviceFit.Ui
        // eases the UI scale down on wide (tablet) screens, which shrank captions there.
        // This is the factor that puts the caption back at the phone's share of the
        // height. It is 1 wherever Ui is the plain height scale (phones), so they do not move.
        public static float TextFit(float screenW, float screenH)
        {
            float ui = DeviceFit.Ui(screenW, screenH);
            float flat = Mathf.Max(screenH / 720f, 1f);
            if (ui < 0.01f) return 1f;
            return Mathf.Max(1f, flat / ui) * RoomFit(screenW, screenH);
        }

        // b89 (Brandon): a wide screen (the iPad) has room a tall phone does not, so its
        // caption type and plate grow up to this much more. Derived from the screen's own
        // aspect (width / height): 1 at phone aspect (<= 0.5), the full boost at 0.75 (iPad).
        public const float RoomBoost = 0.18f;
        public static float RoomFit(float screenW, float screenH)
        {
            if (screenW < 2f || screenH < 2f) return 1f;
            float wide = Mathf.Clamp01((screenW / screenH - 0.5f) / 0.25f);
            return 1f + RoomBoost * wide;
        }

        // Rule tips keep their authored rows. The column stays in from the screen
        // edge so the outline is not clipped into a stray mark (iPad 820).
        public static float RuleTextWidth(float screenW)
        {
            float full = screenW < 8f ? 8f : screenW;
            float w = full * 0.86f;
            if (w < 48f) w = full > 48f ? 48f : full;
            return w;
        }

        public static int RuleFontFloor(int bannerPx)
        {
            int hi = bannerPx < 1 ? 1 : bannerPx;
            int floor = Mathf.RoundToInt(hi * 0.5f);
            if (floor < 16) floor = 16;
            if (floor > hi) floor = hi;
            return floor;
        }

        public struct KeptFit
        {
            public string Shown;
            public int Font;
            public float TextH;
            public int Lines;
            public bool Overflow;
        }

        // Shrink until every authored row fits maxW. Never joins rows, so a phrase
        // the author put on its own line ("bows with bows!") cannot be split to
        // balance a two-line banner. At the floor a row may wrap at spaces.
        public static KeptFit FitKept(GUIStyle style, string text, float maxW, int font, int floor)
        {
            var fit = new KeptFit { Shown = text ?? "", Font = 1, TextH = 1f, Lines = 1 };
            if (string.IsNullOrEmpty(text)) return fit;
            if (font < 1) font = 1;
            if (floor < 1) floor = 1;
            if (floor > font) floor = font;
            if (maxW < 8f) maxW = 8f;
            int chosen = floor;
            for (int px = font; px >= floor; px--)
            {
                chosen = px;
                if (WidthsFit(style, text.Split('\n'), maxW, px)) break;
            }
            string shown = text;
            bool overflow = !WidthsFit(style, shown.Split('\n'), maxW, chosen);
            if (overflow)
            {
                shown = WrapAt(style, text, maxW, chosen);
                overflow = !WidthsFit(style, shown.Split('\n'), maxW, chosen);
            }
            int lines = 1;
            for (int i = 0; i < shown.Length; i++)
                if (shown[i] == '\n') lines++;
            if (lines < 1) lines = 1;
            float textH = LineHeight(style, chosen) * lines;
            if (textH < 1f) textH = 1f;
            fit.Shown = shown;
            fit.Font = chosen;
            fit.TextH = textH;
            fit.Lines = lines;
            fit.Overflow = overflow;
            return fit;
        }

        public static int BannerFont(float screenW, float screenH)
        {
            float ui = DeviceFit.Ui(screenW, screenH) * TextFit(screenW, screenH);
            int px = Mathf.RoundToInt(44f * ui * 0.62f);
            if (px < 22) px = 22;
            return px;
        }

        // Preferred text column. A long row at the fixed size (the sparrow line on
        // a phone) does not fit here, so BannerMeasureWidth opens the column out
        // to the screen edge instead of shrinking the font.
        public const float BannerInsetFrac = 0.92f;

        public static float BannerMeasureWidth(float screenW, GUIStyle style, string text, int font)
        {
            float full = screenW < 8f ? 8f : screenW;
            float inset = full * BannerInsetFrac;
            if (inset < 8f) inset = 8f;
            if (inset > full) inset = full;
            if (IsFireLine(text)) return full * FireInsetFrac;
            if (string.IsNullOrEmpty(text)) return inset;
            // Keep the author's breaks. Widen the column before inventing a new wrap,
            // so "Bees earn album cards." stays one row instead of spilling into the next.
            float open = Mathf.Max(inset, full - 56f);
            if (open > full - 28f) open = Mathf.Max(inset, full - 28f);
            if (KeepsAuthor(style, text, inset, font)) return BeeColumn(screenW, style, text, font, inset);
            if (KeepsAuthor(style, text, open, font)) return BeeColumn(screenW, style, text, font, open);
            var fit = FitBanner(style, text, open, font, BannerLineCap(full));
            if (fit.Lines >= 1 && fit.Lines <= BannerMaxLines && ShownFits(style, fit.Shown, open, font))
                return BeeColumn(screenW, style, text, font, open);
            return BeeColumn(screenW, style, text, font, open);
        }

        // 412 px phones: "Remove birds to clear." is 379.1 px at the shrunk bees size,
        // and the measure column is 379.0. LineFits allows +0.5, so the fit keeps two
        // rows, but CalcHeight wraps that row and the shared plate grows to about three
        // rows (145.77). Open the column just enough for the authored rows, never past
        // the screen, and leave the font and the words alone.
        static float BeeColumn(float screenW, GUIStyle style, string text, int font, float width)
        {
            if (text != BeePestLine) return width;
            float need = WidestRow(style, text, font) + 4f;
            if (need <= width) return width;
            float full = screenW < 8f ? 8f : screenW;
            return need < full ? need : full;
        }

        static bool KeepsAuthor(GUIStyle style, string text, float maxW, int font)
        {
            if (string.IsNullOrEmpty(text)) return true;
            return AuthoredBanner(style, text, maxW, font) != null;
        }

        public static float WidestRow(GUIStyle style, string shown, int font)
        {
            if (string.IsNullOrEmpty(shown)) return 0f;
            float widest = 0f;
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                if (j > i)
                {
                    float row = LineWidth(style, shown.Substring(i, j - i), font);
                    if (row > widest) widest = row;
                }
                if (j >= shown.Length) break;
                i = j + 1;
            }
            return widest;
        }

        public static bool ShownFits(GUIStyle style, string shown, float maxW, int font)
        {
            if (string.IsNullOrEmpty(shown)) return true;
            int i = 0;
            while (i <= shown.Length)
            {
                int j = shown.IndexOf('\n', i);
                if (j < 0) j = shown.Length;
                if (j > i && !LineFits(style, shown.Substring(i, j - i), maxW, font)) return false;
                if (j >= shown.Length) break;
                i = j + 1;
            }
            return true;
        }

        public struct BannerMeasure
        {
            public string Shown;
            public int Font;
            public float TextH;
            public int Lines;
        }

        // Fixed `font`. No shrink. Authored rows stay when each one fits in maxW
        // and there are at most BannerMaxLines of them. Otherwise the words
        // reflow into the fewest balanced rows that fit, never more than the cap.
        public static BannerMeasure FitBanner(GUIStyle style, string text, float maxW, int font)
            => FitBanner(style, text, maxW, font, BannerMaxLines);

        public static BannerMeasure FitBanner(GUIStyle style, string text, float maxW, int font, int lineCap)
        {
            if (lineCap < 1) lineCap = BannerMaxLines;
            var measure = new BannerMeasure();
            measure.Font = font < 1 ? 1 : font;
            measure.Shown = text ?? "";
            measure.Lines = 1;
            measure.TextH = 1f;
            if (string.IsNullOrEmpty(text)) return measure;
            if (maxW < 8f) maxW = 8f;
            string shown = AuthoredBanner(style, text, maxW, measure.Font, lineCap);
            if (shown == null) shown = BalancedBanner(style, text, maxW, measure.Font, lineCap);
            if (string.IsNullOrEmpty(shown)) shown = text;
            // b103: a sentence that cannot fit BannerMaxLines rows at the shared size (Brandon's exact
            // bees-on-a-branch text on a phone) shrinks in small steps, to at most 60%, until every row fits.
            // Only that one authored sentence uses this; every other caption keeps the shared size.
            int floorPx = Mathf.Max(1, Mathf.RoundToInt(measure.Font * 0.6f));
            while ((text == BeePestLine || IsFireLine(text)) && measure.Font > floorPx && !RowsAllFit(style, shown, maxW, measure.Font))
            {
                measure.Font -= 2;
                shown = AuthoredBanner(style, text, maxW, measure.Font, lineCap);
                if (shown == null) shown = BalancedBanner(style, text, maxW, measure.Font, lineCap);
                if (string.IsNullOrEmpty(shown)) shown = text;
            }
            int lines = 1;
            for (int i = 0; i < shown.Length; i++)
                if (shown[i] == '\n') lines++;
            if (lines < 1) lines = 1;
            float lineH = LineHeight(style, measure.Font);
            float stack = lineH * lines;
            Bind(style, shown, measure.Font, true);
            float cut = GapCut(_scratch, shown);
            stack -= cut;
            float th = _scratch.CalcHeight(_content, maxW) - cut;
            if (th < stack * 0.85f) th = stack;
            if (th > stack * 1.25f) th = stack;
            if (th < 1f) th = 1f;
            measure.Shown = shown;
            measure.TextH = th;
            measure.Lines = lines;
            return measure;
        }

        static bool RowsAllFit(GUIStyle style, string shown, float maxW, int font)
        {
            var parts = shown.Split('\n');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0 && !LineFits(style, parts[i], maxW, font)) return false;
            return true;
        }

        // Authored newlines, when every piece fits on one row. A blank row is not
        // this path: the balancer drops it and refolds the words.
        static string AuthoredBanner(GUIStyle style, string text, float maxW, int font)
            => AuthoredBanner(style, text, maxW, font, BannerMaxLines);

        static string AuthoredBanner(GUIStyle style, string text, float maxW, int font, int lineCap)
        {
            if (text.IndexOf("\n\n", System.StringComparison.Ordinal) >= 0) return null;
            if (text.IndexOf('\n') < 0)
                return LineFits(style, text, maxW, font) ? text : null;
            int lines = 0;
            int i = 0;
            while (i <= text.Length)
            {
                int j = text.IndexOf('\n', i);
                if (j < 0) j = text.Length;
                int len = j - i;
                if (len > 0)
                {
                    if (!LineFits(style, text.Substring(i, len), maxW, font)) return null;
                    lines++;
                    if (lines > lineCap) return null;
                }
                if (j >= text.Length) break;
                i = j + 1;
            }
            if (lines < 1) return null;
            return text;
        }

        static string[] _banWords = new string[48];
        static float[] _banWordW = new float[48];
        static float[,] _banCost = new float[8, 49];
        static int[,] _banPrev = new int[8, 49];
        static float[,] _spanW = new float[48, 49];

        // Exactly `lines` rows of the words, in order. The banner's own cap stays
        // at two; a tip plate asks for more rows instead of a smaller face.
        public static string ForceRows(GUIStyle style, string text, int font, int lines)
        {
            if (lines < 1) lines = 1;
            if (lines > 7) lines = 7;
            int n = TakeWords(text ?? "");
            if (n <= 0) return text ?? "";
            if (n == 1) return _banWords[0];
            if (n > _banWordW.Length) return text ?? "";
            if (lines > n) lines = n;
            MeasureSpans(style, n, font);
            PackLines(n, lines);
            return JoinPacked(n, lines);
        }

        static string BalancedBanner(GUIStyle style, string text, float maxW, int font, int maxLines)
        {
            if (maxLines < 1) maxLines = 1;
            if (maxLines > 7) maxLines = 7;
            int n = TakeWords(text);
            if (n <= 0) return text ?? "";
            if (n == 1) return _banWords[0];
            if (n > _banWordW.Length) return text ?? "";
            MeasureSpans(style, n, font);
            int use = 0;
            for (int k = 1; k <= maxLines && k <= n; k++)
            {
                PackLines(n, k);
                if (_banCost[k, n] <= maxW + 0.5f) { use = k; break; }
            }
            if (use < 1)
            {
                use = n < maxLines ? n : maxLines;
                PackLines(n, use);
            }
            return JoinPacked(n, use);
        }

        // Width of words [from, to) as one drawn row. Same CalcSize LineFits uses,
        // so a packed row cannot slip past the fit check on a short space guess.
        static void MeasureSpans(GUIStyle style, int n, int font)
        {
            int cap = _banWords.Length;
            if (_spanW.GetLength(0) < cap || _spanW.GetLength(1) < cap + 1)
                _spanW = new float[cap, cap + 1];
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++)
            {
                sb.Length = 0;
                for (int j = i; j < n; j++)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(_banWords[j]);
                    _spanW[i, j + 1] = LineWidth(style, sb.ToString(), font);
                }
            }
        }

        static int TakeWords(string text)
        {
            int n = 0;
            int i = 0;
            int len = text.Length;
            while (i < len)
            {
                while (i < len)
                {
                    char c = text[i];
                    if (c != ' ' && c != '\n' && c != '\r' && c != '\t') break;
                    i++;
                }
                if (i >= len) break;
                int j = i + 1;
                while (j < len)
                {
                    char c = text[j];
                    if (c == ' ' || c == '\n' || c == '\r' || c == '\t') break;
                    j++;
                }
                if (n >= _banWords.Length)
                {
                    var grown = new string[_banWords.Length * 2];
                    for (int k = 0; k < _banWords.Length; k++) grown[k] = _banWords[k];
                    _banWords = grown;
                    _banWordW = new float[_banWords.Length];
                    int rows = _banCost.GetLength(0);
                    _banCost = new float[rows, _banWords.Length + 1];
                    _banPrev = new int[rows, _banWords.Length + 1];
                }
                _banWords[n++] = text.Substring(i, j - i);
                i = j;
            }
            return n;
        }

        // cost[k, i] is the narrowest "widest row" covering the first i words in k rows.
        static void PackLines(int n, int lines)
        {
            int cap = _banCost.GetLength(1);
            if (n + 1 > cap) return;
            for (int k = 0; k <= lines; k++)
                for (int i = 0; i <= n; i++)
                {
                    _banCost[k, i] = 1e9f;
                    _banPrev[k, i] = 0;
                }
            _banCost[0, 0] = 0f;
            for (int k = 1; k <= lines; k++)
            {
                for (int i = k; i <= n; i++)
                {
                    float best = 1e9f;
                    int at = 0;
                    int p0 = k == 1 ? 0 : k - 1;
                    int p1 = k == 1 ? 0 : i - 1;
                    for (int p = p0; p <= p1; p++)
                    {
                        float prev = k == 1 ? 0f : _banCost[k - 1, p];
                        if (prev >= 1e8f) continue;
                        float row = _spanW[p, i];
                        float mx = row > prev ? row : prev;
                        if (mx < best) { best = mx; at = p; }
                    }
                    _banCost[k, i] = best;
                    _banPrev[k, i] = at;
                }
            }
        }

        static string JoinPacked(int n, int lines)
        {
            var start = new int[lines];
            int i = n;
            for (int k = lines; k >= 1; k--)
            {
                int p = _banPrev[k, i];
                start[k - 1] = p;
                i = p;
            }
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < lines; k++)
            {
                int a = start[k];
                int b = k + 1 < lines ? start[k + 1] : n;
                if (k > 0) sb.Append('\n');
                for (int w = a; w < b; w++)
                {
                    if (w > a) sb.Append(' ');
                    sb.Append(_banWords[w]);
                }
            }
            return sb.ToString();
        }

        // Splits a long sentence at the space nearest its middle. Short or
        // break-free text comes back unchanged. Explicit newlines are not this path.
        public static string BalanceTwoLines(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 26) return line;
            if (line.IndexOf('\n') >= 0) return line;
            int mid = line.Length / 2;
            int best = -1;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] != ' ') continue;
                if (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid)) best = i;
            }
            if (best <= 0 || best >= line.Length - 1) return line;
            return line.Substring(0, best) + "\n" + line.Substring(best + 1);
        }
    }
}
