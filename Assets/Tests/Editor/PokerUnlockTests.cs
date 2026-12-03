#if UNITY_EDITOR
using System.IO;
using UnityEngine;

namespace FlockFive.Editor
{
    // Bird Poker is a reward. Brandon, 2026-12-02 4:49 PM PT: "Does that mean poker option is also
    // hidden until the first honey badger fight? Treat it as a reward for the player"
    // Saves from earlier builds keep poker. Run: -executeMethod FlockFive.Editor.PokerUnlockTests.Run
    public static class PokerUnlockTests
    {
        const string Out = "/tmp/flock-five-poker-unlock-tests.txt";

        static readonly string[] Keys =
        {
            PokerUnlock.UnlockedPref, PokerUnlock.FreshPref, PokerUnlock.MigratedPref,
            "flockfive.coach.poker", "flockfive.coach.pokerpage", "flockfive.coach.pokerdealt",
            "flockfive.ads.pokerhands", "flockfive.poker.punch.v1", "flockfive.poker.fullcard.v1",
            // The golden Mac save carries a Five of a Kind record. A "fresh install" must not.
            BirdPoker.PrefFives, BirdPoker.PrefFives + ".x",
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
                Debug.Log("[poker-unlock] " + line);
            }

            // Keep the player's save: every key this suite touches goes back as it was.
            var had = new bool[Keys.Length];
            var val = new int[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(Keys[i]);
                val[i] = PlayerPrefs.GetInt(Keys[i], 0);
                PlayerPrefs.DeleteKey(Keys[i]);
            }
            try
            {
                CheckRules(Check);
                CheckBoot(Check);
                CheckFirstWin(Check);
                CheckWiring(Check);
                CheckLine(Check);
            }
            finally
            {
                for (int i = 0; i < Keys.Length; i++)
                {
                    if (had[i]) PlayerPrefs.SetInt(Keys[i], val[i]);
                    else PlayerPrefs.DeleteKey(Keys[i]);
                }
                PlayerPrefs.Save();
            }
            // Not "FAILED n": the gate counts every line holding "] FAIL", so that summary would count twice.
            Debug.Log("[poker-unlock] " + (fail == 0 ? "ALL OK " + pass : "done, " + fail + " failed above"));
        }

        static void CheckRules(System.Action<string, bool, string> check)
        {
            check("fresh-save-keeps-nothing", !PokerUnlock.KeepsAccess(false, false, false, 0, false), "never used poker");
            check("cleared-garden-alone-does-not-keep", !PokerUnlock.KeepsAccess(false, false, false, 0, false), "Brandon: already used poker");
            check("nudge-seen-keeps", PokerUnlock.KeepsAccess(true, false, false, 0, false), "coach.poker");
            check("tutor-seen-keeps", PokerUnlock.KeepsAccess(false, true, false, 0, false), "coach.pokerpage");
            check("hand-dealt-keeps", PokerUnlock.KeepsAccess(false, false, true, 0, false), "coach.pokerdealt");
            check("ad-hands-keep", PokerUnlock.KeepsAccess(false, false, false, 3, false), "ads.pokerhands");
            check("punch-record-keeps", PokerUnlock.KeepsAccess(false, false, false, 0, true), "punch / fullcard / fives");
        }

        // Hidden before: a new install reads level 0 at boot and stays locked.
        static void CheckBoot(System.Action<string, bool, string> check)
        {
            ClearAll();
            bool fresh = PokerUnlock.Boot();
            check("hidden-before-first-win", !fresh && !PokerUnlock.Unlocked && !PokerUnlock.Fresh,
                "fresh install: Unlocked " + PokerUnlock.Unlocked);

            // Progress later in the same install does not unlock it: the migration ran once.
            PlayerPrefs.SetInt("flockfive.coach.pokerpage", 1);
            check("migration-runs-once", !PokerUnlock.Boot() && !PokerUnlock.Unlocked,
                "later poker keys do not unlock a locked install");

            // Migration: a save from an earlier build that used poker keeps it.
            ClearAll();
            PlayerPrefs.SetInt("flockfive.coach.poker", 1);
            bool kept = PokerUnlock.Boot();
            check("save-migration-nudge-seen", kept && PokerUnlock.Unlocked && !PokerUnlock.Fresh,
                "nudge seen in an earlier build");
            ClearAll();
            PlayerPrefs.SetInt("flockfive.ads.pokerhands", 2);
            check("save-migration-hands-played", PokerUnlock.Boot() && PokerUnlock.Unlocked, "ads.pokerhands 2");
            ClearAll();
            PlayerPrefs.SetInt("flockfive.poker.punch.v1", 1);
            check("save-migration-punch-record", PokerUnlock.Boot() && PokerUnlock.Unlocked, "punch.v1");
            ClearAll();
            // The golden save (and any live save) may have NextPlay >= 1. That alone must not unlock.
            check("save-migration-ignores-nextplay", !PokerUnlock.Boot() && !PokerUnlock.Unlocked,
                "NextPlay " + LevelData.NextPlay + " -> " + PokerUnlock.Unlocked);
        }

        // Unlocked after: the first honey badger win flips it, once, with the fresh line.
        static void CheckFirstWin(System.Action<string, bool, string> check)
        {
            ClearAll();
            PlayerPrefs.SetInt(PokerUnlock.MigratedPref, 1);
            check("locked-until-win", !PokerUnlock.Unlocked, "");
            bool first = PokerUnlock.GrantOnBadgerWin();
            check("first-win-unlocks", first && PokerUnlock.Unlocked && PokerUnlock.Fresh, "Fresh " + PokerUnlock.Fresh);
            bool second = PokerUnlock.GrantOnBadgerWin();
            check("second-win-grants-nothing", !second && PokerUnlock.Unlocked, "no second unlock moment");
            PokerUnlock.EndFresh();
            check("nudge-seen-ends-the-unlock-line", PokerUnlock.Unlocked && !PokerUnlock.Fresh, "plain coins line after");

            // A migrated player never sees the unlock moment.
            ClearAll();
            PlayerPrefs.SetInt("flockfive.coach.poker", 1);
            PokerUnlock.Boot();
            check("migrated-player-gets-no-moment", !PokerUnlock.GrantOnBadgerWin() && !PokerUnlock.Fresh, "");
        }

        // The wiring cannot run without a scene, so read the source the way the other lesson suites do.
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
                coach.Contains("PokerUnlock.MomentSeconds") && coach.Contains("Sfx.BeeFound()"), "chime and a beat before the glove");
            check("lesson-inventory-has-the-unlock-line",
                System.Array.IndexOf(FlockFiveApp.PaintedLessonLines(), PokerUnlock.UnlockLine) >= 0, "PaintedLessonLines");
        }

        // The unlock line fits at 820, then 402/412, then 360.
        static void CheckLine(System.Action<string, bool, string> check)
        {
            var sizes = new[]
            {
                new Vector2(820f, 1180f), new Vector2(402f, 874f), new Vector2(412f, 892f), new Vector2(360f, 780f),
            };
            for (int i = 0; i < sizes.Length; i++)
            {
                var sz = sizes[i];
                var gold = FlockFiveApp.GoldCaption(PokerUnlock.UnlockLine, sz.x, sz.y);
                float safePlate = CaptionLayout.SafePlateWidth(sz.x, sz.y);
                check("unlock-line-fits-" + Mathf.RoundToInt(sz.x),
                    !gold.Overflow && gold.PlateW <= safePlate + 0.5f && gold.Lines >= 2,
                    "lines " + gold.Lines + " plate " + gold.PlateW.ToString("0") + "/" + safePlate.ToString("0")
                    + " font " + gold.Font);
            }
        }

        static void ClearAll()
        {
            for (int i = 0; i < Keys.Length; i++) PlayerPrefs.DeleteKey(Keys[i]);
        }
    }
}
#endif
