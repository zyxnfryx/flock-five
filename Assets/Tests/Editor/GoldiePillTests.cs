#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FlockFive.Editor
{
    // The home pill must never sit on Goldie's nameplate. Four poses (hover, glide,
    // landing, hop/perched) at the real play widths: 664 is the iPad 820x1180 window
    // after PhoneArea pillars it to 9:16, then 402, 412 and 360. Every home tip
    // spot, the painted plate (TipPlate), zero overlap.
    public static class GoldiePillTests
    {
        static readonly Vector2Int[] Windows =
        {
            new Vector2Int(820, 1180), new Vector2Int(402, 874), new Vector2Int(412, 892), new Vector2Int(360, 780),
        };

        static string Line(string spot)
        {
            switch (spot)
            {
                case "adopt.greet": return CaptionLayout.AdoptGreetLine;
                case "home.intro": return "Tap your bird for a closer look.";
                case "home.daily": return "Tap Daily\nfor a bonus!";
                case "daily.claim": return "Tap to claim!";
                case "home.poker": return "You earned coins!\nTap poker to bet them.";
                case "home.anchored": return "Tap the back button to return home.";
                default: return CaptionLayout.SparrowLine;
            }
        }

        static Rect hiveArtRect(float w, float h, Rect safe)
        {
            CornerAnchor.Garden(w, h, safe, out _, out _, out _, out _, out var hive);
            return hive;
        }

        static float OverlapArea(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[goldie-pill] PASS " + name);
                else
                {
                    fail++;
                    Debug.LogError("[goldie-pill] FAIL " + name + " " + detail);
                }
            }

            string[] spots = { "home.intro", "home.daily", "home.poker", "home.anchored", "adopt.greet", "daily.claim" };
            var keepFit = DeviceFit.TestWindow;
            var plates = new List<Rect>();
            for (int d = 0; d < Windows.Length; d++)
            {
                int winW = Windows[d].x;
                int winH = Windows[d].y;
                PhoneArea.PlayPixels(winW, winH, out int fieldW, out int fieldH);
                DeviceFit.TestWindow = fieldW / (float)fieldH;
                var safe = new Rect(0f, 0f, fieldW, fieldH);
                var row = new StringBuilder();
                Debug.Log("[goldie-pill] LAYOUT " + fieldW + "x" + fieldH
                    + " logo " + FlockFiveApp.HomeLogoRect(fieldW, fieldH, safe)
                    + " coins " + FlockFiveApp.HomeCoinRowRect(fieldW, fieldH, safe)
                    + " cake " + SplashPress.LevelRect(fieldW, fieldH, safe)
                    + " words " + FlockFiveApp.LevelWordRect(fieldW, fieldH, safe)
                    + " perchBox " + FlockFiveApp.HomePerchRect(fieldW, fieldH, safe)
                    + " goldieRect " + FlockFiveApp.HomeGoldieRect(fieldW, fieldH, safe)
                    + " railL " + FlockFiveApp.HomeRailColumn(fieldW, fieldH, safe, false)
                    + " railR " + FlockFiveApp.HomeRailColumn(fieldW, fieldH, safe, true)
                    + " deal " + FlockFiveApp.PokerDealRect(fieldW, fieldH, safe)
                    + " cards " + FlockFiveApp.PokerHandRow(fieldW, fieldH, safe)
                    + " hive " + hiveArtRect(fieldW, fieldH, safe));
                for (int pose = 0; pose < 4; pose++)
                {
                    plates.Clear();
                    FlockFiveApp.HomeGoldiePosePlates(fieldW, fieldH, safe, pose, plates);
                    float worst = 0f;
                    var bad = new StringBuilder();
                    for (int p = 0; p < spots.Length; p++)
                    {
                        var pill = FlockFiveApp.TipPlate(fieldW, fieldH, safe, spots[p], Line(spots[p]));
                        float spotWorst = 0f;
                        for (int i = 0; i < plates.Count; i++)
                        {
                            float a = OverlapArea(pill, plates[i]);
                            if (a > spotWorst) spotWorst = a;
                        }
                        if (spotWorst > worst) worst = spotWorst;
                        if (spotWorst > 0f)
                            bad.Append(spots[p]).Append(" ").Append(spotWorst.ToString("0")).Append(" px2 pill y=")
                                .Append(pill.yMin.ToString("0")).Append("-").Append(pill.yMax.ToString("0")).Append("; ");
                    }
                    string pn = FlockFiveApp.PoseNames[pose];
                    float py0 = float.MaxValue, py1 = float.MinValue;
                    for (int i = 0; i < plates.Count; i++)
                    {
                        if (plates[i].yMin < py0) py0 = plates[i].yMin;
                        if (plates[i].yMax > py1) py1 = plates[i].yMax;
                    }
                    Debug.Log("[goldie-pill] PLATES " + fieldW + " " + pn + " y " + py0.ToString("0") + "-" + py1.ToString("0"));
                    row.Append(pn).Append("=").Append(worst.ToString("0")).Append(" ");
                    Check("no-overlap-" + fieldW + "-" + pn, plates.Count > 0 && worst <= 0f,
                        "play " + fieldW + "x" + fieldH + " (" + winW + " window) " + pn + " " + bad);
                }
                Debug.Log("[goldie-pill] TABLE window " + winW + " play " + fieldW + "x" + fieldH + " worst px2 " + row);
            }
            DeviceFit.TestWindow = keepFit;
            Debug.Log("[goldie-pill] " + (fail == 0 ? "ALL OK" : "done, " + fail + " failed above"));
        }
    }
}
#endif
