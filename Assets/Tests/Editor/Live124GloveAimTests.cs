#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;

namespace FlockFive.Editor
{
    // b125 (Brandon, live build 124 on iPhone, t444/t446 and the home "Tap Daily for a bonus!" step):
    //  - Garden pick-up: the glove sat out at the end of the limb and its fingertip stopped on the
    //    branch under the reds, so it never reached a bird.
    //  - Home Daily: the side poke seated the glove's box on the gift medal's edge, so the drawn
    //    fingertip stopped about a tenth of the glove short of the medal (59 px on 1206x2622).
    // Native 1206x2622 first (Brandon's phone), then the 402 / 360 point phones and 820.
    // These run the live CoachTapAt / CoachPlace paths and read the drawn fingertip.
    public static class Live124GloveAimTests
    {
        static readonly BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        static readonly BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[live124-glove-aim] PASS " + name + " " + detail);
                else
                {
                    fail++;
                    Debug.LogError("[live124-glove-aim] FAIL " + name + " " + detail);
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
                new Vector4(1206f, 2622f, 0f, 0f), new Vector4(1206f, 2622f, 186f, 102f),
                new Vector4(402f, 874f, 59f, 34f), new Vector4(360f, 780f, 47f, 34f), new Vector4(820f, 1180f, 24f, 20f),
            };
            // b125 (Inspector round 2): the Daily and Back pokes are also checked on the
            // inspection insets (59 / 34 on every phone), where the 360 Daily press missed.
            var pokeOnly = new[]
            {
                new Vector4(360f, 780f, 59f, 34f), new Vector4(820f, 1180f, 0f, 0f),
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
                    DeviceFit.TestWindow = PhoneArea.W / Mathf.Max(1f, PhoneArea.H);
                    string tag = ((int)f.x) + (f.x > 1000f && f.z > 0f ? "+safe" : "");
                    CheckDaily(Check, tag);
                    CheckBack(Check, tag);
                    CheckGardenPickup(Check, tag);
                }
                // b126: Brandon's phone is a 375x812-pt class (377 px wide screenshots), the
                // garden lesson with the dynamic-island and inspection insets, @1x and @3x.
                var brandon = new[]
                {
                    new Vector4(375f, 812f, 50f, 34f), new Vector4(375f, 812f, 59f, 34f),
                    new Vector4(377f, 816f, 59f, 34f), new Vector4(1125f, 2436f, 150f, 102f),
                };
                foreach (var f in brandon)
                {
                    winOn.SetValue(null, true);
                    winW.SetValue(null, (int)f.x);
                    winH.SetValue(null, (int)f.y);
                    safeTop.SetValue(null, f.z);
                    safeBot.SetValue(null, f.w);
                    DeviceFit.TestWindow = PhoneArea.W / Mathf.Max(1f, PhoneArea.H);
                    CheckGardenPickup(Check, ((int)f.x) + "x" + ((int)f.y) + "+safe" + ((int)f.z));
                }
                foreach (var f in pokeOnly)
                {
                    winOn.SetValue(null, true);
                    winW.SetValue(null, (int)f.x);
                    winH.SetValue(null, (int)f.y);
                    safeTop.SetValue(null, f.z);
                    safeBot.SetValue(null, f.w);
                    DeviceFit.TestWindow = PhoneArea.W / Mathf.Max(1f, PhoneArea.H);
                    string tag = ((int)f.x) + "+inset" + ((int)f.z);
                    CheckDaily(Check, tag);
                    CheckBack(Check, tag);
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
            Debug.Log(fail == 0 ? "[live124-glove-aim] ALL OK" : "[live124-glove-aim] FAILED " + fail);
        }

        // The live Daily lesson: CoachTapAt(SplashDailyRect, logo) with the coin ink as the keep-out.
        static void CheckDaily(System.Action<string, bool, string> Check, string tag)
        {
            var go = new GameObject("live124-daily");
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
                var keepF = t.GetField("_dailyTapKeep", Inst);
                t.GetField("_coachTapOn", Inst).SetValue(app, false);
                t.GetField("_glovePhase", Inst).SetValue(app, 0f);
                t.GetField("_coachFade", Inst).SetValue(app, 1f);
                float dh = FlockFiveApp.GloveDh(DeviceFit.Ui(w, h));
                Vector2 press = default, rest = default;
                float maxDip = -1f, minDip = 2f;
                float ang = 0f;
                bool mirror = false;
                for (int i = 0; i < 40; i++)
                {
                    keepF.SetValue(app, ink);
                    coach.Invoke(app, new object[] { medal, logo, 0.06f, null });
                    var tip = (Vector2)t.GetField("_gloveShown", Inst).GetValue(app);
                    float dip = (float)t.GetField("_gloveHoldDip", Inst).GetValue(app);
                    ang = (float)t.GetField("_gloveShownAng", Inst).GetValue(app);
                    mirror = (bool)t.GetField("_gloveMirror", Inst).GetValue(app);
                    if (dip > maxDip) { maxDip = dip; press = tip; }
                    if (dip < minDip) { minDip = dip; rest = tip; }
                }
                var restBox = FlockFiveApp.GlovePaintedBox(rest, ang, dh, 0f, mirror);
                var pressBox = FlockFiveApp.GlovePaintedBox(press, ang, dh, 1f, mirror);
                // The painted medal is the round art inside the rail rect.
                float disc = Mathf.Min(medal.width, medal.height) * 0.5f;
                float off = (press - medal.center).magnitude;
                // b125 (Inspector round 2, tightened from 0.85): the pressed fingertip is inside the
                // medal's inner circle (the brown disc inside the gold rim), not on the rim.
                bool onMedal = maxDip > 0.9f && off <= disc * InnerCircle;
                // The rest frame starts beside the gift: its box at the medal's edge, or (where
                // the coin amount crowds it, 360x780) its fingertip off the disc and the hand
                // clear of the gift's middle.
                bool restBeside = minDip < 0.1f && (restBox.xMin >= medal.xMax - 0.6f
                    || ((rest - medal.center).magnitude >= disc && restBox.xMin >= medal.center.x + disc * 0.5f));
                bool clear = !restBox.Overlaps(ink) && !pressBox.Overlaps(ink)
                    && !restBox.Overlaps(logo) && !pressBox.Overlaps(logo);
                string detail = "press " + press + " dip " + maxDip.ToString("0.00") + " rest " + rest
                    + " medal " + medal + " off " + off.ToString("0.0") + "/" + (disc * InnerCircle).ToString("0.0")
                    + " restBox " + restBox + " pressBox " + pressBox + " ink " + ink + " logo " + logo;
                Check("daily-fingertip-on-gift-" + tag, onMedal, detail);
                Check("daily-rest-beside-gift-" + tag, restBeside, detail);
                Check("daily-hand-off-coins-and-logo-" + tag, clear, detail);
                // b125 (Inspector round 3): the fingertip sits near the gift's middle on every
                // size, not just inside the inner circle (360 with the 59 pt inset was 0.52R).
                Check("daily-fingertip-near-middle-" + tag, off <= disc * FlockFiveApp.DailyNearCenter + 0.05f,
                    detail + " angle " + ang.ToString("0"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // Inside the gold rim. The rim is the outer fifth of the medal's radius.
        const float InnerCircle = 0.6f;

        // b125 (Inspector round 2 on 86c836cb): after the draw, the Back fingertip pressed 11-40 px
        // right of the back button and a tap there did nothing. The live TickPokerBackHint path:
        // CoachTapAt(back, CoachTapLabel(back)) with the one-shot center press.
        static void CheckBack(System.Action<string, bool, string> Check, string tag)
        {
            var go = new GameObject("live124-back");
            try
            {
                AdPause.ResetForTest();
                GamePause.Reset();
                var app = go.AddComponent<FlockFiveApp>();
                var t = typeof(FlockFiveApp);
                float w = PhoneArea.W, h = PhoneArea.H;
                var safe = PhoneArea.Safe;
                var back = FlockFiveApp.LayoutPokerChrome(w, h, safe, DeviceFit.Ui()).Back;
                var coach = t.GetMethod("CoachTapAt", Inst);
                var centerF = t.GetField("_pressCenter", Inst);
                t.GetField("_coachTapOn", Inst).SetValue(app, false);
                t.GetField("_glovePhase", Inst).SetValue(app, 0f);
                t.GetField("_coachFade", Inst).SetValue(app, 1f);
                float dh = FlockFiveApp.GloveDh(DeviceFit.Ui(w, h));
                Vector2 press = default, rest = default;
                float maxDip = -1f, minDip = 2f;
                float ang = 0f;
                bool mirror = false;
                for (int i = 0; i < 40; i++)
                {
                    centerF.SetValue(app, true);
                    coach.Invoke(app, new object[] { back, FlockFiveApp.CoachTapLabel(back), 0.06f, null });
                    var tip = (Vector2)t.GetField("_gloveShown", Inst).GetValue(app);
                    float dip = (float)t.GetField("_gloveHoldDip", Inst).GetValue(app);
                    ang = (float)t.GetField("_gloveShownAng", Inst).GetValue(app);
                    mirror = (bool)t.GetField("_gloveMirror", Inst).GetValue(app);
                    if (dip > maxDip) { maxDip = dip; press = tip; }
                    if (dip < minDip) { minDip = dip; rest = tip; }
                }
                var restBox = FlockFiveApp.GlovePaintedBox(rest, ang, dh, 0f, mirror);
                var pressBox = FlockFiveApp.GlovePaintedBox(press, ang, dh, 1f, mirror);
                float disc = Mathf.Min(back.width, back.height) * 0.5f;
                float off = (press - back.center).magnitude;
                // The pressed fingertip is on the button (the rect the tap tests), well inside it.
                bool onButton = maxDip > 0.9f && back.Contains(press) && off <= disc * InnerCircle;
                bool restBeside = minDip < 0.1f && !back.Contains(rest)
                    && (restBox.xMin >= back.xMax - 0.6f || restBox.xMax <= back.xMin + 0.6f);
                bool onGlass = pressBox.xMin >= -0.5f && pressBox.xMax <= w + 0.5f
                    && restBox.xMin >= -0.5f && restBox.xMax <= w + 0.5f
                    && pressBox.yMin >= -0.5f && restBox.yMin >= -0.5f;
                string detail = "press " + press + " dip " + maxDip.ToString("0.00") + " rest " + rest
                    + " back " + back + " off " + off.ToString("0.0") + "/" + (disc * InnerCircle).ToString("0.0")
                    + " restBox " + restBox + " pressBox " + pressBox;
                Check("back-fingertip-on-button-" + tag, onButton, detail);
                Check("back-rest-beside-button-" + tag, restBeside, detail);
                Check("back-hand-on-glass-" + tag, onGlass, detail);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // The live first-garden lesson (CoachAdvance then CoachPlace), three reds on the top-left limb.
        static void CheckGardenPickup(System.Action<string, bool, string> Check, string tag)
        {
            var go = new GameObject("live124-garden");
            var branchGo = new GameObject("live124-branch");
            var branch2Go = new GameObject("live124-branch2");
            var camGo = new GameObject("live124-cam");
            RenderTexture rt = null;
            try
            {
                AdPause.ResetForTest();
                GamePause.Reset();
                var app = go.AddComponent<FlockFiveApp>();
                var t = typeof(FlockFiveApp);
                var advance = t.GetMethod("CoachAdvance", Inst);
                var place = t.GetMethod("CoachPlace", Inst);
                var view = branchGo.AddComponent<BranchView>();
                view.FromRight = false;
                view.IsGift = false;
                var view2 = branch2Go.AddComponent<BranchView>();
                view2.FromRight = true;
                view2.IsGift = false;
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.nearClipPlane = -10f;
                cam.farClipPlane = 50f;
                cam.transform.position = new Vector3(0f, WorldBuilder.CamRestY, -10f);
                var board = new Board();
                var reds = new BranchState();
                for (int i = 0; i < 3; i++) reds.Birds.Add(new Bird(BirdColor.Ruby));
                var lone = new BranchState();
                lone.Birds.Add(new Bird(BirdColor.Ruby));
                board.Branches.Add(reds);
                board.Branches.Add(lone);
                t.GetField("_board", Inst).SetValue(app, board);
                t.GetField("_coach", Inst).SetValue(app, true);
                t.GetField("_coachMoves", Inst).SetValue(app, 0);
                t.GetField("_splash", Inst).SetValue(app, false);
                t.GetField("_sel", Inst).SetValue(app, -1);
                t.GetField("_cueHand", Inst).SetValue(app, false);
                t.GetField("_pestCue", Inst).SetValue(app, 0);
                t.GetField("_leafIntro", Inst).SetValue(app, false);
                t.GetField("_levelHive", Inst).SetValue(app, false);
                t.GetField("_coachFade", Inst).SetValue(app, 1f);
                float w = PhoneArea.W, h = PhoneArea.H;
                float window = w / Mathf.Max(1f, h);
                float want = DeviceFit.PlayAspect(window);
                cam.orthographicSize = WorldBuilder.CamOrtho;
                cam.aspect = want;
                if (window < want - 0.03f)
                {
                    float vh = window / want;
                    cam.rect = new Rect(0f, (1f - vh) * 0.5f, 1f, vh);
                }
                else cam.rect = new Rect(0f, 0f, 1f, 1f);
                rt = new RenderTexture(Mathf.Max(1, (int)w), Mathf.Max(1, (int)h), 0);
                rt.Create();
                cam.targetTexture = rt;
                var origin = FlockFiveApp.FirstGardenBranch(w, h);
                branchGo.transform.position = new Vector3(origin.x, origin.y, 0f);
                // The matching limb: right column, three rows (about 2.94 world) down. Same place the
                // live first garden puts branch 5 on 1206x2622, 402 and 360.
                var origin2 = new Vector2(-origin.x, origin.y - 2.94f);
                branch2Go.transform.position = new Vector3(origin2.x, origin2.y, 0f);
                t.GetField("_garden", Inst).SetValue(app, new WorldBuilder.Garden { Cam = cam, Branches = new[] { view, view2 } });
                t.GetField("_coachTapOn", Inst).SetValue(app, false);
                t.GetField("_coachTapFrame", Inst).SetValue(app, -1);
                t.GetField("_glovePhase", Inst).SetValue(app, 0f);
                t.GetField("_gloveDip", Inst).SetValue(app, 0f);
                t.GetField("_gloveHoldDip", Inst).SetValue(app, 0f);
                t.GetField("_tapSent", Inst).SetValue(app, false);
                t.GetField("_cueSpoken", Inst).SetValue(app, null);
                t.GetField("_cueLine", Inst).SetValue(app, null);
                t.GetField("_coachFrom", Inst).SetValue(app, -1);
                t.GetField("_coachTo", Inst).SetValue(app, -1);
                // Tip bird (seat 2) of the three reds. Its toes stand on the seat point.
                var seat = WorldBuilder.SeatLocal(2, false, false);
                var toeS = cam.WorldToScreenPoint(new Vector3(origin.x + seat.x, origin.y + seat.y, 0f));
                float toeY = h - toeS.y;
                float birdX = toeS.x;
                float ppu = FlockFiveApp.PlayPixelsPerWorld(w, h);
                var face = ProjectRect(FlockFiveApp.TipBirdFaceWorld(origin, false, false, 3, 3), cam, h);
                Vector2 full = default;
                float bestDip = -1f;
                bool showed = false;
                for (int frame = 0; frame < 30; frame++)
                {
                    int now = Time.frameCount;
                    int seated = (int)t.GetField("_coachTapFrame", Inst).GetValue(app);
                    bool on = (bool)t.GetField("_coachTapOn", Inst).GetValue(app);
                    if (on && seated == now)
                        t.GetField("_coachTapFrame", Inst).SetValue(app, now == 0 ? 1 : now - 1);
                    PlayClock.StepForTest(0.05f);
                    advance.Invoke(app, null);
                    place.Invoke(app, null);
                    if (!(bool)t.GetField("_gloveVis", Inst).GetValue(app)) continue;
                    showed = true;
                    bool hold = (bool)t.GetField("_gloveHoldPose", Inst).GetValue(app);
                    float dip = hold
                        ? (float)t.GetField("_gloveHoldDip", Inst).GetValue(app)
                        : (float)t.GetField("_gloveDip", Inst).GetValue(app);
                    if (dip >= bestDip)
                    {
                        bestDip = dip;
                        full = (Vector2)t.GetField("_gloveShown", Inst).GetValue(app);
                    }
                }
                // The painted index finger is a capsule around the fingertip line, half as thick
                // as the glove's tip reach (cap radius 13 + outline 11 of the 300 px glove).
                float dh = FlockFiveApp.GloveDh(DeviceFit.Ui(w, h));
                float half = dh * (24f / 300f);
                int k = TipPill.PointScale(w, h);
                float fingerTop = full.y - half;
                // Pressed, the finger has to reach up past the tip bird's toes (onto its feet and
                // belly), not lie on the branch under it. Build 124 had the whole finger below.
                bool reaches = showed && bestDip > 0.9f && fingerTop <= toeY - 1f * k;
                // And the fingertip stays on that bird, not out at the end of the limb.
                bool onBird = showed && Mathf.Abs(full.x - birdX) <= 0.30f * ppu;
                // Still under the beak (the face-visible rule from Inspector 262 is unchanged).
                bool underBeak = full.y > face.yMax;
                string detail = "tip " + full + " dip " + bestDip.ToString("0.00") + " fingerTop " + fingerTop.ToString("0.0")
                    + " toeY " + toeY.ToString("0.0") + " birdX " + birdX.ToString("0.0") + " ppu " + ppu.ToString("0.0")
                    + " face " + face + " vis " + showed;
                Check("garden-pickup-finger-reaches-bird-" + tag, reaches && underBeak, detail);
                Check("garden-pickup-fingertip-on-tip-bird-" + tag, onBird, detail);

                // Place step: pick the reds up (as a tap on the limb does), then the lesson cues the
                // lone red on the right limb. The pressed fingertip has to land on that bird.
                t.GetField("_sel", Inst).SetValue(app, 0);
                t.GetField("_coachTapOn", Inst).SetValue(app, false);
                t.GetField("_coachTapFrame", Inst).SetValue(app, -1);
                t.GetField("_glovePhase", Inst).SetValue(app, 0f);
                t.GetField("_gloveDip", Inst).SetValue(app, 0f);
                t.GetField("_gloveHoldDip", Inst).SetValue(app, 0f);
                t.GetField("_tapSent", Inst).SetValue(app, false);
                Vector2 pfull = default;
                float pbest = -1f;
                bool pshowed = false;
                for (int frame = 0; frame < 30; frame++)
                {
                    int now = Time.frameCount;
                    int seated = (int)t.GetField("_coachTapFrame", Inst).GetValue(app);
                    bool on = (bool)t.GetField("_coachTapOn", Inst).GetValue(app);
                    if (on && seated == now)
                        t.GetField("_coachTapFrame", Inst).SetValue(app, now == 0 ? 1 : now - 1);
                    PlayClock.StepForTest(0.05f);
                    advance.Invoke(app, null);
                    place.Invoke(app, null);
                    if (!(bool)t.GetField("_gloveVis", Inst).GetValue(app)) continue;
                    pshowed = true;
                    bool hold = (bool)t.GetField("_gloveHoldPose", Inst).GetValue(app);
                    float dip = hold
                        ? (float)t.GetField("_gloveHoldDip", Inst).GetValue(app)
                        : (float)t.GetField("_gloveDip", Inst).GetValue(app);
                    if (dip >= pbest)
                    {
                        pbest = dip;
                        pfull = (Vector2)t.GetField("_gloveShown", Inst).GetValue(app);
                    }
                }
                int cue = (int)t.GetField("_cueBranch", Inst).GetValue(app);
                var pbird = ProjectRect(FlockFiveApp.TipBirdsWorld(origin2, true, false, 1, 1), cam, h);
                var pface = ProjectRect(FlockFiveApp.TipBirdFaceWorld(origin2, true, false, 1, 1), cam, h);
                var pseat = WorldBuilder.SeatLocal(0, false, true);
                var ptoe = cam.WorldToScreenPoint(new Vector3(origin2.x + pseat.x, origin2.y + pseat.y, 0f));
                float pbirdX = ptoe.x;
                bool pOnBird = pshowed && cue == 1 && pbest > 0.9f && pbird.Contains(pfull)
                    && Mathf.Abs(pfull.x - pbirdX) <= 0.30f * ppu;
                bool pUnderBeak = pfull.y > pface.yMax;
                string pdetail = "tip " + pfull + " dip " + pbest.ToString("0.00") + " cue " + cue
                    + " bird " + pbird + " birdX " + pbirdX.ToString("0.0") + " ppu " + ppu.ToString("0.0")
                    + " face " + pface + " vis " + pshowed;
                Check("garden-place-fingertip-on-bird-" + tag, pOnBird, pdetail);
                Check("garden-place-tip-under-beak-" + tag, pshowed && pUnderBeak, pdetail);
            }
            finally
            {
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(branch2Go);
                UnityEngine.Object.DestroyImmediate(branchGo);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static Rect ProjectRect(Rect world, Camera cam, float screenH)
        {
            var a = cam.WorldToScreenPoint(new Vector3(world.xMin, world.yMax, 0f));
            var b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.yMin, 0f));
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x);
            float y0 = screenH - Mathf.Max(a.y, b.y);
            float y1 = screenH - Mathf.Min(a.y, b.y);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }
    }
}
#endif
