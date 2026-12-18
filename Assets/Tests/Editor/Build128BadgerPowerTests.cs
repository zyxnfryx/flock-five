#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // b128: flat rounded-square power buttons with painted icons, and the 'Your pick.' caption moved off the fighters
    // into its own CaptionStyles seat just above the power row.
    public static class Build128BadgerPowerTests
    {
        const string Out = "/tmp/flock-five-b128-badger-power-tests.txt";

        [MenuItem("Flock Five/Build 128 Badger Power Tests")]
        public static void Run()
        {
            var sb = new System.Text.StringBuilder();
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                string line = (ok ? "PASS  " : "FAIL  ") + name + "  " + detail;
                if (ok) pass++; else fail++;
                sb.AppendLine(line);
                File.WriteAllText(Out, sb.ToString());
                Debug.Log("[build128] " + line);
            }

            // ---- caption: the table entry owns the spot ----
            string pickSpot = FlockFiveApp.BadgerCaptionSpot(BadgerCopy.YourPick);
            Check("pick-spot-from-table", pickSpot == "badger.pick" && CaptionStyles.AbovePower(pickSpot) && CaptionStyles.IsSnug(pickSpot)
                && CaptionStyles.MaxLines(pickSpot) == 2, pickSpot);
            Check("other-lines-keep-banner", FlockFiveApp.BadgerCaptionSpot(BadgerCopy.CoinsShort) == "badger.caption"
                && !CaptionStyles.AbovePower("badger.caption"), "");
            Check("pick-copy-two-lines-max", BadgerCopy.YourPick.Split('\n').Length <= CaptionStyles.MaxLines(pickSpot), BadgerCopy.YourPick.Replace("\n", "/"));

            // ---- caption rect never intersects the fighters, the grids or the power row; sits just above the power row ----
            var sizes = new[] { new Vector2(750, 1334), new Vector2(1170, 2532), new Vector2(1290, 2796),
                new Vector2(375, 667), new Vector2(390, 844), new Vector2(430, 932) };
            foreach (var sz in sizes)
            {
                var safe = new Rect(0, 0, sz.x, sz.y);
                var plate = FlockFiveApp.BadgerPickPlateAt(sz.x, sz.y, safe, BadgerCopy.YourPick, out var boss, out var arena, out var you, out var power,
                    out bool fits, out string detail);
                bool clear = !plate.Overlaps(arena) && !plate.Overlaps(boss) && !plate.Overlaps(you) && !plate.Overlaps(power);
                bool above = plate.yMax <= power.yMin + 0.5f && plate.yMin >= you.yMax - 0.5f && power.yMin - plate.yMax < 0.05f * sz.y;
                bool onScreen = plate.xMin >= 0f && plate.xMax <= sz.x;
                Check("pick-caption-clear-of-fighters-" + sz.x + "x" + sz.y, clear && above && onScreen, detail + " arena " + arena + " you " + you + " power " + power);
                Check("pick-caption-fits-two-lines-" + sz.x + "x" + sz.y, fits, detail);
            }

            // ---- power row: one shared helper, sprites, no pedestal / code-drawn icons ----
            string badger = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Badger.cs");
            string powers = Slice(badger, "void DrawBadgerPowers(", "bool BadgerPowerTile(");
            Check("one-shared-tile-helper", Count(powers, "BadgerPowerTile(") == 1 && !powers.Contains("BadgerButton(rr") && !powers.Contains("DrawPopupButton"), "");
            Check("ice-badge-on-frozen", powers.Contains("if (frozenOut) DrawBadgerIceBadge(rr);"), "");
            string tile = Slice(badger, "bool BadgerPowerTile(", "static Color Fade(");
            Check("tile-flat-no-pedestal", !tile.Contains("DrawPopupButton") && tile.Contains("DrawBadgerPowerIcon("), "");
            Check("no-code-drawn-icons", !badger.Contains("PLACEHOLDER art") && !badger.Contains("spray can: dark outline") && badger.Contains("SpriteCatalog.PowerIcon(p)"), "");
            foreach (var p in new[] { BadgerPower.X2, BadgerPower.X3, BadgerPower.HotSauce, BadgerPower.FreezeSpray })
            {
                var spr = SpriteCatalog.PowerIcon(p);
                Check("icon-sprite-" + p, spr != null && spr.texture != null && spr.texture.width > 32, spr != null ? spr.texture.width + "x" + spr.texture.height : "null");
            }
            Check("names-from-mock", FlockFiveApp.BadgerPowerTileName(BadgerPower.X2) == "Double" && FlockFiveApp.BadgerPowerTileName(BadgerPower.X3) == "Triple"
                && FlockFiveApp.BadgerPowerTileName(BadgerPower.HotSauce) == "Hot Sauce" && FlockFiveApp.BadgerPowerTileName(BadgerPower.FreezeSpray) == "Freeze", "");
            foreach (var n in new[] { "double", "triple", "hotsauce", "freeze" })
            {
                var imp = AssetImporter.GetAtPath("Assets/_Project/Art/Resources/Sprites/fx_power_" + n + ".png") as TextureImporter;
                var refImp = AssetImporter.GetAtPath("Assets/_Project/Art/Resources/Sprites/fx_padlock.png") as TextureImporter;
                bool same = imp != null && refImp != null && imp.textureType == refImp.textureType && imp.spriteImportMode == refImp.spriteImportMode
                    && imp.alphaIsTransparency == refImp.alphaIsTransparency && imp.mipmapEnabled == refImp.mipmapEnabled && imp.filterMode == refImp.filterMode;
                Check("import-like-ui-sprites-" + n, same, imp == null ? "missing" : imp.textureType + " " + imp.spriteImportMode);
            }

            // ---- #170 nits: tight gate rects, 4-arg PressPasses wired into the app ----
            string coach = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            int judgeAt = coach.IndexOf("OffTargetVerdict JudgeOffTargetTap(", System.StringComparison.Ordinal);
            int judgeEnd = judgeAt >= 0 ? coach.IndexOf("bool GloveArmedOn(", judgeAt, System.StringComparison.Ordinal) : -1;
            string judgeBody = judgeAt >= 0 && judgeEnd > judgeAt ? coach.Substring(judgeAt, judgeEnd - judgeAt) : "";
            Check("gate-uses-4arg-press-passes",
                judgeBody.Contains("BadgerFrozenUi.PressPasses(pos, default, _bgGateToggle, _bgGateFreeze)")
                && coach.Contains("_bgGateFreeze = BadgerGateFreezeRect();"), "");
            Check("gate-no-union-rect", !badger.Contains("one rect over both") && !badger.Contains("Mathf.Min(hs.xMin, fz.xMin)"), "");
            var hot = new Rect(130, 520, 80, 70); var fz = new Rect(218, 520, 80, 70); var between = new Vector2(214, 555);
            Check("gate-gap-between-buttons-eaten", !BadgerFrozenUi.PressPasses(between, default, hot, fz)
                && BadgerFrozenUi.PressPasses(hot.center, default, hot, fz) && BadgerFrozenUi.PressPasses(fz.center, default, hot, fz), "");
            Check("frozen-copy-untouched", BadgerCopy.FreezeSprayFrozen == "Frozen badger.\nFreeze Spray is on hold.", "");

            // ---- b128 power-level balance & regression checks ----
            CheckPowerBalance(Check);

            string end = fail == 0 ? "BUILD128_OK " + pass : "BUILD128_FAIL " + fail + " passed " + pass;
            sb.AppendLine(end);
            File.WriteAllText(Out, sb.ToString());
            Debug.Log("[build128] " + end);
            if (fail > 0) throw new System.Exception(end);
        }

        // Batch: the badger suites that are not in RunEditorTests (b110, b123, b127) plus this one.
        public static void RunBadgerSet()
        {
            void Suite(string n, System.Action a)
            {
                try { a(); Debug.Log("[badgerset] " + n + " OK"); }
                catch (System.Exception ex) { Debug.LogError("[badgerset] " + n + " THREW " + ex.Message); }
            }
            Suite("build110-dialog", Build110BadgerDialogTests.Run);
            Suite("build110-freeze-frozen", Build110FreezeFrozenTests.Run);
            Suite("build123-tutorial", Build123BadgerTutorialTests.Run);
            Suite("build127", Build127Tests.Run);
            Suite("build128", Run);
            Debug.Log("BADGER_SET_DONE");
        }

        static void CheckPowerBalance(System.Action<string, bool, string> Check)
        {
            // Visit 1 (L15) first-boss curve: mostly 2-3 tiles (15/16) with one 5, even after StrongerTiles twist.
            BadgerSchedule.BossMixCounts(1, out int v1Twos, out int v1Threes, out int v1Fives);
            int[] v1Twist = BadgerPolish.BossTiles(1, 77);
            int v1Low = 0, v1FiveTwist = 0, v1TwistSum = 0;
            for (int i = 0; i < v1Twist.Length; i++)
            {
                v1TwistSum += v1Twist[i];
                if (v1Twist[i] <= 3) v1Low++;
                if (v1Twist[i] == 5) v1FiveTwist++;
            }
            Check("balance-l15-first-boss-curve",
                v1Twos == 10 && v1Threes == 5 && v1Fives == 1
                && BadgerSchedule.BossTileSum(1) == 40
                && v1Low == 15 && v1FiveTwist == 1 && v1TwistSum == 41,
                "base=" + v1Twos + "/" + v1Threes + "/" + v1Fives + " twistSum=" + v1TwistSum + " low=" + v1Low);

            // Smooth progression across visits 1..7: strictly rising sum & fives, step <= 5, real faces only, cap at 7+.
            bool smooth = true;
            int prevSum = -1, prevFives = -1;
            string smoothDetail = "";
            for (int v = 1; v <= 7; v++)
            {
                BadgerSchedule.BossMixCounts(v, out int c2, out int c3, out int c5);
                int sum = BadgerSchedule.BossTileSum(v);
                if (c2 + c3 + c5 != BadgerSchedule.Tiles) { smooth = false; smoothDetail = "v" + v + " len"; break; }
                if (v > 1 && (sum <= prevSum || sum - prevSum > 5 || c5 <= prevFives))
                {
                    smooth = false;
                    smoothDetail = "v" + v + " sum=" + sum + " prev=" + prevSum + " c5=" + c5;
                    break;
                }
                prevSum = sum;
                prevFives = c5;
            }
            bool capped = BadgerSchedule.BossTileSum(7) == 63 && BadgerSchedule.BossTileSum(50) == 63;
            Check("balance-smooth-progression", smooth && capped, smoothDetail);

            // Forced tutorial slam (coach move 3) lands as chip damage only (<= ForcedSlamChipCap == 1).
            var coach = new BadgerFight(1, 19,
                new[] { 5, 3, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 },
                new[] { 2, 5, 5, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 }, true);
            bool coachOk = true;
            BadgerRound r3 = default;
            BadgerDontCare slam3 = default;
            for (int m = 1; m <= 3; m++)
            {
                if (coach.BossPick() < 0) { coachOk = false; break; }
                int pPick = coach.GuidedTile;
                if (pPick < 0 || !coach.PlayerPick(pPick)) { coachOk = false; break; }
                coach.TryDontCare(_ => 99, out var slam);
                if (m == 3) slam3 = slam;
                if (!coach.Resolve(out var rr)) { coachOk = false; break; }
                if (m == 3) r3 = rr;
            }
            Check("balance-forced-tutorial-slam-chip-only",
                coachOk && slam3.Forced && slam3.Hit && r3.DontCare && r3.Halved
                && BadgerFight.ForcedSlamChipCap == 1 && r3.BossGained <= BadgerFight.ForcedSlamChipCap && r3.BossGained > 0,
                "forced=" + slam3.Forced + " bossGain=" + r3.BossGained + " bossHoney=" + r3.BossHoney);

            // Non-forced slam still lets the badger score full honey when he wins.
            var regular = new BadgerFight(1, 23,
                new[] { 3, 3, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 },
                new[] { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, false);
            regular.BossPick(); regular.PlayerPick(0); regular.TryDontCare(_ => 99, out _); regular.Resolve(out _);
            regular.BossPick(); regular.PlayerPick(1);
            bool regHit = regular.TryDontCare(_ => 0, out var regSlam);
            regular.Resolve(out var regRound);
            Check("balance-regular-slam-keeps-full-boss-score",
                regHit && !regSlam.Forced && regRound.Halved && regRound.BossGained == regRound.BossHoney,
                "bossGain=" + regRound.BossGained + " bossHoney=" + regRound.BossHoney);

            // Desperate slam bump is tuned to +10% (less late-fight RNG spike).
            Check("balance-desperate-slam-bump-10",
                BadgerPolish.DesperateChanceAdd == 10
                && BadgerPolish.SlamChance(15, BadgerMood.Desperate) == 25
                && BadgerPolish.SlamChance(15, BadgerMood.Rattled) == 15,
                "add=" + BadgerPolish.DesperateChanceAdd);

            // 0-coin playability: a strong deck beats Visit 1 without spending any coins across seeded runs.
            int keepCoins = Purse.Coins;
            try
            {
                if (keepCoins > 0) Purse.TrySpend(keepCoins);
                int zeroCoinWins = 0;
                int[] strongDeck = { 5, 5, 5, 5, 5, 5, 3, 3, 3, 3, 3, 3, 3, 3, 2, 2 };
                for (int seed = 1; seed <= 10; seed++)
                {
                    var f = new BadgerFight(1, seed, strongDeck, BadgerPolish.BossTiles(1, seed), false);
                    while (f.Result == BadgerResult.Playing)
                    {
                        int bIx = f.BossPick();
                        int bVal = f.BossHoney(bIx);
                        int best = -1, bestVal = 99;
                        for (int i = 0; i < f.PlayerCount; i++)
                        {
                            if (!f.PlayerOpen(i)) continue;
                            int v = f.PlayerHoney(i);
                            if (v > bVal && v < bestVal) { best = i; bestVal = v; }
                        }
                        if (best < 0)
                        {
                            for (int i = 0; i < f.PlayerCount; i++)
                            {
                                if (!f.PlayerOpen(i)) continue;
                                if (best < 0 || f.PlayerHoney(i) < f.PlayerHoney(best)) best = i;
                            }
                        }
                        f.PlayerPick(best);
                        f.TryDontCare(out _);
                        f.Resolve(out _);
                    }
                    if (f.Result == BadgerResult.PlayerWon) zeroCoinWins++;
                }
                Check("balance-zero-coin-playable-l15", zeroCoinWins >= 9 && Purse.Coins == 0,
                    "wins=" + zeroCoinWins + "/10 coins=" + Purse.Coins);
            }
            finally
            {
                if (Purse.Coins < keepCoins) Purse.Credit(keepCoins - Purse.Coins);
            }
        }

        static string Slice(string s, string a, string b)
        {
            int i = s.IndexOf(a); if (i < 0) return "";
            int j = s.IndexOf(b, i + a.Length); if (j < 0) j = s.Length;
            return s.Substring(i, j - i);
        }

        static int Count(string s, string k) { int n = 0, i = 0; while ((i = s.IndexOf(k, i)) >= 0) { n++; i += k.Length; } return n; }
    }
}
#endif
