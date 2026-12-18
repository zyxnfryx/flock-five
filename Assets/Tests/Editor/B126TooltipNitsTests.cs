#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;

namespace FlockFive.Editor
{
    public static class B126TooltipNitsTests
    {
        static readonly BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        static readonly BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[b126-tooltip-nits] PASS " + name + " " + detail);
                else
                {
                    fail++;
                    Debug.LogError("[b126-tooltip-nits] FAIL " + name + " " + detail);
                }
            }

            var winOn = typeof(PhoneArea).GetField("EditorWindowOn", Stat);
            var winW = typeof(PhoneArea).GetField("EditorWindowW", Stat);
            var winH = typeof(PhoneArea).GetField("EditorWindowH", Stat);
            var safeTop = typeof(PhoneArea).GetField("EditorSafeTop", Stat);
            var safeBot = typeof(PhoneArea).GetField("EditorSafeBottom", Stat);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null);
            int keepH = (int)winH.GetValue(null);
            float keepTop = (float)safeTop.GetValue(null);
            float keepBot = (float)safeBot.GetValue(null);
            float? keepFit = DeviceFit.TestWindow;
            // x, y: window. z, w: safe top / bottom in that window's pixels.
            var sizes = new[]
            {
                new Vector4(360, 780, 59, 34), new Vector4(402, 874, 59, 34),
                new Vector4(1206, 2622, 59, 34), new Vector4(820, 1180, 59, 34),
                new Vector4(1640, 2360, 118, 68),
                new Vector4(820, 1180, 0, 0), new Vector4(820, 1180, 24, 20),
            };
            try
            {
                foreach (var f in sizes)
                {
                    winOn.SetValue(null, true);
                    winW.SetValue(null, (int)f.x);
                    winH.SetValue(null, (int)f.y);
                    safeTop.SetValue(null, f.z);
                    safeBot.SetValue(null, f.w);
                    DeviceFit.TestWindow = PhoneArea.W / (float)PhoneArea.H;
                    string tag = f.x + "-" + f.z;
                    CheckDaily(Check, tag);
                    var safe = PhoneArea.Safe;
                    float fw = PhoneArea.W, fh = PhoneArea.H;
                    var plate = FlockFiveApp.TipFrame(fw, fh, safe, "poker.table");
                    if (f.x == 820 || f.x == 1640)
                    {
                        var cards = FlockFiveApp.PokerTableRow(fw, fh, safe);
                        var hand = FlockFiveApp.PokerHandRow(fw, fh, safe);
                        var deal = FlockFiveApp.PokerDealRect(fw, fh, safe);
                        int scale = TipPill.PointScale(fw, fh);
                        float gap = 4f * scale;
                        Check("bet-" + tag, plate.yMin >= Mathf.Max(cards.yMax, hand.yMax) + gap
                            && plate.yMax <= deal.yMin - gap && plate.height == scale * TipPill.Height(fh / scale)
                            && plate.xMin >= 0 && plate.xMax <= fw,
                            plate + " cards " + cards + " hand " + hand + " deal " + deal);
                    }
                    else
                    {
                        var flush = new Rect(0, 0, f.x, f.y);
                        var expected = f.x == 360 ? new Rect(14, 466, 332, 132)
                            : f.x == 402 ? new Rect(14, 529, 374, 144) : new Rect(42, 1587, 1122, 432);
                        var actual = FlockFiveApp.TipFrame(f.x, f.y, flush, "poker.table");
                        Check("phone-" + tag, actual == expected &&
                            plate == FlockFiveApp.TipFrame(f.x, f.y, safe, "poker.back"), actual.ToString());
                    }
                }
            }
            catch (System.Exception ex)
            {
                var inner = ex.InnerException ?? ex;
                Check("threw", false, inner.GetType().Name + " " + inner.Message);
            }
            finally
            {
                winOn.SetValue(null, keepOn);
                winW.SetValue(null, keepW);
                winH.SetValue(null, keepH);
                safeTop.SetValue(null, keepTop);
                safeBot.SetValue(null, keepBot);
                DeviceFit.TestWindow = keepFit;
            }
            if (fail != 0) throw new System.Exception("Tooltip failures: " + fail);
        }

        // b126 (Inspector b16cdf09): the 1206 press was judged on the painted fingertip skin, not
        // the pivot. Replay DrawGloveAt's transform (tip UV pivot, widen 1.07 / squash 0.88 at full
        // press, mirror, rotation) over the pressed curl texture and return the skin pixel furthest
        // along the finger direction, i.e. the painted fingertip.
        static Vector2 PaintedFingertip(Vector2 pivot, float ang, float dh, bool mirror)
        {
            var m = typeof(FlockFiveApp).GetMethod("CoachGloveCurl", Stat);
            var tex = (Texture2D)m.Invoke(null, new object[] { 1f });
            var px = tex.GetPixels32();
            int W = tex.width, H = tex.height;
            float tipU = (float)typeof(FlockFiveApp).GetField("_gloveTipU", Stat).GetValue(null);
            float tipV = (float)typeof(FlockFiveApp).GetField("_gloveTipV", Stat).GetValue(null);
            float dw = dh * W / H;
            float left = pivot.x - tipU * dw;
            float top = pivot.y - (1f - tipV) * dh;
            float sx = mirror ? -1.07f : 1.07f;
            float rad = ang * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            // Finger direction: texture up (0,-1) rotated by ang.
            var dir = new Vector2(sn, c); // fingertip side (verified: 1206 skin tip = leftmost skin)
            float best = float.MinValue;
            Vector2 tip = pivot;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                if (px[y * W + x].a < 128) continue;
                float gx = left + (x + 0.5f) / W * dw;
                float gy = top + (1f - (y + 0.5f) / H) * dh;
                float dx = (gx - pivot.x) * sx, dy = (gy - pivot.y) * 0.88f;
                var p = new Vector2(pivot.x + dx * c - dy * sn, pivot.y + dx * sn + dy * c);
                float proj = Vector2.Dot(p - pivot, dir);
                if (proj > best) { best = proj; tip = p; }
            }
            return tip;
        }

        static void CheckDaily(System.Action<string, bool, string> Check, string tag)
        {
            var go = new GameObject("b126-daily");
            try
            {
                AdPause.ResetForTest();
                GamePause.Reset();
                var app = go.AddComponent<FlockFiveApp>();
                var t = typeof(FlockFiveApp);
                float w = PhoneArea.W, h = PhoneArea.H;
                var safe = PhoneArea.Safe;
                var medal = FlockFiveApp.SettledRailIcon(w, h, safe, false, 0);
                var logo = FlockFiveApp.HomeLogoRect(w, h, safe);
                var ink = FlockFiveApp.HomeCoinInk(w, h, safe);
                var coach = t.GetMethod("CoachTapAt", Inst);
                var tickAct = t.GetMethod("TickGloveAct", Inst);
                var keepF = t.GetField("_dailyTapKeep", Inst);
                var actF = t.GetField("_gloveAct", Inst);
                var alphaF = t.GetField("_gloveAlpha", Inst);
                var visF = t.GetField("_gloveVis", Inst);
                var dismissedF = t.GetField("_gloveFadeDismissed", Inst);
                t.GetField("_coachTapOn", Inst).SetValue(app, false);
                t.GetField("_glovePhase", Inst).SetValue(app, 0f);
                t.GetField("_coachFade", Inst).SetValue(app, 1f);
                // Simulate arriving at Home Daily after a prior lesson dismissed the glove:
                // TickGloveAct + CoachTapAt must fade the hand back in so DrawCoachGlove paints it.
                dismissedF.SetValue(app, true);
                actF.SetValue(app, System.Enum.Parse(actF.FieldType, "Hidden"));
                alphaF.SetValue(app, 0f);
                visF.SetValue(app, false);
                float dh = FlockFiveApp.GloveDh(DeviceFit.Ui(w, h));
                Vector2 press = default, rest = default;
                bool clear = true;
                float maxDip = -1f, minDip = 2f;
                float maxAlpha = 0f, maxPaintedDip = -1f, minPaintedDip = 2f;
                int paintedFrames = 0;
                float ang = 0f;
                bool mirror = false;
                for (int i = 0; i < 40; i++)
                {
                    tickAct.Invoke(app, new object[] { 0.06f });
                    keepF.SetValue(app, ink);
                    coach.Invoke(app, new object[] { medal, logo, 0.06f, null });
                    var tip = (Vector2)t.GetField("_gloveShown", Inst).GetValue(app);
                    float dip = (float)t.GetField("_gloveHoldDip", Inst).GetValue(app);
                    float alpha = (float)alphaF.GetValue(app);
                    bool vis = (bool)visF.GetValue(app);
                    ang = (float)t.GetField("_gloveShownAng", Inst).GetValue(app);
                    mirror = (bool)t.GetField("_gloveMirror", Inst).GetValue(app);
                    var box = FlockFiveApp.GlovePaintedBox(tip, ang, dh, dip, mirror);
                    clear &= !box.Overlaps(ink) && !box.Overlaps(logo);
                    if (dip > maxDip) { maxDip = dip; press = tip; }
                    if (dip < minDip) { minDip = dip; rest = tip; }
                    if (alpha > maxAlpha) maxAlpha = alpha;
                    if (alpha >= 0.03f && vis)
                    {
                        paintedFrames++;
                        if (dip > maxPaintedDip) maxPaintedDip = dip;
                        if (dip < minPaintedDip) minPaintedDip = dip;
                    }
                }
                var restBox = FlockFiveApp.GlovePaintedBox(rest, ang, dh, 0f, mirror);
                var pressBox = FlockFiveApp.GlovePaintedBox(press, ang, dh, 1f, mirror);
                // The painted medal is the round art inside the rail rect (~0.89 of its half width);
                // Build 125 sat at 12 px on 360 (0.40R painted) and passed the rail-based 0.35 check.
                float disc = Mathf.Min(medal.width, medal.height) * 0.5f * FlockFiveApp.DailyPaintedRadius;
                float off = (press - medal.center).magnitude;
                var skinTip = PaintedFingertip(press, ang, dh, mirror);
                float skinOff = (skinTip - medal.center).magnitude;
                Check("full-press-" + tag, maxDip == 1f && off <= disc * 0.35f,
                    "tip " + press + " distance " + off + " radius " + disc + " angle " + ang);
                Check("rest-" + tag, minDip == 0f && (restBox.xMin >= medal.xMax - 0.6f
                    || ((rest - medal.center).magnitude >= disc && restBox.xMin >= medal.center.x + disc * 0.5f)),
                    restBox + " medal " + medal);
                Check("clear-" + tag, clear, restBox + " " + pressBox);
                if (Mathf.RoundToInt(w) == 1206 && Mathf.RoundToInt(h) == 2622)
                    Check("painted-tip-1206-" + tag, maxDip == 1f && skinOff <= disc * 0.15f,
                        "painted tip " + skinTip + " distance " + skinOff + " = " + (skinOff / disc).ToString("0.00") + "R radius " + disc);
                Check("visible-" + tag, maxAlpha >= 0.99f && paintedFrames >= 20
                    && minPaintedDip <= 0.05f && maxPaintedDip >= 0.95f,
                    "maxAlpha " + maxAlpha.ToString("0.00") + " painted " + paintedFrames
                    + " dip " + minPaintedDip.ToString("0.00") + ".." + maxPaintedDip.ToString("0.00"));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
#endif
