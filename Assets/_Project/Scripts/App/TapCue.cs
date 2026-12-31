using UnityEngine;

namespace FlockFive
{
    // b126 (Brandon, mockup D): the tap-to-continue cue. A tiny fingertip that taps the caption box's
    // bottom-right corner, no words. One shared helper: FlockFiveApp.KeepCaptionOnTop (the hook every
    // caption paint path calls with its final plate) asks ForCaption and draws via DrawAt.
    // The cue never changes the box: CueRect only reads the plate, and the plate is measured before it.
    // Shown only on tap-to-continue captions: CoachTap.AnyTap steps (any tap anywhere advances).
    // Required steps (glove on a target) and the Daily claim are excluded.
    public static class TapCue
    {
        // Sizes are fractions of the caption font px.
        public const float WidthEm = 0.30f;     // fingertip width
        public const float HeightEm = 0.50f;    // fingertip height (tip + short finger stub)
        public const float OutlineEm = 0.07f;   // dark outline, slightly thicker than the D sketch
        public const int OutlineMinPx = 3;
        // Tip anchor: inside the right edge, hanging past the bottom edge (part in, part out).
        public const float InsetRightEm = 0.45f;
        public const float HangBelowEm = 0.18f;
        // Tap: a short press every Period seconds. Dips DipEm, a faint touch mark shows while down.
        public const float Period = 1.4f;
        public const float PressFrac = 0.22f;
        public const float DipEm = 0.08f;
        public const float MarkAlpha = 0.28f;
        public const float MarkEm = 0.22f;

        // Caption plates do not draw the fingertip. Any tap still continues.
        public static bool ForCaption(string text)
        {
            // The fingertip's dark outline vanishes into a caption plate and the
            // white core (250,250,252) reads as a tick at the bottom-right.
            // Lightning, bees, and the rule tips all did this. Any tap still continues.
            return false;
        }

        public static int OutlinePx(int px) => Mathf.Max(OutlineMinPx, Mathf.RoundToInt(px * OutlineEm));

        // 0..1 press depth at time t.
        public static float Press(float t)
        {
            float u = Mathf.Repeat(t, Period) / Period;
            if (u >= PressFrac) return 0f;
            return Mathf.Sin(u / PressFrac * Mathf.PI);
        }

        // GUI rect (y down) of the fingertip for a plate. Reads the plate only.
        public static Rect CueRect(Rect plate, int px, float t)
        {
            float w = Mathf.Max(6f, px * WidthEm), h = Mathf.Max(10f, px * HeightEm);
            float tipX = plate.xMax - px * InsetRightEm;
            float tipY = plate.yMax + px * HangBelowEm + Press(t) * px * DipEm;
            return new Rect(tipX - w * 0.5f, tipY - h, w, h);
        }

        public static Rect MarkRect(Rect cue, int px)
        {
            float m = px * MarkEm;
            return new Rect(cue.center.x - m * 0.5f, cue.yMax - m * 0.25f, m, m * 0.4f);
        }

        static Texture2D _tex, _dot;
        static int _texW, _texH, _texO;

        // Fingertip: rounded tip at the bottom, straight stub up, white fill, dark outline.
        public static Texture2D Tex(int w, int h, int outline)
        {
            if (_tex != null && _texW == w && _texH == h && _texO == outline) return _tex;
            if (_tex != null) Object.DestroyImmediate(_tex);
            _tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "TapCueTip" };
            var px = new Color32[w * h];
            float r = w * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // texture y=0 is the bottom (the tip)
                    float cx = x + 0.5f - r, cy = y + 0.5f;
                    float d = cy < r ? Mathf.Sqrt(cx * cx + (cy - r) * (cy - r)) : Mathf.Abs(cx);
                    float edge = r - d;
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (edge > outline) c = new Color32(250, 250, 252, 255);
                    else if (edge > 0f) c = new Color32(28, 28, 36, 255);
                    px[y * w + x] = c;
                }
            _tex.SetPixels32(px);
            _tex.Apply(false, false);
            _texW = w; _texH = h; _texO = outline;
            return _tex;
        }

        static Texture2D Dot()
        {
            if (_dot != null) return _dot;
            const int n = 32;
            _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, name = "TapCueMark" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            _dot.SetPixels32(px); _dot.Apply(false, false);
            return _dot;
        }

        public static void DrawAt(Rect plate, int px, float fade, float t)
        {
            if (fade < 0.04f || px < 1) return;
            var r = CueRect(plate, px, t);
            var prev = GUI.color;
            float press = Press(t);
            if (press > 0.01f)
            {
                GUI.color = new Color(1f, 1f, 1f, MarkAlpha * press * fade);
                GUI.DrawTexture(MarkRect(r, px), Dot());
            }
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(r, Tex(Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height), OutlinePx(px)));
            GUI.color = prev;
        }
    }

    // Brandon: tap-wait captions (any tap, or the plate's own timer) get the
    // pointing glove, small, looping, under the words and clear of the step glove.
    // The white tick stays off. This cue does not change when a tap advances.
    public static class TapWaitGlove
    {
        public const float LoopSeconds = 1.6f;

        public static bool Shows(string shown)
        {
            if (string.IsNullOrEmpty(shown)) return false;
            foreach (CoachStep step in System.Enum.GetValues(typeof(CoachStep)))
            {
                if (!CoachTap.AnyTap(step)) continue;
                string cap = CoachTap.Caption(step);
                if (string.IsNullOrEmpty(cap)) continue;
                if (shown == cap || shown == cap.Replace("\n", " ")) return true;
                if (shown == CaptionLayout.HeadlineGap(cap)) return true;
            }
            return false;
        }

        // The keep-out for the whole loop. The drawn frame bobs inside it.
        // Anchored in the plate's left gutter, or above the plate when that
        // gutter is the words. It does not hang off the right end of the pill.
        public static Rect CueSlot(Rect text, Rect plate, Rect stepGlove, float screenW, float screenH)
        {
            if (text.width < 8f || text.height < 8f || screenW < 8f || screenH < 8f) return default;
            float s = DeviceFit.Ui(screenW, screenH);
            float dh = Mathf.Clamp(20f * s, 16f, 34f);
            float dw = dh * (220f / 300f);
            float bob = 4f;
            float gap = Mathf.Max(6f, 4f * s);
            float slotH = dh + bob * 2f;
            var seat = new Rect(plate.x + gap, text.center.y - slotH * 0.5f, dw, slotH);
            if (seat.xMax > text.xMin - 2f)
                seat = new Rect(plate.center.x - dw * 0.5f, plate.yMin - slotH - gap, dw, slotH);
            seat = Fit(seat, text, stepGlove, screenW, screenH, dw, gap);
            if (seat.width < 2f) return default;
            if (seat.Overlaps(text)) return default;
            if (stepGlove.width > 2f && seat.Overlaps(stepGlove)) return default;
            return seat;
        }

        static Rect Fit(Rect seat, Rect text, Rect stepGlove, float screenW, float screenH, float dw, float gap)
        {
            if (Blocked(seat, text, stepGlove))
                seat.x = text.xMin - dw - gap;
            if (Blocked(seat, text, stepGlove))
                seat = new Rect(text.xMin, text.yMin - seat.height - gap, seat.width, seat.height);
            if (seat.x < 4f) seat.x = 4f;
            if (seat.y < 4f) seat.y = 4f;
            if (seat.xMax > screenW - 4f) seat.x = screenW - 4f - seat.width;
            if (seat.yMax > screenH - 4f) seat.y = screenH - 4f - seat.height;
            if (Blocked(seat, text, stepGlove)) return default;
            return seat;
        }

        static bool Blocked(Rect seat, Rect text, Rect stepGlove)
        {
            if (seat.Overlaps(text)) return true;
            return stepGlove.width > 2f && seat.Overlaps(stepGlove);
        }

        // One gentle bob inside the slot. The fingertip never leaves the keep-out.
        public static Rect Frame(Rect slot, float time)
        {
            if (slot.width < 2f) return default;
            float bob = 3f;
            float u = Mathf.Sin(time / LoopSeconds * Mathf.PI * 2f);
            float y = slot.y + bob + u * bob;
            return new Rect(slot.x, y, slot.width, Mathf.Max(8f, slot.height - bob * 2f));
        }

        public static float Dip(float time)
        {
            float u = Mathf.Repeat(time, LoopSeconds) / LoopSeconds;
            return 0.12f + 0.2f * Mathf.Sin(u * Mathf.PI);
        }
    }

    // b126 (Brandon t489): tap-to-dismiss plates show a small hummingbird in the
    // plate's bottom-right corner, not a tiny glove. Required-action tips (a glove
    // on a target) do not draw this icon.
    public static class DismissBird
    {
        // b126 (Brandon, TF125 review): the first ruby bird was too small and dark on the
        // black plate to notice. About 30 pt, gold art, and a soft cream halo behind it.
        public const float SizeEm = 1.15f;
        public const float SizeMinPx = 28f;
        public const float SizeMaxPx = 32f;
        public const float HaloGrow = 0.45f;
        public const float GapEm = 0.22f;
        public const float BobPx = 1.6f;
        public const float BobSeconds = 1.5f;

        public static bool Shows(string shown)
        {
            if (string.IsNullOrEmpty(shown)) return false;
            foreach (CoachStep step in System.Enum.GetValues(typeof(CoachStep)))
            {
                if (!CoachTap.AnyTap(step)) continue;
                string cap = CoachTap.Caption(step);
                if (string.IsNullOrEmpty(cap)) continue;
                if (shown == cap || shown == cap.Replace("\n", " ")) return true;
                if (shown == CaptionLayout.HeadlineGap(cap)) return true;
            }
            return false;
        }

        public static float Size(int px)
        {
            float s = Mathf.Clamp(px * SizeEm, SizeMinPx, SizeMaxPx);
            return s;
        }

        // Production word boxes often fill the plate's height. The ink is
        // centered, so this tightens a tall box to the written lines.
        public static Rect InkBox(Rect text, int px)
        {
            if (text.width < 2f || text.height < 2f) return text;
            float line = Mathf.Max(12f, px * 1.2f);
            if (text.height <= line * 2.6f) return text;
            float inkH = Mathf.Min(text.height, Mathf.Max(line * 1.8f, text.height * 0.52f));
            return new Rect(text.x, text.center.y - inkH * 0.5f, text.width, inkH);
        }

        // Bottom-right inside the plate. Shrinks toward SizeMin to stay on the
        // plate; never returns an empty slot when the plate can hold SizeMin.
        // FitText then insets the words so the corner is not cramped.
        public static Rect IconRect(Rect plate, Rect text, int px)
        {
            if (plate.width < 16f || plate.height < 16f) return default;
            float inset = 2f;
            float size = Size(px);
            float room = Mathf.Min(plate.width - inset * 2f, plate.height - inset * 2f);
            if (room < SizeMinPx - 0.5f)
            {
                inset = 1f;
                room = Mathf.Min(plate.width - inset * 2f, plate.height - inset * 2f);
                if (room < SizeMinPx - 0.5f) return default;
            }
            if (size > room) size = room;
            var ink = InkBox(text, px);
            // Prefer the existing bottom or right pad when that already clears the ink.
            float gap = Mathf.Max(4f, px * GapEm);
            if (ink.width > 2f && ink.height > 2f)
            {
                float below = plate.yMax - inset - ink.yMax;
                float beside = plate.xMax - inset - ink.xMax;
                float fit = size;
                if (below >= SizeMinPx && below < fit) fit = below;
                else if (beside >= SizeMinPx && beside < fit) fit = beside;
                if (fit >= SizeMinPx - 0.5f) size = fit;
            }
            var r = new Rect(plate.xMax - inset - size, plate.yMax - inset - size, size, size);
            return r;
        }

        // Garden 3 fire plate: the gold bird sits under the second caption line,
        // centered on the words, instead of the shared lower-right corner.
        public static float CaptionInkHeight(int px, string shown)
        {
            float line = Mathf.Max(12f, px * 1.2f);
            if (CaptionLayout.IsFireLine(shown))
                return line * 2f + line * CaptionLayout.FireGapKeep;
            int rows = 1;
            if (!string.IsNullOrEmpty(shown))
            {
                rows = 0;
                var parts = shown.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i].Length > 0) rows++;
                if (rows < 1) rows = 1;
            }
            return line * rows;
        }

        public static float CaptionInkBottom(Rect text, int px, string shown)
        {
            float inkH = CaptionInkHeight(px, shown);
            if (inkH > text.height) inkH = text.height;
            return text.center.y + inkH * 0.5f;
        }

        public static Rect UnderCaption(Rect plate, Rect text, int px, string shown)
        {
            if (plate.width < 16f || plate.height < 16f) return default;
            float inset = 2f;
            float size = Size(px);
            float room = Mathf.Min(plate.width - inset * 2f, plate.height - inset * 2f);
            if (room < SizeMinPx - 0.5f)
            {
                inset = 1f;
                room = Mathf.Min(plate.width - inset * 2f, plate.height - inset * 2f);
                if (room < SizeMinPx - 0.5f) return default;
            }
            if (size > room) size = room;
            float gap = Mathf.Max(4f, px * GapEm);
            float x = plate.center.x - size * 0.5f;
            if (text.width > 2f) x = text.center.x - size * 0.5f;
            if (x < plate.x + inset) x = plate.x + inset;
            if (x + size > plate.xMax - inset) x = plate.xMax - inset - size;
            float y = CaptionInkBottom(text, px, shown) + gap;
            if (y + size > plate.yMax - inset) y = plate.yMax - inset - size;
            if (y < plate.y + inset) y = plate.y + inset;
            return new Rect(x, y, size, size);
        }

        // Keep the second line clear of the bird without shrinking the plate.
        // Words stay MiddleCenter, so a shorter box lifts the ink.
        public static Rect LiftForUnderBird(Rect words, Rect plate, int px, string shown)
        {
            if (words.width < 2f || plate.height < 16f) return words;
            var slot = UnderCaption(plate, words, px, shown);
            if (slot.width < 2f) return words;
            float gap = Mathf.Max(4f, px * GapEm);
            float inkBottom = CaptionInkBottom(words, px, shown);
            if (inkBottom + gap <= slot.y + 0.5f) return words;
            float overflow = inkBottom + gap - slot.y;
            float nextH = words.height - overflow * 2f;
            float minH = CaptionInkHeight(px, shown) + 4f;
            if (nextH < minH) nextH = minH;
            if (nextH >= words.height - 0.5f) return words;
            return new Rect(words.x, plate.y, words.width, nextH);
        }

        // Inset the words so they stay clear of the corner icon.
        public static Rect FitText(Rect text, Rect slot, int px)
        {
            if (text.width < 2f || slot.width < 2f) return text;
            float gap = Mathf.Max(4f, px * GapEm);
            if (!text.Overlaps(new Rect(slot.x - gap, slot.y - gap, slot.width + gap, slot.height + gap)))
                return text;
            float newW = slot.x - gap - text.x;
            if (newW >= 48f && newW < text.width)
                return new Rect(text.x, text.y, newW, text.height);
            float newH = slot.y - gap - text.y;
            if (newH >= 16f && newH < text.height)
                return new Rect(text.x, text.y, text.width, newH);
            if (newW > 8f && newW < text.width)
                return new Rect(text.x, text.y, newW, text.height);
            if (newH > 8f && newH < text.height)
                return new Rect(text.x, text.y, text.width, newH);
            return text;
        }

        // b126: the broken words are single lines; narrowing their box clips letters
        // ("ows with bows"). When the widest written line would touch the corner bird,
        // slide the box left (never narrower) so every letter stays on the plate.
        // Returns false when the plate has no room, so the caller can fall back to FitText.
        public static bool Nudge(Rect words, Rect slot, Rect plate, int px, float inkW, int lines, out Rect fitted, out float deficit)
        {
            fitted = words;
            deficit = 0f;
            if (words.width < 2f || slot.width < 2f || inkW < 2f) return false;
            float gap = Mathf.Max(4f, px * GapEm);
            float lineH = px * 1.2f;
            float inkBottom = words.center.y + lineH * Mathf.Max(1, lines) * 0.5f;
            if (inkBottom <= slot.y - gap * 0.5f) return true;
            float inkRight = words.center.x + inkW * 0.5f;
            float limit = slot.x - gap;
            if (inkRight <= limit) return true;
            float shift = inkRight - limit;
            float inkLeft = words.center.x - inkW * 0.5f - shift;
            if (inkLeft < plate.x + 6f) { deficit = plate.x + 6f - inkLeft; return false; }
            fitted = new Rect(words.x - shift, words.y, words.width, words.height);
            return true;
        }

        public static Rect Frame(Rect slot, float time)
        {
            if (slot.width < 2f) return default;
            float bob = Mathf.Sin(time / BobSeconds * Mathf.PI * 2f) * BobPx;
            float y = slot.y + bob;
            if (y < slot.y - BobPx) y = slot.y - BobPx;
            if (y + slot.height > slot.yMax + BobPx) y = slot.yMax + BobPx - slot.height;
            return new Rect(slot.x, y, slot.width, slot.height);
        }

        public static Sprite Sprite() => SpriteCatalog.Bird(BirdColor.Gold);

        public static void DrawAt(string shown, Rect text, Rect plate, int px, float fade, float time)
        {
            if (fade < 0.04f || !Shows(shown)) return;
            var slot = CaptionLayout.IsFireLine(shown) ? UnderCaption(plate, text, px, shown) : IconRect(plate, text, px);
            var frame = Frame(slot, time);
            if (frame.width < 2f) return;
            var spr = Sprite();
            if (spr == null || spr.texture == null) return;
            var prev = GUI.color;
            // Soft cream halo first, kept inside the plate so it never spills onto the art.
            var glow = CardArt.GlowTex();
            if (glow != null)
            {
                float g = frame.width * HaloGrow;
                var halo = new Rect(frame.x - g, frame.y - g, frame.width + g * 2f, frame.height + g * 2f);
                float x0 = Mathf.Max(halo.x, plate.x + 1f), y0 = Mathf.Max(halo.y, plate.y + 1f);
                float x1 = Mathf.Min(halo.xMax, plate.xMax - 1f), y1 = Mathf.Min(halo.yMax, plate.yMax - 1f);
                if (x1 > x0 && y1 > y0)
                {
                    GUI.color = new Color(1f, 0.95f, 0.70f, fade);
                    var hr = Rect.MinMaxRect(x0, y0, x1, y1);
                    GUI.DrawTexture(hr, glow, ScaleMode.StretchToFill, true);
                    GUI.DrawTexture(hr, glow, ScaleMode.StretchToFill, true);
                }
            }
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(frame, spr.texture, ScaleMode.ScaleToFit, true);
            GUI.color = prev;
        }
    }
}
