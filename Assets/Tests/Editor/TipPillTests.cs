#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FlockFive.Editor
{
    // Every coach tip, on the four portrait classes, is one rounded pill:
    // class height, radius, bottom band, and the class text size. A line that
    // does not fit wraps onto more rows and the plate grows in its clear band.
    public static class TipPillTests
    {
        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[tip-pill] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[tip-pill] FAIL " + name + " " + detail);
                }
            }

            Check("height-360", TipPill.Height(780f) == 104, TipPill.Height(780f).ToString());
            Check("height-402", TipPill.Height(874f) == 114, TipPill.Height(874f).ToString());
            Check("height-412", TipPill.Height(915f) == 120, TipPill.Height(915f).ToString());
            Check("height-820", TipPill.Height(1180f) == 160, TipPill.Height(1180f).ToString());
            Check("cap-360", TipPill.Cap(780f) == 22, TipPill.Cap(780f).ToString());
            Check("cap-402", TipPill.Cap(874f) == 24, TipPill.Cap(874f).ToString());
            Check("cap-412", TipPill.Cap(915f) == 26, TipPill.Cap(915f).ToString());
            Check("cap-820", TipPill.Cap(1180f) == 34, TipPill.Cap(1180f).ToString());
            Check("radius-402", Mathf.Abs(TipPill.Radius(874f) - 18f) < 0.05f, TipPill.Radius(874f).ToString("0.00"));
            Check("gift-uses-floor-band", TipPill.BandFor("ad.hand") == TipPill.Band.Floor
                && TipPill.BandFor("coach.line") == TipPill.Band.Floor, "");
            Check("plate-alpha", Mathf.Abs(TipPill.PlateAlpha - CaptionStyles.BannerAlpha) < 0.001f
                && TipPill.PlateAlpha < 1f, TipPill.PlateAlpha.ToString("0.00"));
            Check("inset-phone", TipPill.Inset(360f, 780f) >= 20f - 0.01f
                && TipPill.Inset(402f, 874f) >= 20f - 0.01f
                && TipPill.Inset(412f, 915f) >= 20f - 0.01f, TipPill.Inset(360f, 780f).ToString("0.0"));
            Check("inset-820", TipPill.Inset(664f, 1180f) >= 30f - 0.01f, TipPill.Inset(664f, 1180f).ToString("0.0"));
            Check("wrap-keeps-words",
                TipPill.WholeWords("Look, a bird followed you home!", "Look, a bird\nfollowed you home!")
                && !TipPill.WholeWords("Look, a bird followed you home!", "Look, a bird follow\ned you home!"), "");
            Check("followed-needs-room",
                !TipPill.WordsFit("Look, a bird followed you home!", 80f, 34)
                && TipPill.WordsFit("Look, a bird followed you home!", 400f, 34), "");

            var tips = new List<string>();
            var seen = new HashSet<string>();
            var steps = CoachTap.All;
            for (int i = 0; i < steps.Length; i++)
            {
                string line = CoachTap.Caption(steps[i]);
                if (string.IsNullOrEmpty(line) || !seen.Add(line)) continue;
                tips.Add(line);
            }
            if (seen.Add(CaptionLayout.YoursLine)) tips.Add(CaptionLayout.YoursLine);
            // The streak question is dialog copy inside Yes please / Not now, not a pill.
            Check("daily-ask-is-dialog", FlockFiveApp.DailyAskCopy.IndexOf("streak") >= 0, FlockFiveApp.DailyAskCopy);
            Check("tip-count", tips.Count >= 30, tips.Count.ToString());

            var style = FlockFiveApp.CoachCaptionStyle();
            var windows = new[]
            {
                new Vector2Int(360, 780),
                new Vector2Int(402, 874),
                new Vector2Int(412, 915),
                new Vector2Int(820, 1180),
            };
            var bad = new StringBuilder();
            float? keepFit = DeviceFit.TestWindow;
            for (int d = 0; d < windows.Length; d++)
            {
                int winW = windows[d].x;
                int winH = windows[d].y;
                PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                DeviceFit.TestWindow = fieldW / (float)fieldH;
                int classH = TipPill.Height(fieldH);
                int classCap = TipPill.Cap(fieldH);
                float rad = TipPill.Radius(fieldH);
                float gap = TipPill.Gap(fieldH);
                // 820 is also checked with the 59/34 safe insets. Phones use a flush safe rect.
                int safes = winW == 820 ? 2 : 1;
                for (int s = 0; s < safes; s++)
                {
                    float safeBot = s == 0 ? 0f : 34f;
                    float safeTop = s == 0 ? 0f : 59f;
                    var safe = new Rect(0f, safeBot, fieldW, Mathf.Max(2f, fieldH - safeBot - safeTop));
                    var floor = TipPill.Place(fieldW, fieldH, safeBot, TipPill.Band.Floor);
                    var raised = TipPill.Place(fieldW, fieldH, safeBot, TipPill.Band.Raised);
                    bool raisedOk = Mathf.Abs((floor.yMax - raised.yMax) - classH) < 1.5f;
                    if (!raisedOk)
                        bad.Append(winW).Append(s == 0 ? " floor" : " safe").Append(" raised; ");
                    var art = new Rect[CornerAnchor.GardenArtMax];
                    int artN = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art);
                    if (winW == 820)
                    {
                        var garden = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "coach.line");
                        var diag = new StringBuilder();
                        diag.Append("[tip-pill] DIAG ").Append(s == 0 ? "820" : "820+safe");
                        diag.Append(" garden ").Append(garden.ToString());
                        for (int a = 10; a <= 21 && a < artN; a++)
                            diag.Append(" a").Append(a).Append(art[a].ToString());
                        Debug.Log(diag.ToString());
                    }
                    string[] seats = { "coach.line", "coach.rule", "ad.hand", "gift.yours" };
                    for (int seat = 0; seat < seats.Length; seat++)
                    {
                        var framed = FlockFiveApp.TipFrame(fieldW, fieldH, safe, seats[seat]);
                        bool onPhone = TipPill.PhoneField(fieldW);
                        int plateCap = onPhone
                            ? TipPill.Cap(fieldH)
                            : TipPill.CapForPlate(fieldH, framed.height);
                        bool lower = onPhone || seats[seat] == "ad.hand" || framed.yMin > fieldH * 0.45f;
                        float wantH = onPhone ? TipPill.PhoneBandHeight(fieldH) : classH;
                        bool sizeOk = onPhone
                            ? Mathf.Abs(framed.height - wantH) < 0.6f
                                && Mathf.Abs(framed.width - (fieldW - TipPill.PhoneSideInset * 2f)) < 1.5f
                                && framed.x >= TipPill.PhoneSideInset - 0.6f
                            : framed.height <= classH + 0.5f && framed.height >= 8f && lower;
                        bool capOk = plateCap >= TipPill.CapFloor(fieldH)
                            && plateCap <= classCap;
                        bool aboveSafe = framed.yMax <= fieldH - safeBot - 3f;
                        // ad.hand sits inside the gift card. Play-row limbs behind that
                        // card are not hits. The feeder is the last rect: on 820+safe
                        // its lower edge crosses the plate, and that crossing is
                        // skipped only when it lies inside the card. Gift limbs,
                        // signs, hive, Home, Restart, and any art met outside the
                        // card still fail.
                        Rect giftHost = default;
                        bool inGiftCard = false;
                        if (seats[seat] == "ad.hand")
                        {
                            FlockFiveApp.GiftOfferBoxes(fieldW, fieldH, safe, out giftHost, out _, out _);
                            inGiftCard = framed.xMin >= giftHost.xMin - 0.6f && framed.xMax <= giftHost.xMax + 0.6f
                                && framed.yMin >= giftHost.yMin - 0.6f && framed.yMax <= giftHost.yMax + 0.6f;
                        }
                        bool hit = false;
                        var hitList = new StringBuilder();
                        int rowSlots = WorldBuilder.Rows * 2;
                        for (int a = 0; a < artN; a++)
                        {
                            if (art[a].width <= 2f || !framed.Overlaps(art[a])) continue;
                            // Brandon 2026-11-29: the phone garden band covers the hive
                            // (art 18). Birds and branches still fail.
                            // Phones cover the hive on purpose. iPad garden stays centered
                            // in the first garden, where that corner button is not drawn.
                            if (a == 18 && (onPhone || seats[seat] == "coach.line"
                                || seats[seat] == "coach.rule" || seats[seat] == "gift.yours")) continue;
                            // The phone band is full width and sits above the bottom
                            // row, so it may cross the rows above that one.
                            if (onPhone && a < rowSlots)
                            {
                                float rowBottom = 0f;
                                for (int r = 0; r < rowSlots && r < artN; r++)
                                    if (art[r].width > 2f && art[r].yMax > rowBottom) rowBottom = art[r].yMax;
                                if (art[a].yMax < rowBottom - 0.6f) continue;
                            }
                            // Play rows behind the card. The feeder is the last rect.
                            // On 820+safe its lower edge crosses the plate, and that
                            // crossing sits inside the opaque card, so it is skipped
                            // only then. A feeder the plate meets outside the card still fails.
                            if (inGiftCard && a < rowSlots) continue;
                            if (inGiftCard && a == artN - 1)
                            {
                                float ix0 = Mathf.Max(framed.xMin, art[a].xMin);
                                float iy0 = Mathf.Max(framed.yMin, art[a].yMin);
                                float ix1 = Mathf.Min(framed.xMax, art[a].xMax);
                                float iy1 = Mathf.Min(framed.yMax, art[a].yMax);
                                bool underCard = ix0 >= giftHost.xMin - 0.6f && iy0 >= giftHost.yMin - 0.6f
                                    && ix1 <= giftHost.xMax + 0.6f && iy1 <= giftHost.yMax + 0.6f;
                                if (underCard) continue;
                            }
                            hit = true;
                            hitList.Append(" a=").Append(a).Append(" ").Append(art[a].ToString());
                        }
                        if (sizeOk && capOk && aboveSafe && !hit && artN > 12) continue;
                        bad.Append(winW).Append(s == 0 ? "" : "+safe").Append(" ").Append(seats[seat])
                            .Append(" y=").Append(framed.y.ToString("0"))
                            .Append("-").Append(framed.yMax.ToString("0"))
                            .Append(hit ? " overlaps" + hitList + " plate " + framed : "")
                            .Append(aboveSafe ? "" : " low")
                            .Append(capOk ? "" : " cap")
                            .Append(" art=").Append(artN).Append("; ");
                    }
                    for (int t = 0; t < tips.Count; t++)
                    {
                        string text = tips[t];
                        bool onPhone = TipPill.PhoneField(fieldW);
                        var pill = onPhone
                            ? FlockFiveApp.TipFrame(fieldW, fieldH, safe, "coach.line")
                            : TipPill.Place(fieldW, fieldH, safeBot, TipPill.BandFor("coach.line"));
                        float inner = TipPill.InnerWidth(pill, classCap, fieldW);
                        string shown = TipPill.Shown(style, text, inner, classCap);
                        int lines = TipPill.CountLines(shown);
                        bool height = onPhone
                            ? Mathf.Abs(pill.height - TipPill.PhoneBandHeight(fieldH)) < 0.6f
                            : Mathf.Abs(pill.height - classH) < 0.5f;
                        bool round = rad > 0.5f;
                        float minSide = onPhone ? TipPill.PhoneSideInset : TipPill.MinInset(fieldW);
                        bool inset = pill.xMin >= minSide - 0.6f && pill.xMax <= fieldW - minSide + 0.6f;
                        float wantBottom = fieldH - safeBot - gap;
                        bool band = onPhone || Mathf.Abs(pill.yMax - wantBottom) < 1.5f;
                        bool cap = classCap == TipPill.Cap(fieldH);
                        int lineMax = onPhone ? 3 : TipPill.LineCap;
                        bool two = lines >= 1 && lines <= lineMax;
                        bool fits = CaptionLayout.ShownFits(style, shown, inner, classCap);
                        if (height && round && inset && band && cap && two && fits) continue;
                        bad.Append(winW).Append(s == 0 ? "" : "+safe").Append(" [")
                            .Append(text.Replace("\n", " / ")).Append("] h=").Append(pill.height.ToString("0"))
                            .Append(" r=").Append(rad.ToString("0.0"))
                            .Append(" yMax=").Append(pill.yMax.ToString("0"))
                            .Append("/").Append(wantBottom.ToString("0"))
                            .Append(" cap=").Append(classCap)
                            .Append(" lines=").Append(lines)
                            .Append(fits ? "" : " overflow")
                            .Append("; ");
                    }
                }
            }
            DeviceFit.TestWindow = keepFit;
            Check("every-tip", bad.Length == 0, bad.ToString());
            var phoneBand = new StringBuilder();
            for (int d = 0; d < windows.Length; d++)
            {
                int winW = windows[d].x;
                int winH = windows[d].y;
                if (winW == 820) continue;
                PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                DeviceFit.TestWindow = fieldW / (float)fieldH;
                var safe = new Rect(0f, 0f, fieldW, fieldH);
                var art = new Rect[CornerAnchor.GardenArtMax];
                int artN = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art, true);
                var levelWords = FlockFiveApp.LevelWordRect(fieldW, fieldH, safe);
                var cards = FlockFiveApp.PokerHandRow(fieldW, fieldH, safe);
                var deal = FlockFiveApp.PokerDealRect(fieldW, fieldH, safe);
                var vip = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 1);
                var noAds = FlockFiveApp.SplashNoAdsRibbon(vip);
                CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hiveArt);
                string[] spots = { "coach.line", "coach.rule", "gift.yours", "home.intro", "home.daily", "home.poker", "home.anchored", "adopt.greet", "poker.table", "album.coach" };
                for (int p = 0; p < spots.Length; p++)
                {
                    var bandR = FlockFiveApp.TipFrame(fieldW, fieldH, safe, spots[p]);
                    void Hit(string what, Rect r)
                    {
                        if (r.width > 2f && bandR.Overlaps(r))
                            phoneBand.Append(winW).Append(" ").Append(spots[p]).Append(" ").Append(what).Append("; ");
                    }
                    for (int rail = 0; rail < 3; rail++)
                    {
                        Hit("railL" + rail, FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, rail));
                        Hit("railR" + rail, FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, rail));
                    }
                    Hit("noads", noAds);
                    // Brandon 2026-12-05: home tips must miss the LEVEL words and
                    // difficulty labels. poker.table and album may still cover them
                    // (2026-11-29 exception, those are not home-screen tips).
                    bool levelOk = spots[p] == "poker.table" || spots[p] == "album.coach";
                    if (!levelOk)
                        Hit("level", levelWords);
                    // DEAL and the cards belong to the poker page, not the home
                    // screen, so home.poker (a floor-seated home tip) is not
                    // checked against them.
                    if (spots[p] == "poker.table" || spots[p] == "poker.back")
                    {
                        Hit("cards", cards);
                        Hit("deal", deal);
                    }
                    if (spots[p] == "coach.line" || spots[p] == "coach.rule" || spots[p] == "gift.yours")
                    {
                        for (int a = 0; a < artN; a++)
                        {
                            if (a == 18) continue;
                            Hit("art" + a, art[a]);
                        }
                    }
                    if (spots[p] == "home.intro" || spots[p] == "home.daily" || spots[p] == "home.poker"
                        || spots[p] == "home.anchored" || spots[p] == "adopt.greet")
                    {
                        // Floor-seated home tips may cover the hive / hibiscus
                        // at the bottom, the same way the lower cake rim may
                        // show through. Goldie, coins, rails, and the LEVEL
                        // words stay clear.
                        Hit("goldie", FlockFiveApp.HomeGoldieRect(fieldW, fieldH, safe));
                        Hit("coins", FlockFiveApp.HomeCoinRowRect(fieldW, fieldH, safe));
                    }
                    if (spots[p] == "home.poker")
                        Hit("poker", FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 2));
                    if (spots[p] == "home.daily")
                        Hit("daily", FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 0));
                }
            }
            DeviceFit.TestWindow = keepFit;
            Check("phone-band-clears", phoneBand.Length == 0, phoneBand.ToString());
            // Brandon 2026-12-05: every home tip sits in the bottom band, below
            // the LEVEL words and the difficulty labels, and misses Goldie, Daily,
            // and VIP. The lower rim of the cake may pass behind the plate.
            var homeFloorBad = new StringBuilder();
            string[] homeSpots = { "adopt.greet", "home.intro", "home.daily", "home.poker", "home.anchored" };
            var homeWins = new[]
            {
                new Vector2Int(360, 780), new Vector2Int(402, 874), new Vector2Int(412, 915),
                new Vector2Int(1206, 2622), new Vector2Int(820, 1180),
            };
            try
            {
                for (int d = 0; d < homeWins.Length; d++)
                {
                    int winW = homeWins[d].x, winH = homeWins[d].y;
                    PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                    DeviceFit.TestWindow = fieldW / (float)fieldH;
                    int safes = winW == 820 ? 2 : 1;
                    for (int si = 0; si < safes; si++)
                    {
                        float safeBot = si == 0 ? 0f : 34f;
                        float safeTop = si == 0 ? 0f : 59f;
                        if (winW == 1206) { safeBot = 102f; safeTop = 186f; safes = 1; }
                        var safe = new Rect(0f, safeBot, fieldW, Mathf.Max(2f, fieldH - safeBot - safeTop));
                        int floorScale = TipPill.PointScale(fieldW, fieldH);
                        if (floorScale < 1) floorScale = 1;
                        // 4 points above the safe inset (12 px on a 3x phone).
                        float floorY = fieldH - TipPill.SafeBottom(fieldH, safe) - 4f * floorScale;
                        var homeWords = FlockFiveApp.LevelWordRect(fieldW, fieldH, safe);
                        var goldie = FlockFiveApp.HomeGoldieRect(fieldW, fieldH, safe);
                        var daily = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 0);
                        var vip = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 1);
                        var ribbon = FlockFiveApp.SplashNoAdsRibbon(vip);
                        for (int p = 0; p < homeSpots.Length; p++)
                        {
                            var homePlate = FlockFiveApp.TipPlate(fieldW, fieldH, safe, homeSpots[p],
                                homeSpots[p] == "home.daily" ? "Tap Daily for a bonus!"
                                : homeSpots[p] == "home.poker" ? "You earned coins! Tap poker to bet them."
                                : "Look, a bird followed you home!");
                            string tag = winW + (si == 0 ? " " : "+safe ") + homeSpots[p] + " " + homePlate;
                            if (Mathf.Abs(homePlate.yMax - floorY) > 2.5f)
                                homeFloorBad.Append(tag).Append(" not on the floor ").Append(floorY.ToString("0")).Append("; ");
                            if (homeWords.width > 2f && homePlate.Overlaps(homeWords))
                                homeFloorBad.Append(tag).Append(" covers level words ").Append(homeWords).Append("; ");
                            if (goldie.width > 2f && homePlate.Overlaps(goldie))
                                homeFloorBad.Append(tag).Append(" covers goldie ").Append(goldie).Append("; ");
                            if (daily.width > 2f && homePlate.Overlaps(daily))
                                homeFloorBad.Append(tag).Append(" covers daily; ");
                            if (vip.width > 2f && homePlate.Overlaps(vip))
                                homeFloorBad.Append(tag).Append(" covers vip; ");
                            if (ribbon.width > 2f && homePlate.Overlaps(ribbon))
                                homeFloorBad.Append(tag).Append(" covers noads; ");
                            if (homePlate.yMax > fieldH - safeBot + 0.5f)
                                homeFloorBad.Append(tag).Append(" past the safe floor; ");
                            if (homePlate.height < 47f)
                                homeFloorBad.Append(tag).Append(" too short; ");
                        }
                    }
                }
            }
            finally { DeviceFit.TestWindow = keepFit; }
            Check("home-tips-sit-in-the-bottom-band", homeFloorBad.Length == 0, homeFloorBad.ToString());
            var lineBad = new StringBuilder();
            var styleFit = FlockFiveApp.CoachCaptionStyle();
            for (int d = 0; d < windows.Length; d++)
            {
                int winW = windows[d].x;
                int winH = windows[d].y;
                PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                DeviceFit.TestWindow = fieldW / (float)fieldH;
                int safes = winW == 820 ? 2 : 1;
                for (int s = 0; s < safes; s++)
                {
                    float safeBot = s == 0 ? 0f : 34f;
                    float safeTop = s == 0 ? 0f : 59f;
                    var safe = new Rect(0f, safeBot, fieldW, Mathf.Max(2f, fieldH - safeBot - safeTop));
                    for (int t = 0; t < tips.Count; t++)
                    {
                        string text = tips[t];
                        string spot = TipTextSpot(text);
                        int cap = FlockFiveApp.TipCap(fieldW, fieldH, safe, spot);
                        var klass = FlockFiveApp.TipFrame(fieldW, fieldH, safe, spot);
                        var pill = FlockFiveApp.TipPlate(fieldW, fieldH, safe, spot, text);
                        bool phone = TipPill.PhoneField(fieldW);
                        float content = TipPill.InnerWidth(pill, FlockFiveApp.TipTextPad(fieldW, fieldH, safe, spot));
                        int drawPx = TipPill.PaintSize(styleFit, text, content, cap, out string shown);
                        float wide = TipPill.WidestLine(styleFit, shown, drawPx);
                        bool wholeWords = TipPill.WholeWords(text, shown);
                        int rows = TipPill.CountLines(shown);
                        int rowCap = phone ? 3 : 2;
                        float need = TipPill.LinesHeight(cap, rows, klass.height);
                        bool wideOk = wide <= content + 0.5f;
                        bool sized = drawPx == cap;
                        // Phones: at most three rows in the fixed band. iPad: at most two in the pill.
                        // Brandon 2026-12-05: phone home tips (including home.poker and adopt.greet)
                        // sit in the bottom band at HomeFloorPlateHeight, so their lines must fit
                        // that height (two rows, or a shrink to clear the LEVEL words).
                        bool homeFloor = phone && FlockFiveApp.HomePageTip(spot) && spot != "daily.claim";
                        if (homeFloor) rowCap = 2;
                        float wantHome = homeFloor ? FlockFiveApp.HomeFloorPlateHeight(fieldW, fieldH, safe) : 0f;
                        bool tall = phone
                            ? rows >= 1 && rows <= rowCap
                                && Mathf.Abs(pill.height - (homeFloor ? wantHome : TipPill.PhoneBandHeight(fieldH))) < 0.6f
                            : rows >= 1 && rows <= rowCap && pill.height + 0.5f >= (rows <= 2 ? klass.height : need);
                        bool orphan = TipPill.OrphanLine(shown);
                        if (wideOk && wholeWords && sized && tall && !orphan) continue;
                        lineBad.Append(winW).Append(s == 0 ? " " : "+safe ");
                        if (!wideOk) lineBad.Append("wide ");
                        if (!wholeWords) lineBad.Append("words ");
                        if (!sized) lineBad.Append("size ");
                        if (!tall) lineBad.Append("tall ");
                        if (orphan) lineBad.Append("orphan ");
                        lineBad.Append("wrap ").Append(TipPill.LastWrapWidth.ToString("0"))
                            .Append(" content ").Append(content.ToString("0"))
                            .Append(" wide ").Append(wide.ToString("0"))
                            .Append(" px ").Append(drawPx).Append("/").Append(cap)
                            .Append(" need ").Append(need.ToString("0"))
                            .Append(" avail ").Append(pill.height.ToString("0"))
                            .Append(" fitW ").Append(content.ToString("0.0"));
                        int rowAt = 0;
                        while (rowAt <= shown.Length)
                        {
                            int rowEnd = shown.IndexOf('\n', rowAt);
                            if (rowEnd < 0) rowEnd = shown.Length;
                            if (rowEnd > rowAt)
                            {
                                string row = shown.Substring(rowAt, rowEnd - rowAt);
                                float rowW = CaptionLayout.LineWidth(styleFit, row, drawPx);
                                lineBad.Append(" [").Append(row).Append(" ").Append(rowW.ToString("0.0")).Append("]");
                            }
                            if (rowEnd >= shown.Length) break;
                            rowAt = rowEnd + 1;
                        }
                        lineBad.Append("; ");
                    }
                }
            }
            DeviceFit.TestWindow = keepFit;
            Check("line-fits-content", lineBad.Length == 0, lineBad.ToString());
            var giftBad = new StringBuilder();
            var same = new StringBuilder();
            string coachSrc = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            string appSrc = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            bool oneSeat = coachSrc.Contains("var pill = PaintTipRect(fieldW, fieldH, safe, spot);")
                && coachSrc.Contains("var pill = TipPill.Snap(TipFrame(fieldW, fieldH, safe, spot));")
                && !coachSrc.Contains("TipFrame(fieldW, fieldH, safe, spot,")
                && !appSrc.Contains("GiftCoachGap(");
            Check("tip-frame-is-the-only-seat", oneSeat, oneSeat ? "" : "caller still passes a seat");
            for (int d = 0; d < windows.Length; d++)
            {
                int winW = windows[d].x;
                int winH = windows[d].y;
                PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                DeviceFit.TestWindow = fieldW / (float)fieldH;
                int safes = winW == 820 ? 2 : 1;
                for (int s = 0; s < safes; s++)
                {
                    float safeBot = s == 0 ? 0f : 34f;
                    float safeTop = s == 0 ? 0f : 59f;
                    var safe = new Rect(0f, safeBot, fieldW, Mathf.Max(2f, fieldH - safeBot - safeTop));
                    FlockFiveApp.GiftOfferBoxes(fieldW, fieldH, safe, out var card, out var watch, out var closeX);
                    CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out var restart, out _);
                    var home = CornerAnchor.TopBarHome(restart, fieldW, safe, fieldH);
                    var coach = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "ad.hand");
                    const float cardMargin = 12f;
                    bool insideCard = coach.xMin >= card.xMin + cardMargin - 0.6f
                        && coach.xMax <= card.xMax - cardMargin + 0.6f
                        && coach.yMin >= card.yMin - 0.6f
                        && coach.yMax <= card.yMax + 0.6f;
                    bool aboveDisc = coach.yMax <= watch.yMin - 8f && !coach.Overlaps(watch);
                    bool clearX = closeX.width < 2f || !coach.Overlaps(closeX);
                    bool fullClass = TipPill.PhoneField(fieldW)
                        ? Mathf.Abs(coach.height - TipPill.PhoneBandHeight(fieldH)) < 0.6f
                            && Mathf.Abs(coach.width - (fieldW - TipPill.PhoneSideInset * 2f)) < 1.5f
                        : Mathf.Abs(coach.height - TipPill.Height(fieldH)) < 0.6f;
                    bool clear = TipPill.PhoneField(fieldW)
                        ? fullClass && clearX
                            && (restart.width < 2f || !coach.Overlaps(restart))
                            && (home.width < 2f || !coach.Overlaps(home))
                            && coach.yMax <= fieldH - safeBot - 3f
                        : insideCard && aboveDisc && clearX && fullClass
                        && (restart.width < 2f || !coach.Overlaps(restart))
                        && (home.width < 2f || !coach.Overlaps(home))
                        && coach.yMax <= fieldH - safeBot - 3f;
                    if (winW == 820 && safeTop > 0f)
                        Check("ad-hand-inside-card-820-safe", insideCard && aboveDisc && fullClass && clearX,
                            "plate " + coach + " card " + card + " disc " + watch + " x " + closeX);
                    if (!clear)
                        giftBad.Append(winW).Append(s == 0 ? "" : "+safe")
                            .Append(" y=").Append(coach.y.ToString("0"))
                            .Append("-").Append(coach.yMax.ToString("0")).Append("; ");
                    var logo = FlockFiveApp.HomeLogoRect(fieldW, fieldH, safe);
                    var coins = FlockFiveApp.HomeCoinRowRect(fieldW, fieldH, safe);
                    var perch = FlockFiveApp.HomePerchRect(fieldW, fieldH, safe);
                    var leftRail = FlockFiveApp.HomeRailColumn(fieldW, fieldH, safe, false);
                    var rightRail = FlockFiveApp.HomeRailColumn(fieldW, fieldH, safe, true);
                    var cake = SplashPress.LevelRect(fieldW, fieldH, safe);
                    Rect[] forbid = { logo, coins, perch, leftRail, rightRail, cake };
                    for (int p = 0; p < FlockFiveApp.TipSpots.Length; p++)
                    {
                        string id = FlockFiveApp.TipSpots[p];
                        var painted = FlockFiveApp.PaintTipRect(fieldW, fieldH, safe, id);
                        var frame = TipPill.Snap(FlockFiveApp.TipFrame(fieldW, fieldH, safe, id));
                        bool match = painted == frame
                            && FlockFiveApp.TipPainted == painted
                            && FlockFiveApp.TipPaintedSpot == id;
                        if (!match)
                            same.Append(winW).Append(" ").Append(id).Append("; ");
                        if (!FlockFiveApp.HomePageTip(id)) continue;
                        // The phone band is full width, so it crosses the side rails.
                        // It still has to miss the logo and the coin row.
                        if (TipPill.PhoneField(fieldW))
                        {
                            if (logo.width > 2f && painted.Overlaps(logo))
                                same.Append(winW).Append(" ").Append(id).Append(" hits logo; ");
                            if (coins.width > 2f && painted.Overlaps(coins))
                                same.Append(winW).Append(" ").Append(id).Append(" hits coins; ");
                            continue;
                        }
                        // Flush 820. The nameplate's hover union is the keep-out.
                        // The coarse perch box fills the air between that tag and the cake.
                        bool flushHome = winW == 820 && s == 0;
                        if (flushHome)
                        {
                            var name = FlockFiveApp.HomeGoldieAnimatedUnion(fieldW, fieldH, safe);
                            if (name.width > 2f && painted.Overlaps(name))
                                same.Append(winW).Append(" ").Append(id).Append(" hits goldie-name; ");
                        }
                        var wordsPad = FlockFiveApp.LevelWordRect(fieldW, fieldH, safe);
                        if (wordsPad.width > 2f && painted.Overlaps(wordsPad))
                            same.Append(winW).Append(s == 0 ? " " : "+safe ").Append(id)
                                .Append(" hits level-words; ");
                        for (int k = 0; k < forbid.Length; k++)
                        {
                            if (flushHome && k == 2) continue;
                            // k 5 is the Level cake. The lower rim may pass behind a
                            // floor-seated home plate; the words are checked above.
                            if (k == 5) continue;
                            if (forbid[k].width > 2f && painted.Overlaps(forbid[k]))
                                same.Append(winW).Append(s == 0 ? " " : "+safe ").Append(id)
                                    .Append(" hits ").Append(k).Append("; ");
                        }
                    }
                    float inset = Mathf.Max(34f, safe.yMin);
                    float ui = DeviceFit.Ui(fieldW, fieldH);
                    float btnH = Mathf.Max(84f, 92f * Mathf.Min(ui, 1.35f));
                    var upgrade = new Rect((fieldW - fieldW * 0.46f) * 0.5f, fieldH - safe.yMin - 36f * ui - btnH, fieldW * 0.46f, btnH);
                    var album = FlockFiveApp.SeatedInspectCard(fieldW, fieldH, inset, ui);
                    var albumPill = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "album.coach");
                    bool albumGap = TipPill.PhoneField(fieldW)
                        ? !albumPill.Overlaps(upgrade)
                        : !albumPill.Overlaps(album)
                        && (albumPill.yMin >= album.yMax + 8f || albumPill.yMax <= album.yMin - 8f);
                    if (!albumGap)
                        same.Append(winW).Append(" album-gap ").Append(albumPill.yMin.ToString("0"))
                            .Append("/").Append(album.yMax.ToString("0")).Append("; ");
                    for (int p = 0; p < FlockFiveApp.TipSpots.Length; p++)
                    {
                        string id = FlockFiveApp.TipSpots[p];
                        bool ipadHome = winW == 820 && FlockFiveApp.IpadHomeTip(id);
                        float need = TipPill.PhoneField(fieldW)
                            ? (FlockFiveApp.HomePageTip(id) && id != "daily.claim"
                                ? FlockFiveApp.HomeFloorPlateHeight(fieldW, fieldH, safe)
                                : TipPill.PhoneBandHeight(fieldH))
                            : FlockFiveApp.GardenTip(id)
                                ? TipPill.MinBandHeight(fieldH)
                                : ipadHome
                                    ? FlockFiveApp.HomeTipHeight(fieldW, fieldH, safe)
                                    : TipPill.Height(fieldH);
                        var tall = FlockFiveApp.PaintTipRect(fieldW, fieldH, safe, id);
                        // b125 (changed): the hold plate is full width under PAY TABLE (it may overlap
                        // the trophy; Brandon 2026-12-03) and shorter than the band when the 3-row
                        // band does not fit between PAY TABLE and the cards. poker-hold-tip owns
                        // its size there (readable cap, the line fits the plate).
                        if (id == "poker.hold" && !FlockFiveApp.PokerHoldBandFits(fieldW, fieldH, safe, need)) continue;
                        if (tall.height + 0.5f >= need) continue;
                        same.Append(winW).Append(s == 0 ? " " : "+safe ").Append(id)
                            .Append(" short ").Append(tall.height.ToString("0"))
                            .Append("/").Append(need.ToString("0")).Append("; ");
                    }
                    var dailyBtn = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 0);
                    var pokerBtn = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 2);
                    var adoptBtn = new Rect(perch.x, perch.y, Mathf.Max(48f, perch.width * 0.35f), Mathf.Max(48f, perch.height * 0.45f));
                    FlockFiveApp.GiftOfferBoxes(fieldW, fieldH, safe, out _, out var watchRect, out _);
                    CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hive);
                    Rect[] targets = { upgrade, dailyBtn, pokerBtn, adoptBtn, watchRect, hive };
                    string[] who = { "upgrade", "daily", "poker", "adopt", "gift", "garden" };
                    string[] plates = { "album.coach", "home.daily", "home.poker", "adopt.greet", "ad.hand", "coach.line" };
                    string[] plateText =
                    {
                        "Your first upgrade is free!\nTap Upgrade.",
                        "Tap Daily\nfor a bonus!",
                        "You earned coins!\nTap poker to bet them.",
                        "Look, a bird followed you home!",
                        "Tap to unlock your bonus!",
                        TipPill.BranchPickup,
                    };
                    bool[] rails = { false, true, false, false, false, false };
                    var rail0 = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 0);
                    var rail1 = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, false, 1);
                    var rail2 = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 0);
                    var rail3 = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 1);
                    var rail4 = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 2);
                    var coinInk = FlockFiveApp.HomeCoinInk(fieldW, fieldH, safe);
                    float safeGuiTop = fieldH - safe.yMax;
                    float safeGuiBot = fieldH - safe.yMin;
                    string[] wrapSpot = { "adopt.greet", "home.poker", "home.daily", "home.intro" };
                    string[] wrapText =
                    {
                        "Look, a bird followed you home!",
                        "You earned coins!\nTap poker to bet them.",
                        "Tap Daily\nfor a bonus!",
                        "Look, a bird followed you home!",
                    };
                    for (int w = 0; w < wrapSpot.Length; w++)
                    {
                        var wrapPlate = FlockFiveApp.TipFrame(fieldW, fieldH, safe, wrapSpot[w]);
                        bool ipadWrap = winW == 820 && FlockFiveApp.IpadHomeTip(wrapSpot[w]);
                        bool phoneWrap = TipPill.PhoneField(fieldW);
                        // Brandon 2026-12-05: all phone home tips use the floor plate height.
                        int wrapH = phoneWrap
                            ? FlockFiveApp.HomeFloorPlateHeight(fieldW, fieldH, safe)
                            : ipadWrap
                                ? FlockFiveApp.HomeTipHeight(fieldW, fieldH, safe)
                                : TipPill.Height(fieldH);
                        int wrapCap = FlockFiveApp.TipCap(fieldW, fieldH, safe, wrapSpot[w]);
                        float wrapInner = TipPill.InnerWidth(wrapPlate, wrapCap, fieldW);
                        bool whole = TipPill.WordsFit(wrapText[w], wrapInner, wrapCap)
                            && Mathf.Abs(wrapPlate.height - wrapH) < 0.6f;
                        if (!whole)
                            same.Append(winW).Append(s == 0 ? " wrap " : "+safe wrap ").Append(wrapSpot[w]).Append("; ");
                    }
                    if (winW == 820)
                    {
                        int hh = FlockFiveApp.HomeTipHeight(fieldW, fieldH, safe);
                        int hc = FlockFiveApp.HomeTipCap(fieldH, hh);
                        int wantH = FlockFiveApp.HomeFloorPlateHeight(fieldW, fieldH, safe);
                        int wantC = FlockFiveApp.HomeTipCap(fieldH, wantH);
                        var intro = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "home.intro");
                        var greet = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "adopt.greet");
                        var albumStay = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "album.coach");
                        var gardenLine = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "coach.line");
                        var gardenRule = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "coach.rule");
                        var gardenGift = FlockFiveApp.TipFrame(fieldW, fieldH, safe, "gift.yours");
                        int gardenCap = FlockFiveApp.TipCap(fieldW, fieldH, safe, "coach.line");
                        float column = TipPill.PlayColumnCenter(fieldW, fieldH, safe);
                        bool centered = Mathf.Abs(gardenLine.center.x - column) <= 2f
                            && Mathf.Abs(gardenRule.center.x - column) <= 2f
                            && Mathf.Abs(gardenGift.center.x - column) <= 2f;
                        Check(s == 0 ? "garden-center-820" : "garden-center-820-safe", centered,
                            "pill " + gardenLine.center.x.ToString("0.0") + " column " + column.ToString("0.0"));
                        bool gardenKlass = gardenCap == TipPill.IpadGardenCap
                            && Mathf.Abs(gardenLine.height - TipPill.IpadGardenHeight) < 0.6f
                            && Mathf.Abs(gardenRule.height - gardenLine.height) < 0.6f
                            && Mathf.Abs(gardenGift.height - gardenLine.height) < 0.6f
                            && Mathf.Abs(gardenRule.width - gardenLine.width) < 1.5f
                            && Mathf.Abs(gardenGift.width - gardenLine.width) < 1.5f;
                        bool klass = hh == wantH && hc == wantC
                            && Mathf.Abs(intro.height - wantH) < 0.6f
                            && Mathf.Abs(greet.height - wantH) < 0.6f
                            && Mathf.Abs(albumStay.height - TipPill.Height(fieldH)) < 0.6f
                            && gardenKlass;
                        if (!klass)
                            same.Append(winW).Append(s == 0 ? " ipad-class " : "+safe ipad-class ")
                                .Append(hh).Append("/").Append(hc)
                                .Append(" intro ").Append(intro.height.ToString("0"))
                                .Append(" garden ").Append(gardenCap)
                                .Append("/").Append(gardenLine.height.ToString("0"))
                                .Append("; ");
                    }
                    for (int t = 0; t < tips.Count; t++)
                    {
                        var floor = TipPill.Place(fieldW, fieldH, safe.yMin, TipPill.Band.Floor);
                        int floorCap = TipPill.Cap(fieldH);
                        if (TipPill.WordsFit(tips[t], TipPill.InnerWidth(floor, floorCap), floorCap)) continue;
                        same.Append(winW).Append(s == 0 ? " wrap " : "+safe wrap ").Append(tips[t]).Append("; ");
                    }
                    for (int c = 0; c < targets.Length; c++)
                    {
                        if (targets[c].width < 2f) continue;
                        var plateBan = FlockFiveApp.TipPlate(fieldW, fieldH, safe, plates[c], plateText[c]);
                        var ban = new Rect[] { plateBan, logo, coins, rail0, rail1, rail2, rail3, rail4, home, restart };
                        Vector2 aim;
                        Rect rest;
                        Rect press;
                        bool restStored;
                        if (who[c] == "upgrade")
                        {
                            aim = FlockFiveApp.UpgradeGloveSettle(targets[c], ui, fieldW, fieldH, safeGuiTop, safe.yMin);
                            bool fromLeft = aim.x < targets[c].center.x;
                            float ang = fromLeft ? 90f : -90f;
                            float gdh = FlockFiveApp.GloveDh(ui);
                            rest = FlockFiveApp.GlovePaintedBox(aim, ang, gdh, 0f, fromLeft);
                            press = FlockFiveApp.GlovePaintedBox(aim, ang, gdh, 1f, fromLeft);
                            restStored = true;
                        }
                        else if (who[c] == "daily")
                        {
                            var pose = FlockFiveApp.CoachTapSide(targets[c], logo, fieldW, fieldH, safe, default, home, restart, coinInk);
                            aim = pose.End;
                            float gdh = FlockFiveApp.GloveDh(ui);
                            rest = FlockFiveApp.GlovePaintedBox(aim, pose.Angle, gdh, 0f, pose.Mirror);
                            press = FlockFiveApp.GlovePaintedBox(aim, pose.Angle, gdh, 1f, pose.Mirror);
                            restStored = true;
                        }
                        else if (who[c] == "poker")
                        {
                            var pose = FlockFiveApp.CoachTapSide(targets[c], plateBan, fieldW, fieldH, safe, default, home, restart);
                            aim = pose.End;
                            float gdh = FlockFiveApp.GloveDh(ui);
                            rest = FlockFiveApp.GlovePaintedBox(aim, pose.Angle, gdh, 0f, pose.Mirror);
                            press = FlockFiveApp.GlovePaintedBox(aim, pose.Angle, gdh, 1f, pose.Mirror);
                            restStored = true;
                        }
                        else
                        {
                            aim = FlockFiveApp.GloveOutside(targets[c], ban, fieldW, fieldH, ui, rails[c], safeGuiTop, safe.yMin);
                            rest = FlockFiveApp.PaintGloveRect(aim, ui, 0f);
                            restStored = rest == FlockFiveApp.GlovePainted;
                            press = FlockFiveApp.PaintGloveRect(aim, ui, 1f);
                        }
                        bool inside = FlockFiveApp.GloveInside(rest, 0f, safeGuiTop, fieldW, safeGuiBot)
                            && FlockFiveApp.GloveInside(press, 0f, safeGuiTop, fieldW, safeGuiBot);
                        string[] banName = { "plate", "logo", "coins", "daily", "vip", "coin-slot", "hive", "poker", "home", "restart" };
                        bool banClear = true;
                        string banHit = "";
                        for (int b = 0; b < ban.Length; b++)
                        {
                            if (ban[b].width > 2f && (rest.Overlaps(ban[b]) || press.Overlaps(ban[b])))
                            {
                                banClear = false;
                                if (banHit.Length == 0) banHit = b < banName.Length ? banName[b] : b.ToString();
                            }
                        }
                        if (who[c] == "daily" && coinInk.width > 2f
                            && (rest.Overlaps(coinInk) || press.Overlaps(coinInk)))
                            banClear = false;
                        if (who[c] == "upgrade")
                        {
                            FlockFiveApp.UpgradeWordBoxes(targets[c], out var upInk, out var freeInk);
                            if (rest.Overlaps(upInk) || press.Overlaps(upInk) || rest.Overlaps(freeInk) || press.Overlaps(freeInk))
                                banClear = false;
                        }
                        // A rail stacks, so the hand stays to the right of the icon.
                        float belowGap = rest.yMin - targets[c].yMax;
                        float rightGap = rest.xMin - targets[c].xMax;
                        float leftGap = targets[c].xMin - rest.xMax;
                        bool nearEdge = (belowGap >= 0f && belowGap <= 4f)
                            || (rightGap >= 0f && rightGap <= 4f)
                            || (leftGap >= 0f && leftGap <= 4f);
                        bool belowIcon = rest.yMin + 0.5f >= targets[c].yMax - 0.6f;
                        bool railSide = !rails[c] || rest.xMin + 0.5f >= targets[c].xMax - 0.6f || belowIcon;
                        bool gloveClear = restStored && (who[c] == "upgrade" || who[c] == "daily" || who[c] == "poker" || press == FlockFiveApp.GlovePainted)
                            && !rest.Overlaps(targets[c]) && !press.Overlaps(targets[c])
                            && !targets[c].Contains(aim)
                            && inside && banClear && railSide && nearEdge;
                        if (!gloveClear)
                        {
                            string why = banHit;
                            if (rest.Overlaps(targets[c]) || press.Overlaps(targets[c])) why = why.Length == 0 ? "target" : why + "+target";
                            if (!inside) why = why.Length == 0 ? "inside" : why + "+inside";
                            if (!nearEdge) why = why.Length == 0 ? "near" : why + "+near";
                            if (!railSide) why = why.Length == 0 ? "rail" : why + "+rail";
                            same.Append(winW).Append(s == 0 ? " glove " : "+safe glove ").Append(who[c])
                                .Append(" ").Append(why)
                                .Append(" rest ").Append(rest.ToString())
                                .Append(" press ").Append(press.ToString())
                                .Append("; ");
                        }
                    }
                }
            }
            DeviceFit.TestWindow = keepFit;
            Check("gift-coach-clears-panel", giftBad.Length == 0, giftBad.ToString());
            Check("every-spot-one-rect", same.Length == 0, same.ToString());
            var plate = TipPill.Place(664f, 1180f, 34f, TipPill.Band.Floor);
            var words = new Rect(plate.x + 36f, plate.y + 24f, plate.width - 72f, plate.height - 48f);
            var slot = DismissBird.IconRect(plate, words, 34);
            var fitted = DismissBird.FitText(words, slot, 34);
            bool birdInCorner = slot.width >= DismissBird.SizeMinPx - 0.5f
                && slot.x >= plate.x - 0.5f && slot.y >= plate.y - 0.5f
                && slot.xMax <= plate.xMax + 0.5f && slot.yMax <= plate.yMax + 0.5f
                && (plate.xMax - slot.xMax) <= 8f && (plate.yMax - slot.yMax) <= 8f
                && slot.center.x > plate.center.x && slot.center.y > plate.center.y
                && !slot.Overlaps(fitted)
                && fitted.width >= 48f && fitted.height >= 8f;
            Check("glove-not-bottom-right", birdInCorner, slot.ToString() + " plate " + plate + " words " + fitted);

            float? keepWindow = DeviceFit.TestWindow;
            try
            {
                DeviceFit.TestWindow = 402f / 874f;
                float ps = DeviceFit.Ui(402f, 874f);
                var table = new Rect(0f, 0f, 402f, 874f);
                var deal = FlockFiveApp.PokerDealRect(402f, 874f, table);
                float side = Mathf.Clamp(30f * ps, 26f, 36f * ps);
                var plus = new Rect(deal.x - 12f - side, deal.center.y - side * 0.5f, side, side);
                var amount = new Rect(plus.x - 10f - 140f, plus.y, 140f, side);
                // Brandon t454 (changed b125, was GloveOutside: the upright outline beside DEAL, off
                // DEAL, which drew the 45-degree fingertip at the + disc): the bet glove's fingertip
                // lands on the painted DEAL button; the hand as drawn stays off the amount, +, and the pill.
                var aim = FlockFiveApp.PokerBetGloveAim(plus, deal, 402f, 874f, 0f, 0f, ps);
                float dh = FlockFiveApp.GloveDh(ps);
                var body0 = FlockFiveApp.PokerBetHandRect(aim, dh, 0f);
                var body1 = FlockFiveApp.PokerBetHandRect(aim, dh, 1f);
                var dealCap = PushButton.FlowerCap(deal);
                bool onControl = !plus.Overlaps(body0) && !plus.Overlaps(body1)
                    && !plus.Contains(aim) && FlockFiveApp.PokerDealPainted(deal, aim)
                    && FlockFiveApp.GloveInside(body0, 0f, 0f, 402f, 874f)
                    && FlockFiveApp.GloveInside(body1, 0f, 0f, 402f, 874f);
                bool offAmount = !amount.Overlaps(body0) && !amount.Overlaps(body1) && !amount.Contains(aim);
                var betPill = FlockFiveApp.TipFrame(402f, 874f, new Rect(0f, 0f, 402f, 874f), "poker.table");
                int betCap = TipPill.Cap(874f);
                float betCol = TipPill.InnerWidth(betPill, betCap, 402f);
                var betWords = new Rect(betPill.x + (betPill.width - betCol) * 0.5f, betPill.y, betCol, betPill.height);
                bool offPill = !body0.Overlaps(betWords) && !body1.Overlaps(betWords) && !betWords.Contains(aim);
                Check("poker-bet-glove-off-the-amount", onControl && offAmount && offPill,
                    "aim " + aim + " on " + onControl + " amount " + offAmount + " pill " + offPill);
            }
            finally
            {
                DeviceFit.TestWindow = keepWindow;
            }
            string pokerSrc = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            int betTick = pokerSrc.IndexOf("bool TickPokerPageTutor(");
            int betEnd = betTick >= 0 ? pokerSrc.IndexOf("void NotePokerTutorAims(", betTick) : -1;
            string betBody = betTick >= 0 && betEnd > betTick ? pokerSrc.Substring(betTick, betEnd - betTick) : "";
            Check("poker-bet-glove-aims-outside",
                betBody.Contains("PokerBetGloveAim(")
                && betBody.Contains("CoachGloveBelow(")
                && betBody.IndexOf("CoachTapAt(deal") < 0, "");
            string claimCoach = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            string claimHome = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            int claimDraw = claimCoach.IndexOf("void DrawDailyClaimLine(");
            int claimGuard = claimDraw >= 0 ? claimCoach.IndexOf("DailyBonus.ClaimedToday", claimDraw) : -1;
            Check("claim-hides-tip-and-glove",
                claimGuard > claimDraw
                && claimHome.Contains("&& !DailyBonus.ClaimedToday")
                && claimCoach.Contains("if (_dailyOpen && DailyBonus.ClaimedToday)"),
                "draw " + claimGuard);
            DailyBonus.TestDropMemory();
            DailyBonus.Boot();
            bool beforeClaim = !DailyBonus.ClaimedToday && DailyBonus.OfferReady;
            DailyBonus.TestLand(500, true);
            bool afterClaim = DailyBonus.ClaimedToday && !DailyBonus.OfferReady;
            DailyBonus.TestDropMemory();
            Check("claim-plate-flips-before-the-cue", beforeClaim && afterClaim, "before " + beforeClaim + " after " + afterClaim);
            if (fail > 0) throw new System.Exception("tip-pill " + fail);
        }

        static string TipTextSpot(string text)
        {
            if (string.IsNullOrEmpty(text)) return "coach.line";
            if (text.IndexOf("Tap a branch to pick", System.StringComparison.Ordinal) >= 0) return "coach.line";
            if (text.IndexOf("Tap Daily", System.StringComparison.Ordinal) >= 0) return "home.daily";
            if (text.IndexOf("followed you home", System.StringComparison.Ordinal) >= 0
                || text.IndexOf("Tap your bird", System.StringComparison.Ordinal) >= 0) return "adopt.greet";
            if (text.IndexOf("back button", System.StringComparison.Ordinal) >= 0) return "poker.back";
            if (text.IndexOf("poker", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Deal", System.StringComparison.Ordinal) >= 0
                || text.IndexOf("bet", System.StringComparison.OrdinalIgnoreCase) >= 0) return "home.poker";
            if (text.IndexOf("unlock your bonus", System.StringComparison.Ordinal) >= 0) return "ad.hand";
            if (text.IndexOf("It's yours", System.StringComparison.Ordinal) >= 0
                || text.IndexOf("It’s yours", System.StringComparison.Ordinal) >= 0) return "gift.yours";
            if (text.IndexOf("restart", System.StringComparison.OrdinalIgnoreCase) >= 0) return "restart.ask";
            if (text.IndexOf("VIP", System.StringComparison.Ordinal) >= 0) return "vip.welcome";
            if (text.IndexOf("card", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Upgrade", System.StringComparison.Ordinal) >= 0
                || text.IndexOf("page", System.StringComparison.OrdinalIgnoreCase) >= 0) return "album.coach";
            if (text.IndexOf("honey", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("comb", System.StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Badger", System.StringComparison.Ordinal) >= 0) return "badger.caption";
            if (text.IndexOf("hive", System.StringComparison.OrdinalIgnoreCase) >= 0) return "home.intro";
            return "coach.line";
        }
    }
}
#endif
