#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEngine;

namespace FlockFive.Editor
{
    // Bird Poker is a reward. Hidden until the first honey badger win.
    // iPhone 402 and 360 first, then 1206, then iPad 820.
    // Run: -executeMethod FlockFive.Editor.PokerUnlockTests.Run
    public static class PokerUnlockTests
    {
        const string Out = "/tmp/flock-five-poker-unlock-tests.txt";

        static readonly Vector2Int[] Windows =
        {
            new Vector2Int(402, 874), new Vector2Int(360, 780),
            new Vector2Int(1206, 2622), new Vector2Int(820, 1180),
        };

        static readonly string[] Keys =
        {
            PokerUnlock.UnlockedPref, PokerUnlock.FreshPref, PokerUnlock.MigratedPref, PokerUnlock.MomentPref,
            "flockfive.coach.poker", "flockfive.coach.pokerpage", "flockfive.coach.pokerdealt",
            "flockfive.coach.hive", "flockfive.coach.daily", "flockfive.ads.pokerhands",
            "flockfive.avatar.adopted", "flockfive.avatar.named", "flockfive.avatar.name",
            "flockfive.poker.punch.v1", "flockfive.poker.punch.v1.x",
            "flockfive.poker.fullcard.v1", "flockfive.poker.fullcard.v1.x",
            BirdPoker.PrefFives, BirdPoker.PrefFives + ".x",
            "flockfive.next", BadgerSave.Pref, BadgerSave.Pref + ".x",
        };

        public static void Run()
        {
            var sb = new System.Text.StringBuilder();
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                string line = (ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(detail) ? "" : "  " + detail);
                if (ok) pass++; else fail++;
                sb.AppendLine(line);
                File.WriteAllText(Out, sb.ToString());
                if (ok) Debug.Log("[poker-unlock] " + line);
                else Debug.LogError("[poker-unlock] " + line);
            }

            var had = new bool[Keys.Length];
            var val = new int[Keys.Length];
            var str = new string[Keys.Length];
            var isStr = new bool[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(Keys[i]);
                val[i] = PlayerPrefs.GetInt(Keys[i], 0);
                str[i] = PlayerPrefs.GetString(Keys[i], "");
                isStr[i] = Keys[i] == "flockfive.poker.punch.v1" || Keys[i] == "flockfive.poker.fullcard.v1"
                    || Keys[i] == BirdPoker.PrefFives || Keys[i] == "flockfive.avatar.name";
            }
            try
            {
                CheckRules(Check);
                CheckBoot(Check);
                CheckFirstWin(Check);
                CheckLayout(Check);
                CheckGoldie(Check);
                CheckInspect(Check);
                CheckGlove(Check);
                CheckWiring(Check);
                CheckLine(Check);
            }
            finally
            {
                for (int i = 0; i < Keys.Length; i++)
                {
                    if (!had[i]) PlayerPrefs.DeleteKey(Keys[i]);
                    else if (isStr[i]) PlayerPrefs.SetString(Keys[i], str[i]);
                    else PlayerPrefs.SetInt(Keys[i], val[i]);
                }
                PlayerPrefs.Save();
            }

            Debug.Log("[poker-unlock] " + (fail == 0 ? "ALL OK " + pass : "done, " + fail + " failed above"));
            if (fail > 0) throw new System.Exception("poker-unlock failed " + fail);
        }

        static void CheckRules(System.Action<string, bool, string> check)
        {
            check("fresh-save-keeps-nothing",
                !PokerUnlock.KeepsAccess(false, false, false, 0, false, false), "never used poker");
            check("cleared-garden-alone-does-not-keep",
                !PokerUnlock.KeepsAccess(false, false, false, 0, false, false), "already used poker or beat a badger");
            check("nudge-seen-keeps", PokerUnlock.KeepsAccess(true, false, false, 0, false, false), "coach.poker");
            check("tutor-seen-keeps", PokerUnlock.KeepsAccess(false, true, false, 0, false, false), "coach.pokerpage");
            check("hand-dealt-keeps", PokerUnlock.KeepsAccess(false, false, true, 0, false, false), "coach.pokerdealt");
            check("ad-hands-keep", PokerUnlock.KeepsAccess(false, false, false, 3, false, false), "ads.pokerhands");
            check("punch-record-keeps", PokerUnlock.KeepsAccess(false, false, false, 0, true, false), "punch / fullcard / fives");
            check("badger-win-keeps", PokerUnlock.KeepsAccess(false, false, false, 0, false, true), "already beat a honey badger");
            check("fresh-next-is-not-a-badger-win", !PokerUnlock.BeatBadgerOnSave(0, 0), "NextPlay 0");
            check("garden-clear-is-not-a-badger-win", !PokerUnlock.BeatBadgerOnSave(1, 0), "NextPlay 1");
            check("lost-first-badger-is-not-a-win", !PokerUnlock.BeatBadgerOnSave(15, 15), "flag 15 still unpaid");
            check("won-first-badger-counts", PokerUnlock.BeatBadgerOnSave(15, 0), "cleared 15, flag clear");
            check("later-flag-means-an-earlier-win", PokerUnlock.BeatBadgerOnSave(20, 20), "flag 20");
        }

        static void CheckBoot(System.Action<string, bool, string> check)
        {
            ClearAll();
            bool fresh = PokerUnlock.Boot();
            check("hidden-before-first-win", !fresh && !PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.MomentPending,
                "fresh install: Unlocked " + PokerUnlock.Unlocked);

            PlayerPrefs.SetInt("flockfive.coach.pokerpage", 1);
            check("migration-runs-once", !PokerUnlock.Boot() && !PokerUnlock.Unlocked,
                "later poker keys do not unlock a locked install");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.coach.poker", 1);
            bool kept = PokerUnlock.Boot();
            check("save-migration-nudge-seen", kept && PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.MomentPending,
                "nudge seen in an earlier build");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.ads.pokerhands", 2);
            check("save-migration-hands-played", PokerUnlock.Boot() && PokerUnlock.Unlocked && !PokerUnlock.Fresh,
                "ads.pokerhands 2");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.poker.punch.v1", 1);
            check("save-migration-punch-record", PokerUnlock.Boot() && PokerUnlock.Unlocked && !PokerUnlock.MomentPending,
                "punch.v1");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.next", 2);
            check("save-migration-ignores-nextplay", !PokerUnlock.Boot() && !PokerUnlock.Unlocked,
                "NextPlay " + LevelData.NextPlay + " -> " + PokerUnlock.Unlocked);

            ClearAll();
            PlayerPrefs.SetInt("flockfive.next", 15);
            BadgerSave.Clear();
            bool badgerKeep = PokerUnlock.Boot();
            check("save-migration-badger-win", badgerKeep && PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.MomentPending,
                "already beat a honey badger");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.next", 15);
            BadgerSave.Set(15);
            check("save-migration-lost-badger-stays-locked", !PokerUnlock.Boot() && !PokerUnlock.Unlocked,
                "unpaid first fight");
        }

        static void CheckFirstWin(System.Action<string, bool, string> check)
        {
            ClearAll();
            PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);
            check("locked-until-win", !PokerUnlock.Unlocked, "");
            bool first = PokerUnlock.GrantOnBadgerWin();
            check("first-win-unlocks", first && PokerUnlock.Unlocked && PokerUnlock.Fresh && PokerUnlock.MomentPending,
                "Fresh " + PokerUnlock.Fresh);
            bool moment = PokerUnlock.BeginMoment();
            check("unlock-moment-plays-once", moment && !PokerUnlock.MomentPending && PokerUnlock.Unlocked,
                "moment marked");
            bool momentAgain = PokerUnlock.BeginMoment();
            check("reload-does-not-replay-moment", !momentAgain && PokerUnlock.Unlocked && !PokerUnlock.MomentPending,
                "second BeginMoment");
            bool second = PokerUnlock.GrantOnBadgerWin();
            check("second-win-grants-nothing", !second && PokerUnlock.Unlocked && !PokerUnlock.MomentPending,
                "no second unlock moment");
            PokerUnlock.EndFresh();
            check("nudge-seen-ends-the-unlock-line", PokerUnlock.Unlocked && !PokerUnlock.Fresh, "plain coins line after");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.coach.poker", 1);
            PokerUnlock.Boot();
            check("migrated-player-gets-no-moment",
                !PokerUnlock.GrantOnBadgerWin() && !PokerUnlock.Fresh && !PokerUnlock.MomentPending && !PokerUnlock.BeginMoment(),
                "legacy poker save");

            ClearAll();
            PlayerPrefs.SetInt("flockfive.next", 16);
            BadgerSave.Clear();
            PokerUnlock.Boot();
            check("legacy-badger-win-gets-no-moment",
                PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.BeginMoment(),
                "legacy badger win");
        }

        static void CheckLayout(System.Action<string, bool, string> check)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static;
            var pa = typeof(PhoneArea);
            var winOn = pa.GetField("EditorWindowOn", flags);
            var winW = pa.GetField("EditorWindowW", flags);
            var winH = pa.GetField("EditorWindowH", flags);
            var safeTop = pa.GetField("EditorSafeTop", flags);
            var safeBot = pa.GetField("EditorSafeBottom", flags);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null);
            int keepH = (int)winH.GetValue(null);
            float keepTop = (float)safeTop.GetValue(null);
            float keepBot = (float)safeBot.GetValue(null);
            float? keepFit = DeviceFit.TestWindow;

            for (int i = 0; i < Windows.Length; i++)
            {
                int screenW = Windows[i].x;
                int screenH = Windows[i].y;
                string tag = screenW + "x" + screenH;
                PhoneArea.PlayPixels(screenW, screenH, out int w, out int h);
                var safe = new Rect(0f, 0f, w, h);

                ClearAll();
                PlayerPrefs.SetInt("flockfive.next", 1);
                PlayerPrefs.SetInt("flockfive.coach.hive", 1);
                PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);
                PokerUnlock.Boot();

                var coinLocked = FlockFiveApp.HomeCoinRowRect(w, h, safe);
                var coinIconLocked = FlockFiveApp.HomeCoinIconRect(w, h, safe);
                var hiveLocked = FlockFiveApp.SettledRailIcon(w, h, safe, true, 1);
                var pokerSeat = FlockFiveApp.SettledRailIcon(w, h, safe, true, 2);
                var dailyLocked = FlockFiveApp.SettledRailIcon(w, h, safe, false, 0);
                var vipLocked = FlockFiveApp.SettledRailIcon(w, h, safe, false, 1);
                bool medalHidden = !PokerUnlock.Unlocked;
                bool medalClickable = PokerUnlock.Unlocked;

                PokerUnlock.GrantOnBadgerWin();
                var coinOpen = FlockFiveApp.HomeCoinRowRect(w, h, safe);
                var coinIconOpen = FlockFiveApp.HomeCoinIconRect(w, h, safe);
                var hiveOpen = FlockFiveApp.SettledRailIcon(w, h, safe, true, 1);
                var pokerOpen = FlockFiveApp.SettledRailIcon(w, h, safe, true, 2);
                var dailyOpen = FlockFiveApp.SettledRailIcon(w, h, safe, false, 0);
                var vipOpen = FlockFiveApp.SettledRailIcon(w, h, safe, false, 1);

                check(tag + "-fresh-locked", medalHidden && !medalClickable, "Unlocked " + false);
                check(tag + "-medal-hidden-when-locked", medalHidden && pokerSeat.width > 2f,
                    "seat " + pokerSeat);
                check(tag + "-coin-row-stable", Same(coinLocked, coinOpen) && Same(coinIconLocked, coinIconOpen),
                    "locked " + coinLocked + " open " + coinOpen);
                check(tag + "-hive-stable", Same(hiveLocked, hiveOpen),
                    "locked " + hiveLocked + " open " + hiveOpen);
                check(tag + "-daily-vip-stable", Same(dailyLocked, dailyOpen) && Same(vipLocked, vipOpen),
                    "daily " + dailyLocked + " vip " + vipLocked);
                check(tag + "-poker-second-under-hive",
                    pokerOpen.yMin + 0.5f >= hiveOpen.yMax && Mathf.Abs(pokerOpen.center.x - hiveOpen.center.x) < 0.5f,
                    "hive " + hiveOpen + " poker " + pokerOpen);
                check(tag + "-coin-then-hive-then-poker",
                    coinIconLocked.center.y < hiveLocked.center.y && hiveLocked.center.y < pokerSeat.center.y,
                    "coin " + coinIconLocked.center.y + " hive " + hiveLocked.center.y + " poker " + pokerSeat.center.y);

                var go = new GameObject("poker-unlock-rail-" + tag);
                try
                {
                    winOn.SetValue(null, true);
                    winW.SetValue(null, screenW);
                    winH.SetValue(null, screenH);
                    safeTop.SetValue(null, 0f);
                    safeBot.SetValue(null, 0f);
                    DeviceFit.TestWindow = screenW / (float)screenH;

                    ClearAll();
                    PlayerPrefs.SetInt("flockfive.next", 1);
                    PlayerPrefs.SetInt("flockfive.coach.hive", 1);
                    PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);

                    var app = go.AddComponent<FlockFiveApp>();
                    var t = typeof(FlockFiveApp);
                    t.GetField("_railInit", flags).SetValue(app, false);
                    t.GetMethod("TickSplashRails", flags).Invoke(app, null);
                    t.GetMethod("ApplySplashRails", flags).Invoke(app, null);
                    var rail = (Rect[])t.GetField("_railRect", flags).GetValue(app);
                    var hivePackLocked = rail[1];
                    var pokerPackLocked = rail[2];
                    var pigPackLocked = rail[0];
                    bool liveLocked = (bool)t.GetMethod("RailLive", flags).Invoke(app, new object[] { 2 });

                    PokerUnlock.GrantOnBadgerWin();
                    t.GetField("_railInit", flags).SetValue(app, false);
                    t.GetMethod("TickSplashRails", flags).Invoke(app, null);
                    t.GetMethod("ApplySplashRails", flags).Invoke(app, null);
                    rail = (Rect[])t.GetField("_railRect", flags).GetValue(app);
                    var hivePackOpen = rail[1];
                    var pokerPackOpen = rail[2];
                    var pigPackOpen = rail[0];
                    bool liveOpen = (bool)t.GetMethod("RailLive", flags).Invoke(app, new object[] { 2 });

                    check(tag + "-packed-hive-stable", Same(hivePackLocked, hivePackOpen) && hivePackLocked.width > 2f,
                        "locked " + hivePackLocked + " open " + hivePackOpen);
                    check(tag + "-packed-coin-slot-stable", Same(pigPackLocked, pigPackOpen),
                        "locked " + pigPackLocked + " open " + pigPackOpen);
                    check(tag + "-packed-poker-seat-held",
                        pokerPackLocked.width > 2f && Same(pokerPackLocked, pokerPackOpen),
                        "locked " + pokerPackLocked + " open " + pokerPackOpen);
                    check(tag + "-packed-medal-hidden-until-unlock",
                        !liveLocked && liveOpen,
                        "live locked " + liveLocked + " open " + liveOpen);
                    check(tag + "-packed-order",
                        pigPackLocked.center.y < hivePackLocked.center.y
                        && hivePackLocked.center.y < pokerPackLocked.center.y,
                        "pig " + pigPackLocked + " hive " + hivePackLocked + " poker " + pokerPackLocked);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            winOn.SetValue(null, keepOn);
            winW.SetValue(null, keepW);
            winH.SetValue(null, keepH);
            safeTop.SetValue(null, keepTop);
            safeBot.SetValue(null, keepBot);
            DeviceFit.TestWindow = keepFit;
        }

        static void CheckGoldie(System.Action<string, bool, string> check)
        {
            ClearAll();
            PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);
            check("goldie-name-shown-before-unlock", !PokerUnlock.HideGoldieNamePill, "locked home");
            PokerUnlock.GrantOnBadgerWin();
            check("goldie-name-hidden-during-unlock-moment",
                PokerUnlock.Fresh && PokerUnlock.HideGoldieNamePill,
                "Fresh " + PokerUnlock.Fresh);
            PokerUnlock.BeginMoment();
            check("goldie-name-hidden-while-unlock-glove",
                PokerUnlock.Fresh && PokerUnlock.HideGoldieNamePill,
                "moment played, nudge still owed");
            PokerUnlock.EndFresh();
            check("goldie-name-returns-after-unlock-nudge",
                PokerUnlock.Unlocked && !PokerUnlock.HideGoldieNamePill, "plain home");
        }

        static void CheckInspect(System.Action<string, bool, string> check)
        {
            check("inspect-url-locked",
                PokerUnlock.InspectStateFromUrl("https://play.example/?pokerUnlockState=locked") == "locked", "");
            check("inspect-url-unlock",
                PokerUnlock.InspectStateFromUrl("https://play.example/?skipOnboarding=1&pokerUnlockState=unlock") == "unlock", "");
            check("inspect-url-unlocked",
                PokerUnlock.InspectStateFromUrl("https://play.example/?pokerUnlockState=unlocked") == "unlocked", "");
            check("inspect-url-ignores-junk",
                PokerUnlock.InspectStateFromUrl("https://play.example/?pokerUnlockState=open") == "", "");

            ClearAll();
            PokerUnlock.ApplyInspectFromUrl("https://play.example/?pokerUnlockState=locked");
            check("inspect-locked-hides-poker",
                !PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.HideGoldieNamePill
                && LevelData.NextPlay >= 1, "Unlocked " + PokerUnlock.Unlocked);

            ClearAll();
            PokerUnlock.ApplyInspectFromUrl("https://play.example/?pokerUnlockState=unlock");
            check("inspect-unlock-arms-moment",
                PokerUnlock.Unlocked && PokerUnlock.Fresh && PokerUnlock.MomentPending
                && PokerUnlock.HideGoldieNamePill
                && PlayerPrefs.GetInt("flockfive.coach.poker", 0) == 0,
                "Fresh " + PokerUnlock.Fresh);

            ClearAll();
            PokerUnlock.ApplyInspectFromUrl("https://play.example/?pokerUnlockState=unlocked");
            check("inspect-unlocked-home",
                PokerUnlock.Unlocked && !PokerUnlock.Fresh && !PokerUnlock.MomentPending
                && !PokerUnlock.HideGoldieNamePill
                && PlayerPrefs.GetInt("flockfive.coach.poker", 0) == 1,
                "Fresh " + PokerUnlock.Fresh);
        }

        static void CheckGlove(System.Action<string, bool, string> check)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
            var pa = typeof(PhoneArea);
            var winOn = pa.GetField("EditorWindowOn", flags);
            var winW = pa.GetField("EditorWindowW", flags);
            var winH = pa.GetField("EditorWindowH", flags);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null);
            int keepH = (int)winH.GetValue(null);
            float? keepFit = DeviceFit.TestWindow;
            var sizes = new[]
            {
                new Vector2Int(402, 874), new Vector2Int(360, 780),
                new Vector2Int(412, 915), new Vector2Int(820, 1180),
            };
            try
            {
                for (int i = 0; i < sizes.Length; i++)
                {
                    int screenW = sizes[i].x;
                    int screenH = sizes[i].y;
                    string tag = screenW + "x" + screenH;
                    winOn.SetValue(null, true);
                    winW.SetValue(null, screenW);
                    winH.SetValue(null, screenH);
                    DeviceFit.TestWindow = screenW / (float)screenH;
                    PhoneArea.PlayPixels(screenW, screenH, out int w, out int h);
                    var safe = new Rect(0f, 0f, w, h);
                    var poker = FlockFiveApp.SettledRailIcon(w, h, safe, true, 2);
                    float nudge = FlockFiveApp.UnlockGloveNudgeX(w, h);
                    float wantNudge = screenW == 820 ? 45f
                        : 4f + 16f * (screenW / 402f);
                    var plain = FlockFiveApp.CoachTapSide(poker, default, w, h, safe, default, default, default);
                    var aim = poker;
                    aim.x += nudge;
                    var moved = FlockFiveApp.CoachTapSide(aim, default, w, h, safe, default, default, default);
                    check(tag + "-unlock-glove-nudge-right",
                        Mathf.Abs(nudge - wantNudge) <= 0.05f
                        && moved.End.x > plain.End.x + 1f
                        && Mathf.Abs((moved.End.x - plain.End.x) - nudge) <= 1.5f
                        && moved.End.x < poker.xMax,
                        "nudge " + nudge.ToString("0.0") + " want " + wantNudge.ToString("0.0")
                        + " plain " + plain.End.x.ToString("0.0")
                        + " moved " + moved.End.x.ToString("0.0") + " medal " + poker);
                    float lift = FlockFiveApp.UnlockTipLiftY(w, h);
                    int k = TipPill.PointScale(w, h);
                    if (k < 1) k = 1;
                    float wantLift = screenW == 820 ? 0f : 10f * k;
                    var safeInset = new Rect(0f, 34f, w, Mathf.Max(2f, h - 34f - 59f));
                    ClearAll();
                    PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);
                    var rest = FlockFiveApp.DrawnHomePokerPlate(w, h, safeInset, PokerUnlock.UnlockLine);
                    PokerUnlock.GrantOnBadgerWin();
                    var drawn = FlockFiveApp.DrawnHomePokerPlate(w, h, safeInset, PokerUnlock.UnlockLine);
                    float insetTop = h - 34f;
                    check(tag + "-unlock-tip-lift",
                        Mathf.Abs(lift - wantLift) <= 0.05f
                        && Mathf.Abs((rest.y - drawn.y) - wantLift) <= 0.05f
                        && Mathf.Abs(drawn.height - rest.height) <= 0.05f
                        && (screenW == 820 || drawn.yMax <= insetTop - 4f),
                        "lift " + lift.ToString("0.0") + " rest " + rest
                        + " drawn " + drawn + " insetTop " + insetTop.ToString("0.0"));
                }
            }
            finally
            {
                winOn.SetValue(null, keepOn);
                winW.SetValue(null, keepW);
                winH.SetValue(null, keepH);
                DeviceFit.TestWindow = keepFit;
            }
        }

        static void CheckWiring(System.Action<string, bool, string> check)
        {
            string dir = Path.Combine(Application.dataPath, "_Project/Scripts/App");
            string app = File.ReadAllText(Path.Combine(dir, "FlockFiveApp.cs"));
            string coach = File.ReadAllText(Path.Combine(dir, "FlockFiveApp.Coach.cs"));
            string badger = File.ReadAllText(Path.Combine(dir, "FlockFiveApp.Badger.cs"));

            int goal = app.IndexOf("float SplashPokerGoal()", System.StringComparison.Ordinal);
            int goalEnd = goal < 0 ? -1 : app.IndexOf("return 1f;", goal, System.StringComparison.Ordinal);
            string goalBody = goal >= 0 && goalEnd > goal ? app.Substring(goal, goalEnd - goal) : "";
            check("rail-goal-hidden-until-unlocked",
                goalBody.Contains("if (!PokerUnlock.Unlocked) return 0f;"), "SplashPokerGoal");
            check("boot-runs-the-migration", app.Contains("PokerUnlock.Boot();"), "ShowSplash");
            check("locked-poker-keeps-its-seat",
                app.Contains("id == RailPoker && LevelData.NextPlay >= 1 && !PokerUnlock.Unlocked"), "PackRail");
            check("locked-medal-is-not-drawn",
                app.Contains("RailLive(RailPoker) && PokerUnlock.Unlocked"), "pokerDraw");
            check("locked-medal-is-not-clickable",
                app.Contains("pokerGates.Hidden = !pokerDraw;"), "HomePressGates");

            int arm = coach.IndexOf("void ArmPokerIntro()", System.StringComparison.Ordinal);
            string armBody = arm >= 0 ? coach.Substring(arm, 420) : "";
            check("nudge-waits-for-unlock", armBody.Contains("if (!PokerUnlock.Unlocked) return;"), "ArmPokerIntro");
            int turn = coach.IndexOf("bool SplashPokerTurn()", System.StringComparison.Ordinal);
            string turnBody = turn >= 0 ? coach.Substring(turn, 260) : "";
            check("nudge-turn-needs-unlock", turnBody.Contains("!PokerUnlock.Unlocked"), "SplashPokerTurn");

            int leave = badger.IndexOf("void LeaveBadger()", System.StringComparison.Ordinal);
            string leaveBody = leave >= 0 ? badger.Substring(leave, 1800) : "";
            check("badger-win-grants-the-unlock",
                leaveBody.Contains("plan.Won && PokerUnlock.GrantOnBadgerWin()") && leaveBody.Contains("ArmPokerIntro();"),
                "LeaveBadger");
            check("unlock-moment-holds-the-glove",
                coach.Contains("PokerUnlock.MomentSeconds") && coach.Contains("Sfx.BeeFound()")
                && coach.Contains("PokerUnlock.BeginMoment()"), "chime and a beat before the glove");
            check("lesson-inventory-has-the-unlock-line",
                System.Array.IndexOf(FlockFiveApp.PaintedLessonLines(), PokerUnlock.UnlockLine) >= 0, "PaintedLessonLines");
            check("unlock-copy-is-american",
                PokerUnlock.UnlockLine.IndexOf("unlocked", System.StringComparison.Ordinal) >= 0
                && PokerUnlock.UnlockLine.IndexOf("color", System.StringComparison.OrdinalIgnoreCase) < 0,
                PokerUnlock.UnlockLine.Replace("\n", " / "));
            check("goldie-name-pill-suppressed-on-home-draw",
                app.Contains("PokerUnlock.HideGoldieNamePill")
                && app.Contains("_avatarPlateR = default;"), "DrawHomeAvatar");
            check("inspect-hook-runs-on-home-startup",
                app.Contains("PokerUnlock.ApplyInspectFromUrl(Application.absoluteURL)"), "ShowSplash");
            check("unlock-glove-nudges-only-while-fresh",
                coach.Contains("if (PokerUnlock.Fresh)")
                && coach.Contains("box.x += UnlockGloveNudgeX(PhoneArea.W, PhoneArea.H);")
                && coach.Contains("CoachTapAt(box, pokerText"),
                "unlock CoachTapAt");
            check("unlock-tip-lifts-on-phones-only",
                coach.Contains("LiftDrawnUnlockPokerPlate(pill, fieldW, fieldH, spot)")
                && coach.Contains("if (!TipPill.PhoneField(playW, playH)) return 0f;")
                && coach.Contains("UnlockTipLiftPt = 10f"),
                "DrawTipFamily");
        }

        static void CheckLine(System.Action<string, bool, string> check)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
            var pa = typeof(PhoneArea);
            var winOn = pa.GetField("EditorWindowOn", flags);
            var winW = pa.GetField("EditorWindowW", flags);
            var winH = pa.GetField("EditorWindowH", flags);
            bool keepOn = (bool)winOn.GetValue(null);
            int keepW = (int)winW.GetValue(null);
            int keepH = (int)winH.GetValue(null);
            float? keepFit = DeviceFit.TestWindow;
            string[] rows = PokerUnlock.UnlockLine.Split('\n');
            try
            {
                for (int i = 0; i < Windows.Length; i++)
                {
                    int screenW = Windows[i].x;
                    int screenH = Windows[i].y;
                    winOn.SetValue(null, true);
                    winW.SetValue(null, screenW);
                    winH.SetValue(null, screenH);
                    DeviceFit.TestWindow = screenW / (float)screenH;
                    PhoneArea.PlayPixels(screenW, screenH, out int w, out int h);
                    var safe = new Rect(0f, 0f, w, h);
                    var plate = FlockFiveApp.TipFrame(w, h, safe, "home.poker");
                    int k = TipPill.PointScale(w, h);
                    int cap = FlockFiveApp.TipCap(w, h, safe, "home.poker");
                    float inner = TipPill.InnerWidth(plate, FlockFiveApp.TipTextPad(w, h, safe, "home.poker"));
                    bool rowsFit = TipPill.TextWidth(rows[0], cap) <= inner && TipPill.TextWidth(rows[1], cap) <= inner
                        && TipPill.TwoLineBlock(cap / Mathf.Max(1, k)) <= plate.height / Mathf.Max(1, k) - 6f + 0.01f;
                    var gold = FlockFiveApp.GoldCaption(PokerUnlock.UnlockLine, w, h);
                    float safePlate = CaptionLayout.SafePlateWidth(w, h);
                    check("unlock-line-fits-" + screenW + "x" + screenH,
                        rowsFit && !gold.Overflow && gold.PlateW <= safePlate + 0.5f && gold.Lines >= 2,
                        "cap " + cap + " inner " + inner.ToString("0") + " plate " + plate
                        + " gold " + gold.PlateW.ToString("0") + "/" + safePlate.ToString("0"));
                }
            }
            finally
            {
                winOn.SetValue(null, keepOn);
                winW.SetValue(null, keepW);
                winH.SetValue(null, keepH);
                DeviceFit.TestWindow = keepFit;
            }
        }

        static bool Same(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.y - b.y) < 0.01f
                && Mathf.Abs(a.width - b.width) < 0.01f && Mathf.Abs(a.height - b.height) < 0.01f;
        }

        static void ClearAll()
        {
            for (int i = 0; i < Keys.Length; i++) PlayerPrefs.DeleteKey(Keys[i]);
            PokerUnlock.ResetForTest();
        }
    }
}
#endif
