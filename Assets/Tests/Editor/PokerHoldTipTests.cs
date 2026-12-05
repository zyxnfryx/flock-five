#if UNITY_EDITOR
using UnityEngine;

namespace FlockFive.Editor
{
    // b125 (Brandon, build 124 live iPhone 1206x2622): "Tap a card to hold it, then tap Draw."
    // covered the lower half of the dealt fan. "This is now hidden and unplayable."
    // native-tips measured the flat five-card row model (PokerHandRow). The dealt hand paints as
    // a fan just above DEAL, and a held card slides up to the page's row. This suite measures
    // what the page paints (PokerHoldPaint: fan at roll with sway and hover, held row with lift
    // and leaf) and the DRAW disc, at point and native phones and the iPad fields.
    public static class PokerHoldTipTests
    {
        struct Field { public string Tag; public float W, H, Top, Bot; }

        static readonly Field[] Fields =
        {
            new Field { Tag = "402x874", W = 402, H = 874, Top = 62, Bot = 34 },
            new Field { Tag = "360x780", W = 360, H = 780, Top = 40, Bot = 24 },
            new Field { Tag = "412x915", W = 412, H = 915, Top = 40, Bot = 24 },
            new Field { Tag = "375x667", W = 375, H = 667, Top = 20, Bot = 0 },
            new Field { Tag = "1206x2622", W = 1206, H = 2622, Top = 186, Bot = 102 },
            new Field { Tag = "1179x2556", W = 1179, H = 2556, Top = 177, Bot = 102 },
            new Field { Tag = "1080x2400", W = 1080, H = 2400, Top = 120, Bot = 72 },
            new Field { Tag = "664x1180", W = 664, H = 1180, Top = 24, Bot = 20 },
            new Field { Tag = "820x1180", W = 820, H = 1180, Top = 24, Bot = 20 },
            // No safe insets (the editor harness stills): same rules.
            new Field { Tag = "1206x2622-flat", W = 1206, H = 2622, Top = 0, Bot = 0 },
            new Field { Tag = "1179x2556-flat", W = 1179, H = 2556, Top = 0, Bot = 0 },
            new Field { Tag = "1080x2400-flat", W = 1080, H = 2400, Top = 0, Bot = 0 },
            new Field { Tag = "402x874-flat", W = 402, H = 874, Top = 0, Bot = 0 },
        };

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[poker-hold-tip] PASS " + name + (detail.Length > 0 ? "  " + detail : ""));
                else
                {
                    fail++;
                    Debug.LogError("[poker-hold-tip] FAIL " + name + " " + detail);
                }
            }

            var keep = DeviceFit.TestWindow;
            var cover = new System.Text.StringBuilder();
            var info = new System.Text.StringBuilder();
            var model = new System.Text.StringBuilder();
            var shrunk = new System.Text.StringBuilder();
            var edge = new System.Text.StringBuilder();
            try
            {
                foreach (var f in Fields)
                {
                    DeviceFit.TestWindow = f.W / f.H;
                    var safe = new Rect(0f, f.Bot, f.W, f.H - f.Top - f.Bot);
                    var hold = FlockFiveApp.TipFrame(f.W, f.H, safe, "poker.hold");
                    var paint = FlockFiveApp.PokerHoldPaint(f.W, f.H, safe);
                    var draw = FlockFiveApp.PokerDealRect(f.W, f.H, safe);
                    var row = FlockFiveApp.PokerTableRow(f.W, f.H, safe);
                    float top = FlockFiveApp.PokerHoldCeil(f.W, f.H, safe);
                    var chrome = FlockFiveApp.LayoutPokerChrome(f.W, f.H, safe, DeviceFit.Ui(f.W, f.H));
                    var table = FlockFiveApp.TipFrame(f.W, f.H, safe, "poker.table");
                    info.Append(f.Tag).Append(" hold ").Append(hold).Append(" paint ").Append(paint)
                        .Append(" row ").Append(row).Append(" top ").Append(top.ToString("0.0"))
                        .Append(" draw ").Append(draw).Append(" table ").Append(table).Append("; ");
                    // The old bet-step seat covers the painted fan; the hold step must not.
                    if (table.Overlaps(paint)) model.Append(f.Tag).Append(" ");
                    // Brandon, 2026-11-29: off the logo (wordmark and halo), PAY TABLE, the painted
                    // fan and held row, DRAW, the Back medal and the coin balance.
                    // Brandon, 2026-12-03: may overlap the achievements trophy; full width of the
                    // screen (the phone band, or the iPad class plate) when it sits in that lane.
                    float s = DeviceFit.Ui(f.W, f.H);
                    var trophy = FlockFiveApp.PokerFivesIconBox(chrome.PayTab, s, f.W);
                    float logoTop = FlockFiveApp.PokerHoldPayTop(f.W, f.H, safe);
                    float room = paint.yMin - FlockFiveApp.PokerHoldGap * s - logoTop;
                    int k = TipPill.PointScale(f.W, f.H);
                    int cap = FlockFiveApp.TipCap(f.W, f.H, safe, "poker.hold") / k;
                    float inner = FlockFiveApp.PokerHoldInner(f.W, f.H, safe, hold) / k;
                    float textH = FlockFiveApp.PokerHoldTextH(inner, cap);
                    int rows = FlockFiveApp.PokerHoldRows(inner, cap);
                    // Full band when it fits under PAY TABLE (trophy may be overlapped); otherwise
                    // a shorter full-width plate in that lane, line at a readable size (18 pt floor).
                    bool fullW = Mathf.Abs(hold.width - table.width) < 0.5f && Mathf.Abs(hold.x - table.x) < 0.6f;
                    bool full = fullW && Mathf.Abs(hold.height - table.height) < 0.5f;
                    bool fullFits = room >= table.height - 0.5f;
                    bool upper = paint.height < 2f || hold.yMax <= paint.yMin + 0.5f;
                    var wideLane = new Rect(table.x, logoTop, table.width, Mathf.Max(1f, room));
                    bool wideFits = room >= 8f && FlockFiveApp.PokerHoldCapFor(f.W, f.H, safe, wideLane) >= FlockFiveApp.PokerHoldReadableCap * k;
                    // Brandon, 2026-12-04 (t466): on iPhone the tip may cover PAY TABLE. When the lane
                    // under PAY TABLE cannot hold the line at 18 pt, a phone takes the full-width lane
                    // under the wordmark ink (over PAY TABLE and the trophy), above the painted cards,
                    // if that lane holds the line at 18 pt. iPad never covers PAY TABLE.
                    bool phone = TipPill.PhoneField(f.W, f.H);
                    float overTop = FlockFiveApp.PokerHoldOverPayTop(f.W, f.H, safe);
                    float overRoom = paint.yMin - FlockFiveApp.PokerHoldGap * s - overTop;
                    var overLane = new Rect(table.x, overTop, table.width, Mathf.Max(1f, overRoom));
                    bool overFits = phone && !fullFits && !wideFits && overRoom >= 8f
                        && FlockFiveApp.PokerHoldCapFor(f.W, f.H, safe, overLane) >= FlockFiveApp.PokerHoldReadableCap * k;
                    // Full width in the lane under PAY TABLE when that lane can hold the line at 18 pt;
                    // on iPhone, else full width over PAY TABLE. Otherwise the side seat (left of
                    // PAY TABLE) or the low seat (under the fan).
                    bool sized = fullFits ? full
                        : hold.height <= table.height + 0.5f && cap >= FlockFiveApp.PokerHoldReadableCap && textH <= hold.height / k - 6f + 0.5f
                            && (wideFits || overFits ? fullW && upper : true);
                    if (overFits) info.Append(" overPay ").Append(overLane);
                    if (!full) shrunk.Append(f.Tag).Append(" ").Append(hold.width.ToString("0")).Append("x").Append(hold.height.ToString("0"))
                        .Append(" of ").Append(table.width.ToString("0")).Append("x").Append(table.height.ToString("0"))
                        .Append(" cap ").Append(cap).Append("pt rows ").Append(rows).Append("; ");
                    info.Append(" logoTop ").Append(logoTop.ToString("0.0")).Append(" room ").Append(room.ToString("0.0"))
                        .Append(" cap ").Append(cap).Append(" rows ").Append(rows).Append(" textH ").Append(textH.ToString("0.0"))
                        .Append(" pay ").Append(chrome.PayTab).Append(" trophy ").Append(trophy).Append(" halo ").Append(chrome.Halo).Append("; ");
                    float inkBottom = FlockFiveApp.PokerLogoInkBottom(f.W, f.H, safe);
                    bool clear = paint.width > 2f && !hold.Overlaps(paint) && !hold.Overlaps(draw)
                        && !hold.Overlaps(chrome.Back) && !hold.Overlaps(chrome.Coins)
                        && !hold.Overlaps(chrome.Title) && !hold.Overlaps(chrome.Halo)
                        && (overFits || !hold.Overlaps(chrome.PayTab))
                        && hold.yMin >= top - 0.5f && hold.yMin >= 0f && hold.yMax <= f.H
                        && hold.yMin >= inkBottom + FlockFiveApp.PokerHoldGap * s - 0.5f
                        && sized;
                    // Brandon 2026-12-04: on iPhone the painted plate covers PAY TABLE and the trophy
                    // it overlaps, on screen, at the band's seat and height, centered on the band;
                    // and neither control takes a tap through it. iPad paints the band as is.
                    var plateNow = FlockFiveApp.PokerHoldCover(f.W, f.H, safe, hold, out bool flush);
                    bool onPay = chrome.PayTab.width > 2f && hold.Overlaps(chrome.PayTab);
                    bool onTrophy = trophy.width > 2f && hold.Overlaps(trophy);
                    bool edgeOk = Mathf.Abs(plateNow.y - hold.y) < 0.5f && Mathf.Abs(plateNow.height - hold.height) < 0.5f
                        && plateNow.xMin >= -0.5f && plateNow.xMax <= f.W + 0.5f
                        && Mathf.Abs(plateNow.center.x - hold.center.x) < 0.6f;
                    if (phone)
                    {
                        if (onPay) edgeOk &= plateNow.xMax >= chrome.PayTab.xMax - 0.5f && flush
                            && FlockFiveApp.PokerHoldUncovered(chrome.PayTab, plateNow).width < 2f == (hold.yMin <= chrome.PayTab.yMin && hold.yMax >= chrome.PayTab.yMax);
                        if (onTrophy) edgeOk &= plateNow.xMax >= trophy.xMax - 0.5f;
                        if (!onPay && !onTrophy) edgeOk &= plateNow == hold;
                    }
                    else edgeOk &= plateNow == hold && !flush;
                    info.Append(" plate ").Append(plateNow).Append(flush ? " flush" : "").Append("; ");
                    if (!edgeOk)
                        edge.Append(f.Tag).Append(" plate ").Append(plateNow).Append(" hold ").Append(hold)
                            .Append(" pay ").Append(chrome.PayTab).Append(" trophy ").Append(trophy).Append(" flush ").Append(flush).Append("; ");
                    // Preferred wrap: "Tap a card to hold it, / then tap Draw." when the first
                    // phrase fits and the whole line does not, at this cap (18 pt floor or better).
                    string first = "Tap a card to hold it,";
                    bool firstFits = TipPill.TextWidth(first, cap) <= inner + 0.5f;
                    bool wholeFits = TipPill.TextWidth("Tap a card to hold it, then tap Draw.", cap) <= inner + 0.5f;
                    if ((wideFits || overFits) && firstFits && !wholeFits && rows != 2)
                        cover.Append(f.Tag).Append(" wrap rows ").Append(rows).Append(" inner ").Append(inner.ToString("0.0")).Append(" cap ").Append(cap).Append("; ");
                    if (!clear)
                        cover.Append(f.Tag).Append(" hold ").Append(hold).Append(" paint ").Append(paint)
                            .Append(" draw ").Append(draw).Append(" pay ").Append(chrome.PayTab).Append(" trophy ").Append(trophy)
                            .Append(" halo ").Append(chrome.Halo).Append(" title ").Append(chrome.Title)
                            .Append(" top ").Append(top.ToString("0.0")).Append(" sized ").Append(sized).Append(" cap ").Append(cap).Append(" textH ").Append(textH.ToString("0.0")).Append("; ");
                }
            }
            finally
            {
                DeviceFit.TestWindow = keep;
            }
            Debug.Log("[poker-hold-tip] INFO " + info);
            Check("hold-tip-full-width-off-the-logo-pay-table-fan-and-draw", cover.Length == 0, cover.ToString());
            Check("hold-plate-covers-pay-table-and-trophy-edges-on-iphone", edge.Length == 0, edge.ToString());
            Debug.Log("[poker-hold-tip] INFO shorter plate at: " + (shrunk.Length > 0 ? shrunk.ToString() : "none"));
            Check("poker-table-seat-would-cover-the-fan-somewhere", model.Length > 0, "sizes " + model);

            string app = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.cs");
            Check("hold-line-uses-the-hold-spot",
                app.Contains("line == PokerHoldLine ? \"poker.hold\"") && CaptionStyles.IsBanner("poker.hold") == CaptionStyles.IsBanner("poker.table"), "");
            Check("page-and-paint-share-the-row",
                app.Contains("float rowY = PokerTableRowY(PhoneArea.W, PhoneArea.H, safe, s, below, payTab, cardH);")
                && app.Contains("=> PokerFanRestFor(PhoneArea.W, PhoneArea.H, PhoneArea.Safe, fanIndex, fanCount, row, bump);"), "");
            string coach = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            Check("hold-line-breaks-after-the-comma-when-two-rows",
                coach.Contains("shown = PokerHoldBreak(st, text, shown, drawPx, colW);"), "");
            // Brandon 2026-12-03: the tip paints in front of the achievements chip it may overlap.
            // Brandon 2026-12-04 (t466): and in front of the closed PAY TABLE button; the opened
            // pay table still paints after the tip.
            int chipAt = app.IndexOf("if (!_pokerStamp) DrawPokerFivesChip(PokerPayTabRect(below, s), s);", System.StringComparison.Ordinal);
            int shutAt = app.IndexOf("if (payShut) DrawPokerPayTable(below, s);", System.StringComparison.Ordinal);
            int tipAt = app.IndexOf("DrawPokerPageTutor(s, rowBox, betR, actR, holdCeil, below);", System.StringComparison.Ordinal);
            int payAt = app.IndexOf("if (!payShut) DrawPokerPayTable(below, s);", System.StringComparison.Ordinal);
            Check("hold-tip-paints-in-front-of-the-achievements-chip",
                chipAt > 0 && tipAt > chipAt
                && app.IndexOf("DrawPokerFivesChip(", System.StringComparison.Ordinal) == app.LastIndexOf("DrawPokerFivesChip(", System.StringComparison.Ordinal), "");
            Check("hold-tip-paints-in-front-of-the-closed-pay-table-only",
                shutAt > chipAt && tipAt > shutAt && payAt > tipAt
                && app.Contains("bool payShut = !_pokerStamp && PokerPayShut();")
                && app.Contains("bool PokerPayShut() => _pokerPayAnim <= 0.01f && !_pokerPayOpen;"), "");
            string coach2 = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            string fives = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.FivesBoard.cs");
            Check("hold-plate-paints-the-cover-and-shields-the-controls",
                coach2.Contains("plate = PokerHoldCover(fieldW, fieldH, safe, pill, out flush);")
                && app.Contains("if (HitPad(PokerHoldShield(tab), out bool tabHeld))")
                && fives.Contains("if (HitPad(PokerHoldShield(chip), out bool held))"), "");
            if (fail > 0) throw new System.Exception("poker-hold-tip " + fail);
        }
    }
}
#endif
