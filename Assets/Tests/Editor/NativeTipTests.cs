#if UNITY_EDITOR
using UnityEngine;

namespace FlockFive.Editor
{
    // Live build 124 on iPhone (Brandon, 2026-12-03): "This tool tip is very broken on iPhone",
    // "I know there's a lot of tool tip work and focusing on iPad. It just feels like iPhone getting
    // forgotten, so let's have increased diligence here". The game lays out in native pixels, so a
    // 1206x2622 phone failed TipPill.PhoneField (< 520) and every home tip fell to the wide-field
    // seat between the rails and Goldie: a narrow tall plate with the words cut on both sides.
    // Tips now lay out in points (TipPill.PointScale) and scale back up. A native phone gets the
    // full-width 3-row phone band Brandon approved on 2026-11-29, exactly 3x the 402/393/360 band.
    public static class NativeTipTests
    {
        struct Field { public string Tag; public int W, H, K; public float Top, Bot; }

        static readonly Field[] Natives =
        {
            new Field { Tag = "1206x2622", W = 1206, H = 2622, K = 3, Top = 186f, Bot = 102f },
            new Field { Tag = "1179x2556", W = 1179, H = 2556, K = 3, Top = 177f, Bot = 102f },
            new Field { Tag = "1080x2400", W = 1080, H = 2400, K = 3, Top = 120f, Bot = 72f },
        };

        static readonly string[] Spots =
        {
            "home.intro", "home.daily", "home.poker", "home.anchored", "adopt.greet", "daily.claim",
            "coach.line", "coach.rule", "poker.table",
        };

        static readonly string[] HomeLines =
        {
            "Look, a bird followed you home!", "Tap your bird for a closer look.", "Tap Daily for a bonus!",
            "Tap to claim!", "You earned coins!\nTap poker to bet them.", "Tap a card to hold it, then tap Draw.",
            "Crowns with crowns.\nBows with bows! Five a set.",
        };

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[native-tips] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[native-tips] FAIL " + name + " " + detail);
                }
            }

            // Point fields keep k = 1, so every existing point-size check is unchanged.
            Check("point-fields-stay-points",
                TipPill.PointScale(402f, 874f) == 1 && TipPill.PointScale(360f, 780f) == 1
                && TipPill.PointScale(360f, 800f) == 1 && TipPill.PointScale(412f, 915f) == 1
                && TipPill.PointScale(820f, 1180f) == 1 && TipPill.PointScale(664f, 1180f) == 1
                && TipPill.PointScale(393f, 852f) == 1,
                "402 " + TipPill.PointScale(402f, 874f) + " 820 " + TipPill.PointScale(820f, 1180f));
            Check("native-phones-are-3x",
                TipPill.PointScale(1206f, 2622f) == 3 && TipPill.PointScale(1179f, 2556f) == 3
                && TipPill.PointScale(1080f, 2400f) == 3,
                "1206 " + TipPill.PointScale(1206f, 2622f) + " 1080 " + TipPill.PointScale(1080f, 2400f));
            Check("native-ipad-pillar-is-2x", TipPill.PointScale(1328f, 2360f) == 2,
                "k " + TipPill.PointScale(1328f, 2360f));
            Check("native-phone-is-phone-class",
                TipPill.PhoneField(1206f, 2622f) && TipPill.PhoneField(1179f, 2556f) && TipPill.PhoneField(1080f, 2400f)
                && !TipPill.PhoneField(1328f, 2360f) && TipPill.PhoneField(402f, 874f) && !TipPill.PhoneField(664f, 1180f), "");
            Check("native-ipad-is-ipad-home-field",
                FlockFiveApp.IpadHomeField(1328f, 2360f) && !FlockFiveApp.IpadHomeField(1206f, 2622f)
                && FlockFiveApp.IpadHomeField(664f, 1180f), "");

            var keepFit = DeviceFit.TestWindow;
            var bad = new System.Text.StringBuilder();
            try
            {
                for (int d = 0; d < Natives.Length; d++)
                {
                    var f = Natives[d];
                    int k = f.K;
                    DeviceFit.TestWindow = f.W / (float)f.H;
                    var safe = new Rect(0f, f.Bot, f.W, f.H - f.Top - f.Bot);
                    var safePt = TipPill.ToPoints(safe, k);
                    float wPt = f.W / (float)k, hPt = f.H / (float)k;
                    var band = TipPill.PhoneBand(wPt, hPt, TipPill.SafeBottom(hPt, safePt));
                    for (int i = 0; i < Spots.Length; i++)
                    {
                        string spot = Spots[i];
                        var native = FlockFiveApp.TipFrame(f.W, f.H, safe, spot);
                        DeviceFit.TestWindow = wPt / hPt;
                        var pt = FlockFiveApp.TipFrame(wPt, hPt, safePt, spot);
                        DeviceFit.TestWindow = f.W / (float)f.H;
                        string tag = f.Tag + " " + spot;
                        if (Mathf.Abs(native.x - pt.x * k) > 0.5f || Mathf.Abs(native.y - pt.y * k) > 0.5f
                            || Mathf.Abs(native.width - pt.width * k) > 0.5f || Mathf.Abs(native.height - pt.height * k) > 0.5f)
                            bad.Append(tag).Append(" native ").Append(native).Append(" != 3x points ").Append(pt).Append("; ");
                        // Full-width phone band: x 14 pt, width W - 28 pt.
                        // Brandon 2026-12-05: home tips (except daily.claim) use the
                        // floor plate height, below the LEVEL words. Was: 3-row band
                        // (home.poker was already the 2-row class height).
                        bool homeFloor = FlockFiveApp.HomePageTip(spot) && spot != "daily.claim";
                        float wantH = homeFloor
                            ? FlockFiveApp.HomeFloorPlateHeight(wPt, hPt, safePt)
                            : band.height;
                        if (Mathf.Abs(native.x - band.x * k) > 0.5f || Mathf.Abs(native.width - band.width * k) > 0.5f
                            || Mathf.Abs(native.height - wantH * k) > 0.5f)
                            bad.Append(tag).Append(" not the phone band ").Append(native).Append(" band ").Append(band).Append(" x").Append(k).Append("; ");
                        if (native.xMin < -0.5f || native.xMax > f.W + 0.5f || native.yMin < -0.5f || native.yMax > f.H + 0.5f)
                            bad.Append(tag).Append(" off screen ").Append(native).Append("; ");
                        int cap = FlockFiveApp.TipCap(f.W, f.H, safe, spot);
                        DeviceFit.TestWindow = wPt / hPt;
                        int wantCap = homeFloor
                            ? FlockFiveApp.TipCap(wPt, hPt, safePt, spot) * k
                            : TipPill.Cap(hPt) * k;
                        DeviceFit.TestWindow = f.W / (float)f.H;
                        if (cap != wantCap)
                            bad.Append(tag).Append(" cap ").Append(cap).Append(" want ").Append(wantCap).Append("; ");
                        var grown = FlockFiveApp.GrowTipPlate(native, f.W, f.H, safe, spot, "Tap your bird for a closer look.");
                        if (Mathf.Abs(grown.width - native.width) > 0.5f || Mathf.Abs(grown.height - native.height) > 0.5f)
                            bad.Append(tag).Append(" phone band grew ").Append(grown).Append("; ");
                        float pad = FlockFiveApp.TipTextPad(f.W, f.H, safe, spot);
                        float inner = TipPill.InnerWidth(native, pad);
                        for (int t = 0; t < HomeLines.Length; t++)
                            if (!TipPill.WordsFit(HomeLines[t].Replace('\n', ' '), inner, cap))
                                bad.Append(tag).Append(" a word does not fit '").Append(HomeLines[t].Replace('\n', ' ')).Append("' inner ").Append(inner.ToString("0")).Append(" cap ").Append(cap).Append("; ");
                    }
                    // Hold banner: off the five cards.
                    var hold = FlockFiveApp.TipFrame(f.W, f.H, safe, "poker.table");
                    var cards = FlockFiveApp.PokerHandRow(f.W, f.H, safe);
                    if (cards.width > 2f && hold.Overlaps(cards))
                        bad.Append(f.Tag).Append(" hold banner covers the cards ").Append(hold).Append(" cards ").Append(cards).Append("; ");
                }
            }
            finally
            {
                DeviceFit.TestWindow = keepFit;
            }
            Check("native-iphone-tips-are-the-scaled-phone-band", bad.Length == 0, bad.ToString());

            // Same checks at the point phones, so a native fix cannot hide a point regression.
            var badPt = new System.Text.StringBuilder();
            var points = new[] { new Vector2Int(402, 874), new Vector2Int(360, 780), new Vector2Int(412, 915) };
            try
            {
                foreach (var p in points)
                {
                    DeviceFit.TestWindow = p.x / (float)p.y;
                    var safe = new Rect(0f, 34f, p.x, p.y - 59f - 34f);
                    var hold = FlockFiveApp.TipFrame(p.x, p.y, safe, "poker.table");
                    var cards = FlockFiveApp.PokerHandRow(p.x, p.y, safe);
                    if (cards.width > 2f && hold.Overlaps(cards))
                        badPt.Append(p.x).Append(" hold banner covers the cards ").Append(hold).Append(" cards ").Append(cards).Append("; ");
                }
            }
            finally
            {
                DeviceFit.TestWindow = keepFit;
            }
            Check("point-phone-hold-banner-off-the-cards", badPt.Length == 0, badPt.ToString());

            // Garden glove: "the glove pointer doesn't quite reach the bird". The chest tuck, the
            // drop under the beak, and the poke were point constants used as native pixels.
            var keepFit2 = DeviceFit.TestWindow;
            try
            {
                DeviceFit.TestWindow = 402f / 874f;
                float drop402 = FlockFiveApp.GardenGloveDrop(402f, 874f);
                float poke402 = FlockFiveApp.CoachTapPress(402f, 874f);
                DeviceFit.TestWindow = 1206f / 2622f;
                float drop1206 = FlockFiveApp.GardenGloveDrop(1206f, 2622f);
                float poke1206 = FlockFiveApp.CoachTapPress(1206f, 2622f);
                Check("glove-constants-scale-with-the-glass",
                    Mathf.Abs(drop402 - FlockFiveApp.PhoneGloveDropPx) < 0.01f && Mathf.Abs(drop1206 - drop402 * 3f) < 0.01f
                    && Mathf.Abs(poke402 - FlockFiveApp.CoachTapPressPx) < 0.01f && Mathf.Abs(poke1206 - poke402 * 3f) < 0.01f,
                    "drop " + drop402 + "/" + drop1206 + " poke " + poke402 + "/" + poke1206);
            }
            finally { DeviceFit.TestWindow = keepFit2; }

            // Crowns tip read as dark type on a faint plate mid-fade. The rim stamps now build
            // back to the plate's alpha, and a settled tip (alpha 1) is unchanged.
            int rimN = LabelRim.Count(LabelRim.Radius(12f));
            float stamp = FlockFiveApp.RimStampAlpha(0.2f, 12f);
            float built = 1f - Mathf.Pow(1f - stamp, rimN);
            Check("tip-rim-fades-with-the-plate",
                Mathf.Abs(FlockFiveApp.RimStampAlpha(1f, 12f) - 1f) < 0.0001f && Mathf.Abs(built - 0.2f) < 0.01f && stamp < 0.2f,
                "n " + rimN + " stamp " + stamp.ToString("0.0000") + " built " + built.ToString("0.000"));

            Debug.Log("[native-tips] " + (fail == 0 ? "ALL OK" : "done, " + fail + " failed above"));
        }
    }
}
#endif
