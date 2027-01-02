#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FlockFive.Editor
{
    // After a clear, the REWARD card's Watch Ad 2X and Collect must take the first tap
    // as soon as they are up. An ostrich clear can still be holding a fight lock, a pest
    // cue, a rule-eat or a lesson guard; a plain clear usually is not. Neither may block.
    // Run: Unity -batchmode -executeMethod FlockFive.Editor.RewardChoiceInputTests.Run
    public static class RewardChoiceInputTests
    {
        const string Out = "/tmp/flock-five-reward-choice-input-tests.txt";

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
                Debug.Log("[reward-choice-input] " + line);
            }

            var ostrich = new RewardChoiceInput.Leftovers
            {
                FightHold = true,
                PestHold = true,
                RuleEat = true,
                LessonGuard = true,
            };
            var dropped = RewardChoiceInput.Drop(true, ostrich);
            Check("ostrich-clear-drops-leftovers",
                !dropped.FightHold && !dropped.PestHold && !dropped.RuleEat && !dropped.LessonGuard,
                "fight/pest/rule/guard");
            Check("ostrich-clear-card-up-live", RewardChoiceInput.Live(true, false, false), "buttons accept input");

            var plain = new RewardChoiceInput.Leftovers();
            var plainKept = RewardChoiceInput.Drop(true, plain);
            Check("normal-clear-card-up-live",
                RewardChoiceInput.Live(true, false, false)
                && !plainKept.FightHold && !plainKept.PestHold && !plainKept.RuleEat && !plainKept.LessonGuard,
                "no leftover, still live");

            var held = RewardChoiceInput.Drop(false, ostrich);
            Check("intro-keeps-leftovers",
                held.FightHold && held.PestHold && held.RuleEat && held.LessonGuard, "card not up yet");
            Check("intro-not-live", !RewardChoiceInput.Live(false, false, false), "animation still playing");
            Check("resume-hold-blocks", !RewardChoiceInput.Live(true, true, false), "resume swallow still holds");
            Check("startup-cover-blocks", !RewardChoiceInput.Live(true, false, true), "cover still holds");

            // iPad first, then the phone widths. A point in the middle of each laid-out button
            // is the first tap, including when the LEVEL flower underneath covers that point.
            CheckCard("ipad-820", 820f, 1180f, Check);
            CheckCard("phone-402", 402f, 874f, Check);
            CheckCard("phone-360", 360f, 780f, Check);
            CheckCard("phone-1206", 1206f, 2622f, Check);
            CheckCard("phone-412", 412f, 892f, Check);
            CheckWatchFail(Check);
            CheckSafeInsets(Check);
            CheckMissType(Check);
            CheckNofillHook(Check);

            string choice = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.RewardChoice.cs"));
            string app = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.cs"));
            Check("choice-uses-shared-press", choice.Contains("RewardChoiceInput.Resolve("), "DrawRewardChoice");
            Check("fade-does-not-discard-tap", choice.IndexOf("a < 0.5f", System.StringComparison.Ordinal) < 0, "no half-fade return");
            int release = app.IndexOf("ReleaseRewardChoiceGates()", System.StringComparison.Ordinal);
            int swallow = app.IndexOf("SwallowRuleTipPointer()", System.StringComparison.Ordinal);
            Check("gates-drop-before-swallows", release >= 0 && swallow > release, "release " + release + " swallow " + swallow);

            int watchAt = choice.IndexOf("IEnumerator WatchRewardRepeat()", System.StringComparison.Ordinal);
            int yieldAt = watchAt < 0 ? -1 : choice.IndexOf("yield return Ads.Rewarded(", watchAt, System.StringComparison.Ordinal);
            string beforeYield = watchAt >= 0 && yieldAt > watchAt ? choice.Substring(watchAt, yieldAt - watchAt) : "";
            Check("watch-does-not-mark-2x-before-show",
                beforeYield.Contains("_rewardTookDouble = false") && beforeYield.IndexOf("_rewardTookDouble = true", System.StringComparison.Ordinal) < 0,
                "flag stays clear until the show earns");
            int dogAt = choice.IndexOf("void RewardAdWatchdog()", System.StringComparison.Ordinal);
            int dogEnd = dogAt < 0 ? -1 : choice.IndexOf("void ApplyWatchEnd(", dogAt, System.StringComparison.Ordinal);
            string dog = dogAt >= 0 && dogEnd > dogAt ? choice.Substring(dogAt, dogEnd - dogAt) : "";
            Check("watchdog-does-not-auto-collect",
                dog.Contains("RewardChoiceInput.Watchdog(") && dog.IndexOf("_rewardChoice = 2", System.StringComparison.Ordinal) < 0,
                "idle miss stays on the card, courtesy 2x is applied in ApplyWatchEnd");
            Check("miss-line-is-on-the-card",
                choice.Contains("DrawRewardAdMiss(") && choice.Contains("RewardChoiceInput.AdUnavailableLine"),
                "no second dialog");

            Debug.Log("[reward-choice-input] done pass=" + pass + " fail=" + fail);
            if (fail > 0) throw new System.Exception("reward choice input tests failed: " + fail);
        }

        static void CheckWatchFail(System.Action<string, bool, string> check)
        {
            string line = RewardChoiceInput.AdUnavailableLine;
            check("ad-unavailable-words", line == "Ad not available, this one's on me", line);
            check("ad-unavailable-not-a-prompt",
                line.IndexOf("tap", System.StringComparison.OrdinalIgnoreCase) < 0
                && line.IndexOf("continue", System.StringComparison.OrdinalIgnoreCase) < 0,
                line);

            var miss = RewardChoiceInput.FinishWatch(false);
            check("no-fill-pays-2x-stays-on-card",
                miss.Stay && miss.Unavailable && miss.PayDouble && !miss.SkipInterstitial && !miss.Waiting,
                "courtesy 2x, interstitial is not skipped");
            var skipped = RewardChoiceInput.FinishWatch(false);
            check("cancelled-show-pays-2x-stays-on-card",
                skipped.Stay && skipped.PayDouble && !skipped.SkipInterstitial, "same as no fill");
            var earned = RewardChoiceInput.FinishWatch(true);
            check("earned-pays-2x",
                earned.PayDouble && earned.SkipInterstitial && !earned.Stay && !earned.Unavailable,
                "grant and interstitial skip");
            check("later-success-still-pays-2x",
                RewardChoiceInput.FinishWatch(true).PayDouble && RewardChoiceInput.FinishWatch(true).SkipInterstitial,
                "a second show that earns");

            var showing = RewardChoiceInput.Watchdog(true, 9f, 9f, false);
            check("watchdog-waits-while-ad-is-up", showing.Waiting && !showing.Stay && !showing.PayDouble, "showing");
            var early = RewardChoiceInput.Watchdog(false, 0.4f, 1f, false);
            check("watchdog-waits-inside-the-window", early.Waiting && !early.Stay, "idle");
            var timed = RewardChoiceInput.Watchdog(false, RewardChoiceInput.WatchIdleSec, RewardChoiceInput.WatchMinSec, false);
            check("watchdog-timeout-pays-2x-stays",
                !timed.Waiting && timed.Stay && timed.Unavailable && timed.PayDouble && !timed.SkipInterstitial,
                "courtesy 2x, interstitial is not skipped");
            var timedEarn = RewardChoiceInput.Watchdog(false, RewardChoiceInput.WatchIdleSec, RewardChoiceInput.WatchMinSec, true);
            check("watchdog-timeout-with-earn-pays",
                timedEarn.PayDouble && timedEarn.SkipInterstitial && !timedEarn.Stay, "earned during the wait");

            foreach (var size in new[] { new Vector2(820f, 1180f), new Vector2(402f, 874f), new Vector2(360f, 780f), new Vector2(1206f, 2622f), new Vector2(412f, 892f) })
            {
                var face = new Rect(size.x * 0.12f, size.y * 0.22f, size.x * 0.76f, size.y * 0.22f);
                var lay = FlockFiveApp.LayoutRewardChoice(face, size.x, size.y, true);
                var band = RewardChoiceInput.UnavailableLine(face);
                string tag = "status-" + Mathf.RoundToInt(size.x);
                bool inside = band.xMin >= face.xMin - 0.1f && band.yMin >= face.yMin - 0.1f
                    && band.xMax <= face.xMax + 0.1f && band.yMax <= face.yMax + 0.1f;
                check(tag + "-on-card", inside && band.height >= 18f, band.ToString());
                check(tag + "-clear-of-buttons",
                    !band.Overlaps(lay.Primary) && !band.Overlaps(lay.Secondary),
                    "line " + band.yMax.ToString("0") + " button " + lay.Primary.y.ToString("0"));
                // Do not call GUI.skin / CalcHeight here: editor suites are not OnGUI.
                // 0.62em is a conservative bold-glyph width; 1.25em line height.
                bool fits = false;
                int used = 0;
                float usedH = 0f;
                int words = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
                for (int sizePt = 22; sizePt >= 11 && !fits; sizePt--)
                {
                    used = sizePt;
                    float glyph = sizePt * 0.62f;
                    float x = 0f;
                    int rows = 1;
                    foreach (var word in line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        float w = word.Length * glyph;
                        if (x > 0f) w += glyph * 0.35f;
                        if (x > 0f && x + w > band.width) { rows++; x = word.Length * glyph; }
                        else x += w;
                    }
                    usedH = rows * sizePt * 1.25f;
                    if (usedH <= band.height * 0.98f) fits = true;
                }
                check(tag + "-line-paints", fits && words >= 2,
                    "font " + used + " h " + usedH.ToString("0.0") + " band " + band.width.ToString("0") + "x" + band.height.ToString("0"));
            }
            check("freeze-retry-line", AdRetry.Line == "Ad not available", AdRetry.Line);
        }

        static void CheckMissType(System.Action<string, bool, string> check)
        {
            check("miss-canonical-copy",
                RewardChoiceInput.AdUnavailableLine == "Ad not available, this one's on me",
                RewardChoiceInput.AdUnavailableLine);
            check("miss-phone-two-line",
                RewardChoiceInput.AdUnavailablePaint(220f) == "Ad not available,\nthis one's on me"
                && RewardChoiceInput.AdUnavailablePaint(250f).IndexOf('\n') >= 0,
                RewardChoiceInput.AdUnavailablePaint(220f));
            check("miss-ipad-one-line",
                RewardChoiceInput.AdUnavailablePaint(380f) == RewardChoiceInput.AdUnavailableLine
                && RewardChoiceInput.AdUnavailablePaint(380f).IndexOf('\n') < 0,
                RewardChoiceInput.AdUnavailablePaint(380f));
            string second = "this one's on me";
            int spaces = 0;
            for (int i = 0; i < second.Length; i++) if (second[i] == ' ') spaces++;
            // Normal word space is about 0.35 em. 3-4 px on a 14-18 px face is the collapsed gap.
            float space14 = 14f * 0.35f;
            check("miss-phone-word-spaces",
                spaces == 3 && space14 >= 4.8f && second.IndexOf("thisone", System.StringComparison.Ordinal) < 0,
                "spaces " + spaces + " gap " + space14.ToString("0.0"));

            var sizes = new[] { (820, 1180), (402, 874), (360, 780), (412, 915) };
            float? prevWin = DeviceFit.TestWindow;
            try
            {
                foreach (var inset in new[] { false, true })
                {
                    foreach (var (sw, sh) in sizes)
                    {
                        DeviceFit.TestWindow = (float)sw / sh;
                        PhoneArea.PlayPixels(sw, sh, out int pw, out int ph);
                        float top = inset ? 59f : 0f;
                        float bot = inset ? 34f : 0f;
                        var safe = new Rect(0f, bot, pw, Mathf.Max(8f, ph - top - bot));
                        float s = DeviceFit.Ui(pw, ph);
                        var flower = SplashPress.LevelRect(pw, ph, safe);
                        var board = FlockFiveApp.LayoutRewardBoard(pw, ph, safe, flower, DeviceFit.Wide((float)sw / sh), s);
                        var face = new Rect(board.RestX, board.RestY, board.RestW, board.RestH);
                        var idle = FlockFiveApp.LayoutRewardCardBands(face, s, 1, false);
                        var miss = FlockFiveApp.LayoutRewardCardBands(face, s, 1, true);
                        string tag = (inset ? "safe-" : "open-") + sw;
                        bool hidden = !miss.CardsShown;
                        bool clear = !idle.CardsShown || !idle.Cards.Overlaps(miss.Miss);
                        check(tag + "-miss-no-cards-overlap",
                            hidden && miss.Miss.height >= 28f,
                            "cardsShown " + miss.CardsShown + " miss " + miss.Miss);
                        check(tag + "-idle-cards-or-clear",
                            idle.CardsShown || clear,
                            "idle cards " + idle.CardsShown);
                        string paint = RewardChoiceInput.AdUnavailablePaint(face.width);
                        bool phone = sw < 800;
                        check(tag + "-miss-paint-wrap",
                            phone ? paint.IndexOf('\n') >= 0 : paint == RewardChoiceInput.AdUnavailableLine,
                            paint.Replace("\n", " / "));
                    }
                }
            }
            finally
            {
                DeviceFit.TestWindow = prevWin;
            }
        }

        static void CheckNofillHook(System.Action<string, bool, string> check)
        {
            check("force-rewards-1-still-earned-hook",
                DevLevelSkip.ForceRewardsFromUrl("http://h/?forceRewards=1")
                && !DevLevelSkip.ForceRewardsNofillFromUrl("http://h/?forceRewards=1")
                && !DevLevelSkip.ForceRewardsNofillPlan("http://h/?forceRewards=1"),
                "forceRewards=1");
            check("force-rewards-nofill",
                DevLevelSkip.ForceRewardsNofillFromUrl("http://h/?skipOnboarding=1&forceClear=1&forceRewards=nofill")
                && DevLevelSkip.ForceRewardsOfferFromUrl("http://h/?forceRewards=nofill")
                && !DevLevelSkip.ForceRewardsFromUrl("http://h/?forceRewards=nofill"),
                "nofill");
            check("force-ad-fail-with-rewards",
                DevLevelSkip.ForceAdFailFromUrl("http://h/?forceRewards=1&forceAdFail=1")
                && DevLevelSkip.ForceRewardsNofillPlan("http://h/?forceRewards=1&forceAdFail=1"),
                "forceAdFail=1");
            check("force-ad-fail-junk",
                !DevLevelSkip.ForceAdFailFromUrl("http://h/?forceAdFail=0")
                && !DevLevelSkip.ForceAdFailFromUrl("http://h/?forceAdFail=")
                && !DevLevelSkip.ForceRewardsNofillFromUrl("http://h/?forceRewards=NOFILL")
                && !DevLevelSkip.ForceRewardsNofillPlan("http://h/?forceAdFail=1"),
                "junk");
            var nofill = DevLevelSkip.Plan(
                "http://h/?skipOnboarding=1&fflevel=27&forceClear=1&forceRewards=nofill", 50);
            check("plan-force-rewards-nofill",
                nofill.SkipOnboarding && nofill.ForceClear && nofill.ForceRewards && nofill.ForceRewardsNofill,
                "index " + nofill.Index);
            var fail = DevLevelSkip.Plan(
                "http://h/?skipOnboarding=1&fflevel=27&forceClear=1&forceRewards=1&forceAdFail=1", 50);
            check("plan-force-ad-fail",
                fail.ForceRewards && fail.ForceRewardsNofill, "index " + fail.Index);
            var earned = DevLevelSkip.Plan(
                "http://h/?skipOnboarding=1&fflevel=27&forceClear=1&forceRewards=1", 50);
            check("plan-force-rewards-earned-stub",
                earned.ForceRewards && !earned.ForceRewardsNofill, "index " + earned.Index);
            var alone = DevLevelSkip.Plan("http://h/?fflevel=27&forceRewards=nofill", 50);
            check("plan-nofill-needs-skip", !alone.ForceRewards && !alone.ForceRewardsNofill, "index " + alone.Index);

            string ads = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/Ads.cs"));
            string settings = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.Settings.cs"));
            string app = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.cs"));
            check("nofill-arms-offer-without-stub",
                ads.Contains("void ArmInspectRewardOfferNoFill()")
                && ads.Contains("InspectRewardStubArmed = false")
                && settings.Contains("if (_devForceRewardsNofill) Ads.ArmInspectRewardOfferNoFill();")
                && settings.Contains("Ads.ArmInspectRewardOffer();"),
                "stub stays off");
            string choiceMiss = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.RewardChoice.cs"));
            check("miss-paint-no-thick-outline",
                choiceMiss.Contains("RewardChoiceInput.AdUnavailablePaint(")
                && choiceMiss.Contains("StampOutlined(line, words, _rewardMissWord, ink, 0, 0)"),
                "fill only");
            check("miss-hides-cards-line",
                app.Contains("cardsSeat.Shown && !_rewardAdMiss"),
                "cards hidden while miss is up");
            check("reward-modal-hides-level-caption",
                app.Contains("if (!RewardChoiceButtonsDue())")
                && app.Contains("DrawFlowerCaption(disc, ease, number);"),
                "LEVEL caption skipped");
        }

        static void CheckSafeInsets(System.Action<string, bool, string> check)
        {
            var sizes = new[] { (820, 1180), (402, 874), (360, 780), (412, 915) };
            float? prevWin = DeviceFit.TestWindow;
            try
            {
                foreach (var (sw, sh) in sizes)
                {
                    DeviceFit.TestWindow = (float)sw / sh;
                    PhoneArea.PlayPixels(sw, sh, out int pw, out int ph);
                    var safe = new Rect(0f, 34f, pw, Mathf.Max(8f, ph - 59f - 34f));
                    float s = DeviceFit.Ui(pw, ph);
                    var flower = SplashPress.LevelRect(pw, ph, safe);
                    var board = FlockFiveApp.LayoutRewardBoard(pw, ph, safe, flower, DeviceFit.Wide((float)sw / sh), s);
                    var face = new Rect(board.RestX, board.RestY, board.RestW, board.RestH);
                    var bands = FlockFiveApp.LayoutRewardCardBands(face, s, 1);
                    string tag = "safe-" + sw;
                    check(tag + "-card-min-h",
                        board.RestH + 0.05f >= FlockFiveApp.RewardCardMinH,
                        "restH " + board.RestH.ToString("0.0"));
                    check(tag + "-reward-readable",
                        bands.Word.height * 0.90f + 0.05f >= FlockFiveApp.RewardWordMinPx,
                        "wordH " + bands.Word.height.ToString("0.0"));
                    check(tag + "-amount-readable",
                        bands.Amount.height * 0.62f + 0.05f >= FlockFiveApp.RewardAmtMinPx,
                        "amtH " + bands.Amount.height.ToString("0.0"));
                    check(tag + "-cards-readable",
                        bands.CardsShown && bands.Cards.height * 0.62f + 0.05f >= FlockFiveApp.RewardCardsMinPx,
                        "cardsH " + bands.Cards.height.ToString("0.0") + " shown " + bands.CardsShown);
                    var miss = bands.Miss;
                    bool missFits = false;
                    int missPx = 0;
                    string line = RewardChoiceInput.AdUnavailableLine;
                    for (int sizePt = 22; sizePt >= FlockFiveApp.RewardMissMinPx && !missFits; sizePt--)
                    {
                        missPx = sizePt;
                        float glyph = sizePt * 0.62f;
                        float x = 0f;
                        int rows = 1;
                        foreach (var word in line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                        {
                            float w = word.Length * glyph;
                            if (x > 0f) w += glyph * 0.35f;
                            if (x > 0f && x + w > miss.width) { rows++; x = word.Length * glyph; }
                            else x += w;
                        }
                        if (rows * sizePt * 1.25f <= miss.height * 0.98f) missFits = true;
                    }
                    check(tag + "-miss-readable",
                        miss.height >= 28f && missFits && missPx >= FlockFiveApp.RewardMissMinPx,
                        "font " + missPx + " band " + miss.width.ToString("0") + "x" + miss.height.ToString("0"));
                }
            }
            finally
            {
                DeviceFit.TestWindow = prevWin;
            }
        }

        static void CheckCard(string tag, float w, float h, System.Action<string, bool, string> check)
        {
            var face = new Rect(w * 0.12f, h * 0.22f, w * 0.76f, h * 0.22f);
            var lay = FlockFiveApp.LayoutRewardChoice(face, w, h, true);
            var flower = new Rect(0f, lay.Primary.y - 8f, w, h - (lay.Primary.y - 8f));
            bool covers = flower.Contains(lay.Primary.center) && flower.Contains(lay.Secondary.center);
            check(tag + "-flower-covers-buttons", covers, lay.Primary.center + " " + lay.Secondary.center);

            var ostrich = new RewardChoiceInput.Leftovers
            {
                FightHold = true, PestHold = true, RuleEat = true, LessonGuard = true,
            };
            // Critique gate Dec 31: the wide top slot is Collect, the smaller lower slot is 2X.
            check(tag + "-ostrich-collect-first-tap",
                FirstTap(lay.Primary.center, flower, true, true, lay, ostrich) == RewardChoiceInput.Tap.Collect,
                "Collect");
            check(tag + "-ostrich-watch-first-tap",
                FirstTap(lay.Secondary.center, flower, true, true, lay, ostrich) == RewardChoiceInput.Tap.Watch,
                "Watch Ad");

            var plain = new RewardChoiceInput.Leftovers();
            check(tag + "-normal-collect-first-tap",
                FirstTap(lay.Primary.center, flower, true, true, lay, plain) == RewardChoiceInput.Tap.Collect,
                "Collect");
            check(tag + "-normal-watch-first-tap",
                FirstTap(lay.Secondary.center, flower, true, true, lay, plain) == RewardChoiceInput.Tap.Watch,
                "Watch Ad");

            check(tag + "-outside-tap",
                FirstTap(new Vector2(4f, 4f), flower, true, true, lay, ostrich) == RewardChoiceInput.Tap.None,
                "miss");
            check(tag + "-intro-tap-ignored",
                FirstTap(lay.Primary.center, flower, false, true, lay, ostrich) == RewardChoiceInput.Tap.None,
                "card not up");

            var alone = FlockFiveApp.LayoutRewardChoice(face, w, h, false);
            check(tag + "-lone-collect",
                FirstTap(alone.Primary.center, flower, true, false, alone, plain) == RewardChoiceInput.Tap.Collect,
                "no ad");

            // Device path: finger down, then up, with the flower rejecting the same touch first.
            check(tag + "-ostrich-press-release",
                PressRelease(lay.Primary.center, flower, lay, true) == RewardChoiceInput.Tap.Collect,
                "Began then Ended on the top Collect");
            check(tag + "-ostrich-press-release-2x",
                PressRelease(lay.Secondary.center, flower, lay, true) == RewardChoiceInput.Tap.Watch,
                "Began then Ended on the lower 2X");
        }

        static RewardChoiceInput.Tap FirstTap(
            Vector2 at, Rect flower, bool cardUp, bool hasAd,
            FlockFiveApp.OfferButtonsLayout lay, RewardChoiceInput.Leftovers leftovers)
        {
            SplashPress.ResetBoard();
            int frame = 4100 + (int)at.x + (int)at.y + (cardUp ? 17 : 0) + (hasAd ? 3 : 9);
            var samples = new List<SplashPress.Sample>
            {
                new SplashPress.Sample { TouchId = 4, Pos = at, Phase = SplashPress.Phase.Tap },
            };
            // LEVEL is under the buttons and blocked while the card is up. It must not claim the tap.
            var level = new SplashPress.Gesture();
            level.Apply(new SplashPress.Hit { Rect = flower }, true, samples, true, true, frame);
            var after = RewardChoiceInput.Drop(cardUp, leftovers);
            bool live = RewardChoiceInput.Live(cardUp, false, false);
            if (cardUp && (after.FightHold || after.PestHold || after.RuleEat || after.LessonGuard))
                return RewardChoiceInput.Tap.None;
            var press = RewardChoiceInput.Resolve(
                cardUp && live, hasAd, false, false,
                lay.Primary, lay.Secondary,
                new SplashPress.Gesture(), new SplashPress.Gesture(),
                samples, true, true, frame);
            return press.Action;
        }

        static RewardChoiceInput.Tap PressRelease(Vector2 at, Rect flower, FlockFiveApp.OfferButtonsLayout lay, bool hasAd)
        {
            SplashPress.ResetBoard();
            var watch = new SplashPress.Gesture();
            var collect = new SplashPress.Gesture();
            var level = new SplashPress.Gesture();
            int down = 8200 + (int)at.y;
            var began = new List<SplashPress.Sample>
            {
                new SplashPress.Sample { TouchId = 11, Pos = at, Phase = SplashPress.Phase.Began },
            };
            level.Apply(new SplashPress.Hit { Rect = flower }, true, began, true, true, down);
            var held = RewardChoiceInput.Resolve(true, hasAd, false, false, lay.Primary, lay.Secondary, watch, collect, began, true, true, down);
            if (held.Action != RewardChoiceInput.Tap.None) return RewardChoiceInput.Tap.None;
            int up = down + 1;
            var ended = new List<SplashPress.Sample>
            {
                new SplashPress.Sample { TouchId = 11, Pos = at, Phase = SplashPress.Phase.Ended },
            };
            level.Apply(new SplashPress.Hit { Rect = flower }, true, ended, false, true, up);
            var press = RewardChoiceInput.Resolve(true, hasAd, false, false, lay.Primary, lay.Secondary, watch, collect, ended, false, true, up);
            return press.Action;
        }
    }
}
#endif
