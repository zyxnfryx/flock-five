#if UNITY_EDITOR
using System.IO;
using UnityEngine;

namespace FlockFive.Editor
{
    // The home coin row. Brandon, 2026-12-03: "The coin portion of the bank looks out from view"
    // and "The coin itself should be where the piggy bank was". So the coin icon itself is
    // centered on the old pig slot (the top of the right rail, above the hive), the $amount runs
    // to its left, and the whole row stays on screen, inside the safe area, and clear of the
    // Daily/VIP column, even for $1,234,567. Windows are the real play fields: 820x1180 pillars
    // to 664 wide, then 402, 412 and 360.
    public static class CoinBankTests
    {
        static readonly Vector2Int[] Windows =
        {
            new Vector2Int(820, 1180), new Vector2Int(402, 874), new Vector2Int(412, 915), new Vector2Int(360, 780),
            // Native iPhone pixels. Live build 124 ran at 1206x2622 (iPhone 16 Pro / 17 Pro) and cut the balance off.
            new Vector2Int(1206, 2622), new Vector2Int(1179, 2556),
        };

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[coin-bank] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[coin-bank] FAIL " + name + " " + detail);
                }
            }

            string[] amounts = { "$3,800", "$1,234,567" };
            var bad = new System.Text.StringBuilder();
            var keepFit = DeviceFit.TestWindow;
            try
            {
                for (int d = 0; d < Windows.Length; d++)
                {
                    PhoneArea.PlayPixels(Windows[d].x, Windows[d].y, out int fieldW, out int fieldH);
                    DeviceFit.TestWindow = fieldW / (float)fieldH;
                    for (int v = 0; v < 2; v++)
                    {
                        float safeBot = v == 0 ? 0f : 34f;
                        float safeTop = v == 0 ? 0f : 59f;
                        var safe = new Rect(0f, safeBot, fieldW, Mathf.Max(2f, fieldH - safeBot - safeTop));
                        string tag = Windows[d].x + (v == 0 ? "" : "+safe");
                        var pig = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 0);
                        var hive = FlockFiveApp.SettledRailIcon(fieldW, fieldH, safe, true, 1);
                        var icon = FlockFiveApp.HomeCoinIconRect(fieldW, fieldH, safe);
                        var ink = FlockFiveApp.HomeCoinInk(fieldW, fieldH, safe);
                        var row = FlockFiveApp.HomeCoinRowRect(fieldW, fieldH, safe);
                        var daily = FlockFiveApp.HomeRailColumn(fieldW, fieldH, safe, false);

                        if (Mathf.Abs(icon.center.x - pig.center.x) > 0.01f || Mathf.Abs(icon.center.y - pig.center.y) > 0.01f)
                            bad.Append(tag).Append(" coin center ").Append(icon.center).Append(" vs pig ").Append(pig.center).Append("; ");
                        if (icon.xMin < safe.xMin || icon.xMax > safe.xMax || icon.xMax > fieldW)
                            bad.Append(tag).Append(" coin icon off screen ").Append(icon).Append("; ");
                        if (icon.Overlaps(hive))
                            bad.Append(tag).Append(" coin icon on the hive ").Append(icon).Append("; ");
                        if (!ink.Contains(new Vector2(icon.xMin + 0.5f, icon.center.y)) || ink.xMax < icon.xMax - 0.01f)
                            bad.Append(tag).Append(" ink misses the coin ").Append(ink).Append("; ");
                        if (row.xMin < safe.xMin || row.xMax > safe.xMax || row.xMin < 0f || row.xMax > fieldW)
                            bad.Append(tag).Append(" row off screen ").Append(row).Append("; ");

                        for (int a = 0; a < amounts.Length; a++)
                        {
                            var amt = FlockFiveApp.HomeCoinAmountRect(fieldW, fieldH, safe, amounts[a], out int px);
                            var whole = Rect.MinMaxRect(amt.xMin, Mathf.Min(amt.yMin, icon.yMin), icon.xMax, Mathf.Max(amt.yMax, icon.yMax));
                            if (whole.xMin < safe.xMin + 0.5f || whole.xMax > safe.xMax + 0.01f || whole.xMax > fieldW + 0.01f)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" row off screen ").Append(whole).Append("; ");
                            if (amt.xMax > icon.xMin)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" amount runs into the coin; ");
                            // amt is the painted ink, outline included. Brandon, 2026-12-03: "the balance is riding on top of it".
                            float air = icon.xMin - amt.xMax;
                            float wantAir = FlockFiveApp.CoinAmountAir(DeviceFit.Ui(fieldW, fieldH));
                            if (air + 0.01f < wantAir)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" painted gap ").Append(air.ToString("0.0")).Append(" px < ").Append(wantAir.ToString("0.0")).Append("; ");
                            if (amt.width + 0.01f < TipPill.TextWidth(amounts[a], px) + FlockFiveApp.CoinAmountRimPx(px) * 2f)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" ink width leaves out the outline; ");
                            if (daily.width > 2f && amt.yMin < daily.yMax && amt.yMax > daily.yMin && amt.xMin < daily.xMax)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" amount under the Daily column ").Append(amt).Append(" vs ").Append(daily).Append("; ");
                            if (px < 14)
                                bad.Append(tag).Append(' ').Append(amounts[a]).Append(" text below 14 px; ");
                            Debug.Log("[coin-bank] " + tag + " " + amounts[a] + " px " + px + " amount " + amt + " coin " + icon);
                        }
                    }
                }
            }
            finally
            {
                DeviceFit.TestWindow = keepFit;
            }
            Check("coin-icon-on-the-pig-slot-and-row-on-screen", bad.Length == 0, bad.ToString());

            string root = Path.Combine(Application.dataPath, "_Project/Scripts/App/");
            string app = File.ReadAllText(Path.Combine(root, "FlockFiveApp.cs"));
            string daily2 = File.ReadAllText(Path.Combine(root, "FlockFiveApp.DailyBonus.cs"));
            bool drawn = app.IndexOf("DrawCoinBalance(s, icon.xMax, icon.center.y, HomeCoinTextLeft(") >= 0
                && daily2.IndexOf("DrawCoinBalance(s, icon.xMax, icon.center.y, HomeCoinTextLeft(") >= 0;
            Check("home-and-daily-paint-use-the-same-left-limit", drawn, drawn ? "" : "a home paint path skips HomeCoinTextLeft");
            bool aired = app.IndexOf("float glyphRight = iconR.x - air - (2 + dark);") >= 0
                && app.IndexOf("var coinR = new Rect(iconR.x - 8f * s - size.x") < 0;
            Check("balance-paint-keeps-air-past-its-outline", aired, aired ? "" : "DrawCoinCluster still measures the gap to the label rect, not the painted outline");

            Debug.Log("[coin-bank] " + (fail == 0 ? "ALL OK" : "done, " + fail + " failed above"));
        }
    }
}
#endif
