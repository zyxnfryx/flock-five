#if UNITY_EDITOR
using UnityEngine;

namespace FlockFive.Editor
{
    // b125 (Brandon, build 124 on a 1206x2622 iPhone): the "Pick a bet. Tap Deal." glove
    // aims at and taps DEAL only, never the + disc, at point and native-pixel sizes.
    public static class PokerDealGloveTests
    {
        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[poker-deal-glove] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[poker-deal-glove] FAIL " + name + " " + detail);
                }
            }

            var wins = new[]
            {
                new Vector2(402f, 874f), new Vector2(360f, 780f), new Vector2(412f, 915f), new Vector2(820f, 1180f),
                new Vector2(1206f, 2622f), new Vector2(1179f, 2556f), new Vector2(1080f, 2400f),
            };
            float? keep = DeviceFit.TestWindow;
            try
            {
                for (int i = 0; i < wins.Length; i++)
                {
                    float w = wins[i].x, h = wins[i].y;
                    DeviceFit.TestWindow = w / h;
                    float ps = DeviceFit.Ui(w, h);
                    var deal = FlockFiveApp.PokerDealRect(w, h, new Rect(0f, 0f, w, h));
                    float side = Mathf.Clamp(30f * ps, 26f, 36f * ps);
                    // Beside DEAL (the table) and a + disc lower than DEAL (the old pick-the-lower case).
                    var beside = new Rect(deal.x - 12f * ps - side, deal.center.y - side * 0.5f, side, side);
                    var lower = new Rect(deal.x - 12f * ps - side, deal.yMax - side * 0.25f, side, side);
                    foreach (var plus in new[] { beside, lower })
                    {
                        var aim = FlockFiveApp.PokerBetGloveAim(plus, deal, w, h, 0f, 0f, ps);
                        var tap = FlockFiveApp.PokerBetGloveTap(plus, deal);
                        // Brandon t454 (changed b125, was: the upright hand outline within 8 pt of a
                        // DEAL edge and off DEAL, which left the drawn 45-degree fingertip on the + disc):
                        // the fingertip lands on the painted DEAL button, and the hand as drawn (rising at
                        // GloveBelowDeg, dip up and down) stays off the + disc and the DEAL word and
                        // inside the field.
                        var cap = PushButton.FlowerCap(deal);
                        var word = FlockFiveApp.CoachTapLabel(cap);
                        float dh = FlockFiveApp.GloveDh(ps);
                        var hand0 = FlockFiveApp.PokerBetHandRect(aim, dh, 0f);
                        var hand1 = FlockFiveApp.PokerBetHandRect(aim, dh, 1f);
                        var body = hand0;
                        float dealGap = 0f;
                        bool handOff = !hand0.Overlaps(plus) && !hand1.Overlaps(plus)
                            && !hand0.Overlaps(word) && !hand1.Overlaps(word)
                            && FlockFiveApp.GloveInside(hand0, 0f, 0f, w, h) && FlockFiveApp.GloveInside(hand1, 0f, 0f, w, h);
                        bool ok = tap == deal && FlockFiveApp.PokerDealPainted(deal, aim) && !plus.Contains(aim) && handOff;
                        Check("deal-only-" + (int)w + (plus == lower ? "-plus-lower" : "-plus-beside"), ok,
                            "aim " + aim + " body " + body + " deal " + deal + " plus " + plus
                            + " dealGap " + dealGap.ToString("0.0") + " tapDeal " + (tap == deal));
                    }
                }
                // No DEAL rect yet: the + disc is the fallback so the hand is not lost.
                var none = FlockFiveApp.PokerBetGloveTap(new Rect(10f, 10f, 30f, 30f), default);
                Check("no-deal-falls-back", none.width > 2f, none.ToString());
            }
            finally
            {
                DeviceFit.TestWindow = keep;
            }

            string src = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            Check("copy-unchanged", src.Contains("const string PokerBetLine = \"Pick a bet.\\nTap Deal.\";"), "");
            Check("both-ticks-tap-deal",
                Count(src, "PokerBetGloveTap(") == 2 && src.IndexOf("plus.width >= 8f ? plus : deal") < 0
                && src.IndexOf("plusNow.width >= 8f ? plusNow : dealNow") < 0, "");
            if (fail > 0) throw new System.Exception("poker-deal-glove " + fail);
        }

        static float RectGap(Rect r, Vector2 p)
        {
            float dx = Mathf.Max(0f, Mathf.Max(r.xMin - p.x, p.x - r.xMax));
            float dy = Mathf.Max(0f, Mathf.Max(r.yMin - p.y, p.y - r.yMax));
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static int Count(string s, string needle)
        {
            int n = 0, at = 0;
            while ((at = s.IndexOf(needle, at, System.StringComparison.Ordinal)) >= 0) { n++; at += needle.Length; }
            return n;
        }
    }
}
#endif
