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
                        var body = FlockFiveApp.PaintGloveRect(aim, ps, 0f);
                        // The aim is the glove pivot, not the drawn hand. Same measure as TipPillTests
                        // poker-bet-glove-off-the-amount: the painted hand sits within 8 pt of a DEAL
                        // edge (8 px at 402, scaled by the point scale on native pixels), off DEAL and
                        // off the + disc.
                        float pt = w >= 1000f ? 3f : 1f;
                        float dealGap = Mathf.Min(
                            Mathf.Abs(body.yMin - deal.yMax),
                            Mathf.Min(Mathf.Abs(body.xMin - deal.xMax), Mathf.Abs(deal.xMin - body.xMax)));
                        bool ok = tap == deal && dealGap <= 8f * pt && !plus.Contains(aim) && !deal.Contains(aim)
                            && !body.Overlaps(plus) && !body.Overlaps(deal);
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
