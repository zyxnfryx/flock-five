#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // Build 83 pass c3: REWARD popup choice (10d-10i), shared offer sizing (10c), clear caption (10b),
    // mid-clear offer removed (10d), home caption at the top (11/11b).
    static class Build83TestsC3
    {
        [MenuItem("Flock Five/Build 83c3 Tests")]
        public static void Run()
        {
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[build83c3] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }
            var face = new Rect(160f, 600f, 860f, 520f);
            var two = FlockFiveApp.LayoutRewardChoice(face, 1179f, 2556f, true);
            var one = FlockFiveApp.LayoutRewardChoice(face, 1179f, 2556f, false);
            // Critique gate Dec 31 (Magi 2-of-3): Collect is the wide top slot, 2X COINS the smaller one below.
            Check("reward-collect-primary-wider", two.HasSecondary && two.Secondary.width < two.Primary.width && two.Secondary.height <= two.Primary.height,
                "pri " + two.Primary + " sec " + two.Secondary);
            Check("reward-2x-under-collect", two.Secondary.y > two.Primary.yMax && Mathf.Abs(two.Secondary.center.x - two.Primary.center.x) < 0.5f, "");
            {
                var flower = new Rect(0f, two.Primary.y - 8f, 1179f, 2556f - (two.Primary.y - 8f));
                var plain = new RewardChoiceInput.Leftovers();
                Check("reward-top-slot-is-collect", WinTap(two.Primary.center, flower, two, true, plain) == RewardChoiceInput.Tap.Collect, "top wide slot");
                Check("reward-lower-slot-is-2x", WinTap(two.Secondary.center, flower, two, true, plain) == RewardChoiceInput.Tap.Watch, "lower smaller slot");
                Check("reward-noad-slot-is-collect", WinTap(one.Primary.center, flower, one, false, plain) == RewardChoiceInput.Tap.Collect && !one.HasSecondary, "single Collect");
            }
            Check("reward-double-label", FlockFiveApp.WinDoubleLabel(FlockFiveApp.RewardCoinsDoubleWord, 25) == "2X COINS $25 \u2192 $50",
                FlockFiveApp.WinDoubleLabel(FlockFiveApp.RewardCoinsDoubleWord, 25));
            foreach (var size in new[] { new Vector2(402f, 874f), new Vector2(412f, 892f), new Vector2(360f, 780f), new Vector2(820f, 1180f) })
            {
                var f = new Rect(size.x * 0.12f, size.y * 0.22f, size.x * 0.76f, size.y * 0.22f);
                var lay2 = FlockFiveApp.LayoutRewardChoice(f, size.x, size.y, true);
                var lay1 = FlockFiveApp.LayoutRewardChoice(f, size.x, size.y, false);
                string tag = "reward-" + Mathf.RoundToInt(size.x) + "x" + Mathf.RoundToInt(size.y);
                float gap = lay2.Secondary.y - lay2.Primary.yMax;
                Check(tag + "-tap-48pt",
                    lay2.Primary.height >= FlockFiveApp.WinMinTapPt && lay2.Secondary.height >= FlockFiveApp.WinMinTapPt && lay1.Primary.height >= FlockFiveApp.WinMinTapPt,
                    "collect " + lay2.Primary.height.ToString("0.0") + " 2x " + lay2.Secondary.height.ToString("0.0") + " lone " + lay1.Primary.height.ToString("0.0"));
                Check(tag + "-gap-12pt", gap >= FlockFiveApp.WinMinGapPt, "gap " + gap.ToString("0.0"));
                Check(tag + "-collect-over-2x",
                    lay2.HasSecondary && lay2.Secondary.width < lay2.Primary.width && lay2.Secondary.height < lay2.Primary.height
                    && lay2.Secondary.y > lay2.Primary.yMax && Mathf.Abs(lay2.Secondary.center.x - lay2.Primary.center.x) < 0.5f
                    && lay2.Secondary.yMax <= size.y,
                    "collect " + lay2.Primary + " 2x " + lay2.Secondary);
                Check(tag + "-noad-single-collect", !lay1.HasSecondary && Mathf.Abs(lay1.Primary.width - lay2.Primary.width) < 0.5f
                    && Mathf.Abs(lay1.Primary.height - lay2.Primary.height) < 0.5f, "lone " + lay1.Primary);
                Debug.Log("[build83c3] SIZE " + tag + " collect " + lay2.Primary.width.ToString("0.0") + "x" + lay2.Primary.height.ToString("0.0")
                    + " 2x " + lay2.Secondary.width.ToString("0.0") + "x" + lay2.Secondary.height.ToString("0.0")
                    + " gap " + gap.ToString("0.0") + " lone " + lay1.Primary.width.ToString("0.0") + "x" + lay1.Primary.height.ToString("0.0"));
            }
            // Daily Bonus keeps the shared offer: wide green 2X on top, smaller wood Collect (0.62 wide) below.
            {
                float ds = 1.2f;
                var daily = FlockFiveApp.OfferButtons(200f, 10f, 300f, ds, true);
                float bh = Mathf.Max(78f * ds, 68f);
                float sh = Mathf.Max(bh * 0.80f, 54f);
                string dailySrc = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.DailyBonus.cs");
                string choiceSrc = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.RewardChoice.cs");
                Check("daily-offer-unchanged",
                    Mathf.Abs(daily.Primary.width - 300f) < 0.01f && Mathf.Abs(daily.Primary.height - bh) < 0.01f
                    && Mathf.Abs(daily.Secondary.width - 300f * 0.62f) < 0.01f && Mathf.Abs(daily.Secondary.height - sh) < 0.01f
                    && Mathf.Abs(daily.Secondary.y - (daily.Primary.yMax + 14f * ds)) < 0.01f
                    && dailySrc.Contains("if (chrome == 3) { watch = lay.Primary; collect = lay.Secondary; }")
                    && dailySrc.Contains("DrawOfferChoice(lay, adOn, adOn ? watchHeld : collectHeld, collectHeld, fade, s, DailyCollectLabel)")
                    && choiceSrc.Contains("var face = DrawPopupButton(priR, priHeld, PopupTint.Green);")
                    && choiceSrc.Contains("var sf = DrawPopupButton(lay.Secondary, secHeld, PopupTint.Wood);"),
                    "daily " + daily.Primary + " " + daily.Secondary);
            }
            // Local metrics (no analytics pipeline in the repo): counters and the day-1 flag.
            {
                string[] keys = { WinChoiceMetrics.ShowsKey, WinChoiceMetrics.TapsKey, WinChoiceMetrics.EarnedKey, WinChoiceMetrics.InstallKey, WinChoiceMetrics.Day1Key };
                var had = new bool[keys.Length];
                var iv = new int[keys.Length];
                var sv = new string[keys.Length];
                for (int k = 0; k < keys.Length; k++)
                {
                    had[k] = PlayerPrefs.HasKey(keys[k]);
                    iv[k] = PlayerPrefs.GetInt(keys[k], 0);
                    sv[k] = PlayerPrefs.GetString(keys[k], "");
                    PlayerPrefs.DeleteKey(keys[k]);
                }
                try
                {
                    var d0 = new System.DateTime(2027, 3, 10, 9, 0, 0);
                    WinChoiceMetrics.NoteOpen(d0, false);
                    WinChoiceMetrics.NoteOpen(d0.AddHours(5), false);
                    bool sameDayUndecided = WinChoiceMetrics.Day1 == -1;
                    WinChoiceMetrics.NoteOpen(d0.AddDays(1).AddHours(2), false);
                    Check("metric-day1-next-day", sameDayUndecided && WinChoiceMetrics.Day1 == 1, "d1 " + WinChoiceMetrics.Day1);
                    PlayerPrefs.DeleteKey(WinChoiceMetrics.InstallKey);
                    PlayerPrefs.DeleteKey(WinChoiceMetrics.Day1Key);
                    WinChoiceMetrics.NoteOpen(d0, false);
                    WinChoiceMetrics.NoteOpen(d0.AddDays(3), false);
                    Check("metric-day1-skipped-day", WinChoiceMetrics.Day1 == 0, "d1 " + WinChoiceMetrics.Day1);
                    PlayerPrefs.DeleteKey(WinChoiceMetrics.InstallKey);
                    PlayerPrefs.DeleteKey(WinChoiceMetrics.Day1Key);
                    WinChoiceMetrics.NoteOpen(d0, true);
                    WinChoiceMetrics.NoteOpen(d0.AddDays(1), true);
                    Check("metric-day1-prior-install-unknown", WinChoiceMetrics.Day1 == -1, "d1 " + WinChoiceMetrics.Day1);
                    int s0 = WinChoiceMetrics.Shows, t0 = WinChoiceMetrics.DoubleTaps, e0 = WinChoiceMetrics.DoubleEarned;
                    WinChoiceMetrics.NoteShow();
                    WinChoiceMetrics.NoteShow();
                    WinChoiceMetrics.NoteDoubleTap();
                    WinChoiceMetrics.NoteDoubleEarned();
                    Check("metric-counters", WinChoiceMetrics.Shows == s0 + 2 && WinChoiceMetrics.DoubleTaps == t0 + 1 && WinChoiceMetrics.DoubleEarned == e0 + 1,
                        WinChoiceMetrics.Shows + " " + WinChoiceMetrics.DoubleTaps + " " + WinChoiceMetrics.DoubleEarned);
                }
                finally
                {
                    for (int k = 0; k < keys.Length; k++)
                    {
                        PlayerPrefs.DeleteKey(keys[k]);
                        if (!had[k]) continue;
                        if (keys[k] == WinChoiceMetrics.InstallKey) PlayerPrefs.SetString(keys[k], sv[k]);
                        else PlayerPrefs.SetInt(keys[k], iv[k]);
                    }
                    PlayerPrefs.Save();
                }
            }
            Check("reward-below-card", two.Primary.y >= face.yMax, "");
            Check("reward-noad-single-collect", !one.HasSecondary && Mathf.Abs(one.Primary.width - two.Primary.width) < 0.5f, "single primary");
            Check("reward-words", FlockFiveApp.RewardDoubleWord == "2X" && FlockFiveApp.RewardCollectWord == "Collect", "");
            Check("noad-cooldown", !Ads.RewardRepeatAvailable(true, true, 99, 100.0, 99.0), "cooling blocks");
            Check("noad-grace", !Ads.RewardRepeatAvailable(true, true, 0, 100000.0, 0.0), "grace blocks");
            Check("noad-unloaded", !Ads.RewardRepeatAvailable(true, false, 99, 100000.0, 0.0), "");
            Check("ad-ok", Ads.RewardRepeatAvailable(true, true, 99, 100000.0, 0.0), "");
            Check("repeat-place", Ads.PlaceFor(Ads.PlacementRewardRepeat) == RewardedGrant.Place.Repeat, "");
            var clr = FlockFiveApp.LayoutClearOffer(1179f, 2556f);
            var vip = FlockFiveApp.LayoutVipSoft(1179f, 2556f);
            Check("offer-shared-sizing", clr.Skip.width < clr.Watch.width && vip.Skip.width < vip.Go.width && vip.Skip.y > vip.Go.yMax
                && Mathf.Abs(vip.Skip.center.x - vip.Go.center.x) < 0.5f, "");
            Check("clear-caption-question", FlockFiveApp.ClearDoubleLine == "Double your coins?", FlockFiveApp.ClearDoubleLine);
            string src = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            Check("midclear-offer-removed", !src.Contains("yield return OfferClearDouble()"), "");
            Check("reward-holds", src.Contains("RewardChoicePending()"), "tuck gated on the choice");
            string coach = File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            Check("home-caption-top-default", !coach.Contains("y = y0 + (y1 - y0 - h) * 0.36f"), "band top-anchored");
            Debug.Log(fail == 0
                ? "build83c3 tests DONE " + pass + "/" + (pass + fail)
                : "build83c3 tests FAIL " + fail + " failed, " + pass + " passed");
        }

        static RewardChoiceInput.Tap WinTap(Vector2 at, Rect flower, FlockFiveApp.OfferButtonsLayout lay, bool hasAd, RewardChoiceInput.Leftovers leftovers)
        {
            SplashPress.ResetBoard();
            int frame = 6100 + (int)at.x + (int)at.y + (hasAd ? 3 : 9);
            var samples = new System.Collections.Generic.List<SplashPress.Sample>
            {
                new SplashPress.Sample { TouchId = 4, Pos = at, Phase = SplashPress.Phase.Tap },
            };
            var level = new SplashPress.Gesture();
            level.Apply(new SplashPress.Hit { Rect = flower }, true, samples, true, true, frame);
            RewardChoiceInput.Drop(true, leftovers);
            var press = RewardChoiceInput.Resolve(true, hasAd, false, false, lay.Primary, lay.Secondary,
                new SplashPress.Gesture(), new SplashPress.Gesture(), samples, true, true, frame);
            return press.Action;
        }
    }
}
#endif
