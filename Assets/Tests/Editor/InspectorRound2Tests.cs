#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEngine;

namespace FlockFive.Editor
{
    // b125 (Tutorial Inspector, round 2 on PR #278):
    //  - The crowns tip after Nice! on Level 1 stayed invisible on iPad: its fade-in only ran
    //    in the paused tick, and the heal released that pause first.
    //  - The Level 2 start tip showed for about half a second over the leaf wipe.
    //  - "Tap to claim!" sat on the Daily card's Claim flower on every phone.
    //  - The trophy count badge hung out under the hold plate.
    //  - A dev-only ?forceWelcome=1 opens the $1,000 welcome card from a fresh state.
    // Round 3 (on e3d0d1ab):
    //  - Claim on the Daily wheel was swallowed as home-gate for 30 s to 3 min: a carried
    //    level-exit press whose release was missed held the gate shut. A new press on a later
    //    frame now ends the carry, so Claim is honored right after the wheel appears.
    //  - On 820 "Tap to claim!" sits in the floor band, below the wheel and Claim.
    //  - The crowns rule tip keeps its two authored rows on phones (360 wrapped to three).
    public static class InspectorRound2Tests
    {
        static readonly BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[inspector-r2] PASS " + name + " " + detail);
                else
                {
                    fail++;
                    Debug.LogError("[inspector-r2] FAIL " + name + " " + detail);
                }
            }
            try
            {
                SourceChecks(Check);
                ClaimBandChecks(Check);
                HomeGateChecks(Check);
                CrownsRowChecks(Check);
            }
            catch (System.Exception ex)
            {
                var inner = ex.InnerException ?? ex;
                Check("threw", false, inner.GetType().Name + " " + inner.Message);
            }
            Debug.Log(fail == 0 ? "[inspector-r2] ALL OK" : "[inspector-r2] FAILED " + fail);
        }

        static void SourceChecks(System.Action<string, bool, string> Check)
        {
            const string dir = "Assets/_Project/Scripts/App/";
            string app = File.ReadAllText(dir + "FlockFiveApp.cs");
            string tips = File.ReadAllText(dir + "FlockFiveApp.RuleTips.cs");
            string settings = File.ReadAllText(dir + "FlockFiveApp.Settings.cs");
            string fives = File.ReadAllText(dir + "FlockFiveApp.FivesBoard.cs");

            int fade = app.IndexOf("RuleTipFadeTick();");
            int hold = fade < 0 ? -1 : app.IndexOf("if (TickRuleHold()) return;", fade);
            Check("crowns-fade-unpaused", fade >= 0 && hold > fade && hold - fade < 400,
                "fade " + fade + " hold " + hold);
            Check("crowns-fade-body", tips.Contains("void RuleTipFadeTick()")
                && tips.Contains("_coachFade = Mathf.Min(1f, _coachFade + AdPause.UnscaledDelta / TipPill.FadeIn)"), "body");

            int adv = tips.IndexOf("bool RuleTipAdvance(");
            int rainbow = adv < 0 ? -1 : tips.IndexOf("if (PressRainbow.StageHeld()) return false;", adv);
            Check("l2-tip-waits-wipe", adv >= 0 && rainbow > adv && rainbow - adv < 2500, "adv " + adv + " gate " + rainbow);

            int pill = fives.IndexOf("GUI.DrawTexture(pill, FivesPillTex()");
            int skip = fives.IndexOf("if (PokerHoldTipUp())");
            Check("trophy-badge-sits-out-hold", skip >= 0 && pill > skip, "skip " + skip + " pill " + pill);

            int guard = settings.IndexOf("#if UNITY_WEBGL && DEVELOPMENT_BUILD");
            int body = settings.IndexOf("void MaybeDevForceWelcome()");
            int end = body < 0 ? -1 : settings.IndexOf("#endif", body);
            int lastIf = body < 0 ? -1 : settings.LastIndexOf("#if", body);
            Check("welcome-trigger-dev-only", guard >= 0 && body > guard && end > body
                && lastIf == settings.LastIndexOf("#if UNITY_WEBGL && DEVELOPMENT_BUILD", body), "guard " + guard + " body " + body);
            int call = app.IndexOf("MaybeDevForceWelcome();");
            int callIf = call < 0 ? -1 : app.LastIndexOf("#if", call);
            int callEnd = call < 0 ? -1 : app.LastIndexOf("#endif", call);
            Check("welcome-call-dev-only", call >= 0 && callIf > callEnd
                && app.Substring(callIf, 36) == "#if UNITY_WEBGL && DEVELOPMENT_BUILD", "call " + call);
            Check("welcome-trigger-real-path", settings.Contains("OfferWelcome();")
                && !settings.Contains("_welcomeOpen = true"), "OfferWelcome");
            Check("welcome-url", DevLevelSkip.ForceWelcomeFromUrl("http://h/?forceWelcome=1")
                && !DevLevelSkip.ForceWelcomeFromUrl("http://h/?forceWelcome=0")
                && !DevLevelSkip.ForceWelcomeFromUrl("http://h/"), "parse");
        }

        // The claim plate stays off the Claim word (upper half of the flower) on every phone.
        static void ClaimBandChecks(System.Action<string, bool, string> Check)
        {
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
            var t = typeof(FlockFiveApp);
            var layM = t.GetMethod("DailyLayout", Stat, null,
                new[] { typeof(float), typeof(Rect).MakeByRefType(), typeof(Rect).MakeByRefType(),
                    typeof(Rect).MakeByRefType(), typeof(float).MakeByRefType() }, null);
            var sizes = new[]
            {
                new Vector4(1206f, 2622f, 0f, 0f), new Vector4(1206f, 2622f, 186f, 102f),
                new Vector4(1206f, 2622f, 59f, 34f), new Vector4(402f, 874f, 59f, 34f),
                new Vector4(360f, 780f, 47f, 34f), new Vector4(360f, 780f, 59f, 34f),
                // Round 3: the 820 plate covered the wheel's top wedge and pointer.
                new Vector4(820f, 1180f, 24f, 20f), new Vector4(820f, 1180f, 0f, 0f),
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
                    string tag = ((int)f.x) + "+" + ((int)f.z) + "/" + ((int)f.w);
                    float w = PhoneArea.W, h = PhoneArea.H;
                    // The painted plate: TipFrame lays a native screen out in points and scales back.
                    var band = FlockFiveApp.TipFrame(w, h, PhoneArea.Safe, "daily.claim");
                    var args = new object[] { DeviceFit.Ui(), null, null, null, 0f };
                    layM.Invoke(null, args);
                    var flower = (Rect)args[2];
                    var card = (Rect)args[1];
                    var word = new Rect(flower.x, flower.y, flower.width, flower.height * FlockFiveApp.ClaimWordShare);
                    Debug.Log("[inspector-r2] INFO " + tag + " band " + band + " card " + card + " flower " + flower);
                    Check("claim-plate-off-claim-" + tag, flower.width > 2f && !band.Overlaps(word),
                        "band " + band + " flower " + flower);
                    // Off the wheel too: 209cee9d seated the 1206 plate over the wheel (card in
                    // pixels against a field in points).
                    Check("claim-plate-off-card-" + tag, !band.Overlaps(card), "band " + band + " card " + card);
                    Check("claim-plate-on-glass-" + tag, band.y >= 0f && band.yMax <= h, "band " + band + " h " + h);
                }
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
        }

        // Round 3: a Claim tap right after the Daily wheel appears is honored, even when the
        // level-exit press the gate carried never reported a matching release.
        static void HomeGateChecks(System.Action<string, bool, string> Check)
        {
            const string dir = "Assets/_Project/Scripts/App/";
            string app = File.ReadAllText(dir + "FlockFiveApp.cs");
            Check("home-gate-callers-pass-frame",
                app.Contains("HomeGateAllows(ref _app._homeGate, down, up, id, Time.frameCount)")
                && app.Contains("HomeGateAllows(ref _homeGate, down, release, id, Time.frameCount)"), "callers");

            int now = Time.frameCount;
            // A carried touch (id 4) whose release was missed. The wheel is up; Claim is tapped
            // (touch 7) a frame later.
            var g = FlockFiveApp.BeginHomeGate(true, 4);
            g.ArmedFrame = now - 1;
            bool downOk = FlockFiveApp.HomeGateAllows(ref g, true, false, 7, now);
            bool upOk = FlockFiveApp.HomeGateAllows(ref g, false, true, 7, now);
            Check("claim-tap-after-missed-release", downOk && upOk && !g.CarryHeld && g.FreshDown && g.FreshId == 7,
                "down " + downOk + " up " + upOk + " carry " + g.CarryHeld + " fresh " + g.FreshDown + "/" + g.FreshId);

            // The same finger tapping again (id 4) is also a new press on a later frame.
            g = FlockFiveApp.BeginHomeGate(true, 4);
            g.ArmedFrame = now - 1;
            bool sameOk = FlockFiveApp.HomeGateAllows(ref g, true, false, 4, now);
            Check("claim-tap-same-finger-later-frame", sameOk && !g.CarryHeld && g.FreshDown, "ok " + sameOk);

            // Unchanged: on the frame the gate opened, the carried press is still swallowed.
            g = FlockFiveApp.BeginHomeGate(true, 4);
            g.ArmedFrame = now;
            bool sameFrame = FlockFiveApp.HomeGateAllows(ref g, true, false, 4, now);
            Check("carry-swallowed-on-open-frame", !sameFrame && g.CarryHeld, "ok " + sameFrame + " carry " + g.CarryHeld);

            // Unchanged: a release that does not match the carry keeps it; only a later press ends it.
            g = FlockFiveApp.BeginHomeGate(true, 4);
            g.ArmedFrame = now - 1;
            bool mouseUp = FlockFiveApp.HomeGateAllows(ref g, false, true, PlayPointer.MouseId, now);
            bool held = g.CarryHeld;
            bool next = FlockFiveApp.HomeGateAllows(ref g, true, false, 9, now);
            Check("mismatched-up-keeps-carry-until-new-press", !mouseUp && held && next && !g.CarryHeld,
                "up " + mouseUp + " held " + held + " next " + next);

            // Unchanged: no carry means the first fresh down opens the gate.
            g = FlockFiveApp.BeginHomeGate(false, 0);
            bool fresh = FlockFiveApp.HomeGateAllows(ref g, true, false, 3, now);
            Check("no-carry-fresh-down", fresh && g.FreshDown, "ok " + fresh);

            // Live: the home GUI path (TakeGuiPointer) with a Claim-like tap a frame after the gate opened.
            var winOn = typeof(PhoneArea).GetField("EditorWindowOn", Stat);
            var winW = typeof(PhoneArea).GetField("EditorWindowW", Stat);
            var winH = typeof(PhoneArea).GetField("EditorWindowH", Stat);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null);
            int keepH = (int)winH.GetValue(null);
            float? keepFit = DeviceFit.TestWindow;
            var go = new GameObject("r3-home-gate");
            const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
            try
            {
                winOn.SetValue(null, true);
                winW.SetValue(null, 402);
                winH.SetValue(null, 874);
                DeviceFit.TestWindow = PhoneArea.W / Mathf.Max(1f, PhoneArea.H);
                AdPause.ResetForTest();
                GamePause.Reset();
                var a = go.AddComponent<FlockFiveApp>();
                var t = typeof(FlockFiveApp);
                var gate = t.GetField("_homeGate", Inst);
                var home = t.GetField("_home", Inst);
                t.GetField("_splash", Inst).SetValue(a, true);
                home.SetValue(a, System.Enum.ToObject(home.FieldType, 0));
                var take = t.GetMethod("TakeGuiPointer", Inst);
                var who = t.GetField("_tapWho", Inst);
                var at = new Vector2(PhoneArea.W * 0.5f, PhoneArea.H * 0.62f);
                string Tap(int armed, bool up)
                {
                    FlockFiveApp.EditorPointerInject = new FlockFiveApp.EditorPointer { On = true, Down = !up, Up = up, Id = 7, Window = at };
                    take.Invoke(a, null);
                    FlockFiveApp.EditorPointerInject = default;
                    return (string)who.GetValue(a) ?? "";
                }
                var live = FlockFiveApp.BeginHomeGate(true, 4);
                live.ArmedFrame = now - 1;
                gate.SetValue(a, live);
                string downWho = Tap(now - 1, false);
                var mid = (FlockFiveApp.HomeGate)gate.GetValue(a);
                string upWho = Tap(now - 1, true);
                Check("live-claim-tap-not-home-gate", downWho != "home-gate" && upWho != "home-gate" && !mid.CarryHeld && mid.FreshDown,
                    "down " + downWho + " up " + upWho + " carry " + mid.CarryHeld + " fresh " + mid.FreshDown);
                // Control: on the frame the gate opened, the carried press is still home-gate.
                live = FlockFiveApp.BeginHomeGate(true, 7);
                live.ArmedFrame = now;
                gate.SetValue(a, live);
                string ctrl = Tap(now, false);
                Check("live-open-frame-still-gated", ctrl == "home-gate", "who " + ctrl);
            }
            finally
            {
                FlockFiveApp.EditorPointerInject = default;
                UnityEngine.Object.DestroyImmediate(go);
                winOn.SetValue(null, keepOn);
                winW.SetValue(null, keepW);
                winH.SetValue(null, keepH);
                DeviceFit.TestWindow = keepFit;
            }
        }

        // The crowns tip paints its two authored rows, whole, at the tip's own size.
        static void CrownsRowChecks(System.Action<string, bool, string> Check)
        {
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
            var sizes = new[]
            {
                new Vector4(360f, 780f, 59f, 34f), new Vector4(360f, 780f, 47f, 34f), new Vector4(402f, 874f, 59f, 34f),
                new Vector4(1206f, 2622f, 59f, 34f), new Vector4(820f, 1180f, 24f, 20f),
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
                    string tag = ((int)f.x) + "+" + ((int)f.z) + "/" + ((int)f.w);
                    float w = PhoneArea.W, h = PhoneArea.H;
                    var safe = PhoneArea.Safe;
                    const string spot = "coach.rule";
                    string text = RuleTips.KitLine;
                    var st = FlockFiveApp.CoachCaptionStyle();
                    var pill = FlockFiveApp.GrowTipPlate(FlockFiveApp.PaintTipRect(w, h, safe, spot), w, h, safe, spot, text);
                    int k = TipPill.PointScale(w, h);
                    int cap = FlockFiveApp.TipCap(w, h, safe, spot);
                    float col = TipPill.InnerWidth(pill, FlockFiveApp.TipTextPad(w, h, safe, spot));
                    float open = FlockFiveApp.RuleTipColumn(st, text, pill, col, cap, k);
                    int px = TipPill.PaintSize(st, text, open, cap, out string shown);
                    bool edge = (pill.width - open) * 0.5f >= FlockFiveApp.RuleTipMinPad * k - 0.01f;
                    Check("crowns-two-authored-rows-" + tag, shown == text && px == cap && edge,
                        "shown [" + shown.Replace("\n", "|") + "] px " + px + "/" + cap + " col " + col + " open " + open + " pill " + pill);
                }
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
        }
    }
}
#endif
