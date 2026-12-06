#if UNITY_EDITOR
using UnityEngine;

namespace FlockFive.Editor
{
    // b125 (Brandon, build 124 live iPhone): the home greet / closer-look glove stopped on the
    // cake beside the bird. The fingertip is now seated on the bird, at point and native sizes.
    public static class HomeGloveBirdTests
    {
        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[home-glove-bird] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[home-glove-bird] FAIL " + name + " " + detail);
                }
            }

            var wins = new[]
            {
                new Vector2(402f, 874f), new Vector2(360f, 780f), new Vector2(412f, 915f), new Vector2(664f, 1180f),
                new Vector2(1206f, 2622f), new Vector2(1179f, 2556f), new Vector2(1080f, 2400f),
            };
            float? keep = DeviceFit.TestWindow;
            try
            {
                var bad = new System.Text.StringBuilder();
                var notCenter = new System.Text.StringBuilder();
                var info = new System.Text.StringBuilder();
                for (int i = 0; i < wins.Length; i++)
                {
                    float w = wins[i].x, h = wins[i].y;
                    DeviceFit.TestWindow = w / h;
                    float s = DeviceFit.Ui(w, h);
                    // The home bird square at its usual size class (icon about 76 px a UI unit).
                    float icon = 76f * s;
                    var drawn = new Rect(w * 0.62f - icon * 0.5f, h * 0.55f - icon * 0.5f, icon, icon);
                    var t = FlockFiveApp.HomeBirdPokeTarget(drawn, w, h);
                    float reach = FlockFiveApp.CoachTapReach(w, h);
                    // CoachTapAt puts the glove's deepest dip on the target edge; the fingertip
                    // is reach inside that, from either side.
                    float tipFromLeft = t.xMin - 0.05f - reach;
                    float tipFromRight = t.xMax + 0.05f + reach;
                    float margin = drawn.width * 0.15f;
                    // Round 2: the target is a 2 px band one reach right of center, so the left-side
                    // fingertip is on the bird's center. (Was: the target centered on the square.)
                    bool inside = drawn.Contains(t.center) && t.xMin >= drawn.xMin && t.xMax <= drawn.xMax
                        && Mathf.Abs(t.center.y - drawn.center.y) < 0.5f
                        && Mathf.Abs(tipFromLeft - drawn.center.x) <= 1.5f
                        && tipFromRight <= drawn.xMax;
                    // Inside the bird square, and at least a margin in unless the square is too small
                    // for the glove's reach (then the target is the 8 px center).
                    bool centered = t.width <= 8.01f;
                    bool onBody = tipFromLeft > drawn.xMin && tipFromRight < drawn.xMax
                        && (centered || (tipFromLeft >= drawn.xMin + margin - 0.5f && tipFromRight <= drawn.xMax - margin + 0.5f));
                    // Round 2: a narrow band (at most 8 px), not a 20% tuck that stopped on the beak.
                    if (!centered) notCenter.Append((int)w).Append(" target ").Append(t).Append("; ");
                    info.Append((int)w).Append(" reach ").Append(reach.ToString("0.0")).Append(" w ").Append(drawn.width.ToString("0"))
                        .Append(" tipL ").Append((tipFromLeft - drawn.xMin).ToString("0.0")).Append(" tipR ").Append((tipFromRight - drawn.xMin).ToString("0.0")).Append("; ");
                    if (!(inside && onBody))
                        bad.Append((int)w).Append(" drawn ").Append(drawn).Append(" target ").Append(t)
                            .Append(" reach ").Append(reach.ToString("0.0")).Append("; ");
                }
                Debug.Log("[home-glove-bird] INFO " + info);
                Check("home-glove-fingertip-on-the-bird", bad.Length == 0, bad.ToString());
                Check("home-glove-target-is-a-narrow-band", notCenter.Length == 0, notCenter.ToString());
                var tiny = new Rect(10f, 10f, 6f, 6f);
                Check("tiny-target-unchanged", FlockFiveApp.HomeBirdPokeTarget(tiny, 402f, 874f) == tiny, "");
            }
            finally
            {
                DeviceFit.TestWindow = keep;
            }
            string src = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Avatar.cs");
            Check("greet-and-look-use-the-tucked-target",
                src.Contains("CoachTapAt(HomeBirdPokeTarget(fly, PhoneArea.W, PhoneArea.H), default, dt, null);")
                && src.Contains("CoachTapAt(HomeBirdPokeTarget(bird, PhoneArea.W, PhoneArea.H), plate, dt, FnAdoptTap());"), "");
            Check("greet-glove-is-painted",
                src.Contains("if (_avatarPose == AvatarPose.GlovePointing || AdoptGreetUp())\n                DrawTutorOverlay(s);"), "");
            // Goldie yields to the painted home plate, and that plate leaves her twig seat free.
            string app = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            Check("goldie-yields-to-the-painted-plate",
                app.Contains("_avatarBlock[n++] = HomeIntroTipRect(s);")
                && !app.Contains("_avatarBlock[n++] = CoachPanelRect(SplashIntroBand(s));"), "");
            var perchBad = new System.Text.StringBuilder();
            float? keep2 = DeviceFit.TestWindow;
            try
            {
                var phones = new[] { new Vector4(402, 874, 62, 34), new Vector4(360, 780, 40, 24), new Vector4(412, 915, 40, 24),
                    new Vector4(1206, 2622, 186, 102), new Vector4(1179, 2556, 177, 102), new Vector4(1080, 2400, 120, 72) };
                string[] spots = { "home.daily", "home.poker", "home.anchored", "adopt.greet", "home.intro" };
                foreach (var f in phones)
                {
                    DeviceFit.TestWindow = f.x / f.y;
                    var safe = new Rect(0f, f.w, f.x, f.y - f.z - f.w);
                    var goldie = FlockFiveApp.HomeGoldieRect(f.x, f.y, safe);
                    foreach (var sp in spots)
                    {
                        var plate = FlockFiveApp.TipFrame(f.x, f.y, safe, sp);
                        if (goldie.width > 2f && plate.Overlaps(goldie))
                            perchBad.Append((int)f.x).Append(" ").Append(sp).Append(" ").Append(plate).Append(" goldie ").Append(goldie).Append("; ");
                    }
                }
            }
            finally { DeviceFit.TestWindow = keep2; }
            Check("home-lesson-plates-leave-the-twig", perchBad.Length == 0, perchBad.ToString());
            // b125: during the poker home lesson Goldie circles; her wings stay off the balance.
            var coinBad = new System.Text.StringBuilder();
            float? keep3 = DeviceFit.TestWindow;
            try
            {
                var phones = new[] { new Vector4(402, 874, 62, 34), new Vector4(360, 780, 40, 24), new Vector4(412, 915, 40, 24),
                    new Vector4(1206, 2622, 186, 102), new Vector4(1179, 2556, 177, 102), new Vector4(1080, 2400, 120, 72),
                    new Vector4(1206, 2622, 0, 0) };
                foreach (var f in phones)
                {
                    DeviceFit.TestWindow = f.x / f.y;
                    var safe = new Rect(0f, f.w, f.x, f.y - f.z - f.w);
                    float s = DeviceFit.Ui(f.x, f.y);
                    var keepOut = FlockFiveApp.AvatarCoinKeepOut(f.x, f.y, safe, s);
                    float reach = f.x * 0.14f;
                    // Lap centers across the balance row and just under it.
                    for (int i = 0; i <= 8; i++)
                    for (int j = 0; j <= 4; j++)
                    {
                        var lap = new Vector2(keepOut.xMin - reach + (keepOut.width + reach * 2f) * i / 8f, keepOut.center.y + reach * j / 4f);
                        if (!FlockFiveApp.AvatarFlapClearsCoins(lap, reach, f.x, f.y, safe, s, f.y))
                            coinBad.Append((int)f.x).Append(" lap ").Append(lap).Append("; ");
                    }
                    if (keepOut.width < 2f) coinBad.Append((int)f.x).Append(" no balance rect; ");
                }
            }
            finally { DeviceFit.TestWindow = keep3; }
            Check("circling-goldie-stays-off-the-balance", coinBad.Length == 0
                && app.Contains("lap = AvatarUnderCoins(lap, reach, s, maxY);"), coinBad.ToString());
            // b125 (Brandon, build 124 live iPhone: "the bird does not perch"): in the poker home lesson
            // her perched body (bird, pad and nameplate, the rect the yield tests) clears the painted
            // home.poker plate, and "You earned coins! / Tap poker to bet them." still fits that plate in
            // two rows at the class cap (at least the 18 pt lesson floor). The plate ends above DEAL.
            var seatBad = new System.Text.StringBuilder();
            var seatInfo = new System.Text.StringBuilder();
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
            var pa = typeof(PhoneArea);
            var winOn = pa.GetField("EditorWindowOn", bf);
            var winW = pa.GetField("EditorWindowW", bf);
            var winH = pa.GetField("EditorWindowH", bf);
            var safeTop = pa.GetField("EditorSafeTop", bf);
            var safeBot = pa.GetField("EditorSafeBottom", bf);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null), keepH = (int)winH.GetValue(null);
            float keepTop = (float)safeTop.GetValue(null), keepBot = (float)safeBot.GetValue(null);
            var ft = typeof(FlockFiveApp);
            string namedKey = (string)ft.GetField("AvatarNamedPref", bf).GetRawConstantValue();
            string nameKey = (string)ft.GetField("AvatarNamePref", bf).GetRawConstantValue();
            bool hadNamed = PlayerPrefs.HasKey(namedKey), hadName = PlayerPrefs.HasKey(nameKey);
            int keepNamed = PlayerPrefs.GetInt(namedKey, 0);
            string keepName = PlayerPrefs.GetString(nameKey, "");
            float? keep4 = DeviceFit.TestWindow;
            var seatGo = new GameObject("poker-lesson-perch");
            try
            {
                PlayerPrefs.SetInt(namedKey, 1);
                PlayerPrefs.SetString(nameKey, "Goldie");
                var seatApp = seatGo.AddComponent<FlockFiveApp>();
                var place = ft.GetMethod("PlaceHomeBranch", bf);
                var bodyOf = ft.GetMethod("AvatarBody", bf);
                var iconOf = ft.GetMethod("HomeAvatarIcon", bf);
                var dropOf = ft.GetMethod("AvatarPlateDrop", bf);
                var tail = ft.GetField("_avatarTail", bf);
                var perches = ft.GetField("_avatarPerches", bf);
                var fields = new[] { new Vector4(1206, 2622, 186, 102), new Vector4(1179, 2556, 177, 102), new Vector4(1080, 2400, 120, 72),
                    new Vector4(402, 874, 62, 34), new Vector4(360, 780, 40, 24), new Vector4(412, 915, 40, 24), new Vector4(1206, 2622, 0, 0) };
                string[] rows = { "You earned coins!", "Tap poker to bet them." };
                foreach (var f in fields)
                {
                    winOn.SetValue(null, true);
                    winW.SetValue(null, (int)f.x);
                    winH.SetValue(null, (int)f.y);
                    safeTop.SetValue(null, f.z);
                    safeBot.SetValue(null, f.w);
                    DeviceFit.TestWindow = f.x / f.y;
                    float s = DeviceFit.Ui();
                    place.Invoke(seatApp, new object[] { s });
                    tail.SetValue(seatApp, (float)dropOf.Invoke(null, new object[] { s }));
                    float icon = (float)iconOf.Invoke(null, new object[] { s });
                    var perch = ((Vector2[])perches.GetValue(seatApp))[0];
                    var body = (Rect)bodyOf.Invoke(seatApp, new object[] { perch, icon, 6f * s });
                    var safe = PhoneArea.Safe;
                    var plate = FlockFiveApp.TipFrame(PhoneArea.W, PhoneArea.H, safe, "home.poker");
                    var deal = FlockFiveApp.PokerDealRect(PhoneArea.W, PhoneArea.H, safe);
                    int k = TipPill.PointScale(PhoneArea.W, PhoneArea.H);
                    int cap = FlockFiveApp.TipCap(PhoneArea.W, PhoneArea.H, safe, "home.poker");
                    float inner = TipPill.InnerWidth(plate, FlockFiveApp.TipTextPad(PhoneArea.W, PhoneArea.H, safe, "home.poker"));
                    bool rowsFit = TipPill.TextWidth(rows[0], cap) <= inner && TipPill.TextWidth(rows[1], cap) <= inner
                        && TipPill.TwoLineBlock(cap / k) <= plate.height / k - 6f + 0.01f;
                    string tag = (int)f.x + "x" + (int)f.y + (f.z > 0f ? "" : "-flat");
                    seatInfo.Append(tag).Append(" perch ").Append(perch).Append(" body ").Append(body).Append(" plate ").Append(plate)
                        .Append(" gap ").Append((plate.yMin - body.yMax).ToString("0.00")).Append(" cap ").Append(cap / k).Append("pt; ");
                    if (body.Overlaps(plate)) seatBad.Append(tag).Append(" body ").Append(body).Append(" plate ").Append(plate).Append("; ");
                    if (cap < 18 * k || !rowsFit) seatBad.Append(tag).Append(" copy cap ").Append(cap).Append(" inner ").Append(inner.ToString("0")).Append(" plate ").Append(plate).Append("; ");
                    if (deal.width > 2f && plate.yMax > deal.yMin - 4f + 0.6f) seatBad.Append(tag).Append(" plate past DEAL ").Append(plate).Append(" deal ").Append(deal).Append("; ");
                }
            }
            finally
            {
                DeviceFit.TestWindow = keep4;
                winOn.SetValue(null, keepOn);
                winW.SetValue(null, keepW);
                winH.SetValue(null, keepH);
                safeTop.SetValue(null, keepTop);
                safeBot.SetValue(null, keepBot);
                if (hadNamed) PlayerPrefs.SetInt(namedKey, keepNamed); else PlayerPrefs.DeleteKey(namedKey);
                if (hadName) PlayerPrefs.SetString(nameKey, keepName); else PlayerPrefs.DeleteKey(nameKey);
                UnityEngine.Object.DestroyImmediate(seatGo);
            }
            Debug.Log("[home-glove-bird] INFO poker-lesson seat " + seatInfo);
            Check("poker-lesson-plate-leaves-the-perched-body", seatBad.Length == 0, seatBad.ToString());
            if (fail > 0) throw new System.Exception("home-glove-bird " + fail);
        }
    }
}
#endif
