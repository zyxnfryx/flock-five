#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FlockFive.Editor
{
    // The home pill must never sit on Goldie's nameplate. Four poses (hover, glide,
    // landing, hop/perched) at the real play widths: 664 is the iPad 820x1180 window
    // after PhoneArea pillars it to 9:16, then 402, 412 and 360. Every home tip
    // spot, the painted plate (TipPlate).
    //
    // No static pill seat clears every pose at once (hover, glide and landing cover
    // the whole open gap on 664, and the phone band has 104 px for a 146 px pill
    // between the perched sign and DEAL). So the rule is the avatar's: a lesson tip
    // makes the bird yield, and it only takes a seat or a circle whose body, nameplate
    // included, misses FlockFiveApp.HomePillKeepOut(painted pill). The sweep asserts
    // that every sample the rule accepts shows the real "Goldie" sign (HomeGoldiePlate)
    // with zero overlap, that hover always has clear air, and prints the table.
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
                float ui = DeviceFit.Ui(fieldW, fieldH);
                float icon = FlockFiveApp.HomeAvatarBirdPx(fieldH);
                float tail = FlockFiveApp.AvatarPlateDrop(ui);
                float pad = 6f * ui;
                var row = new StringBuilder();
                for (int pose = 0; pose < 4; pose++)
                {
                    plates.Clear();
                    FlockFiveApp.HomeGoldiePosePlates(fieldW, fieldH, safe, pose, plates);
                    string pn = FlockFiveApp.PoseNames[pose];
                    // The bird is allowed a pose only if its body, nameplate tail included
                    // (the rect the avatar yield tests), misses the painted pill. Anything
                    // it is allowed must show the plate with zero overlap. Hover must have air.
                    float worst = 0f;
                    int allowedMin = int.MaxValue;
                    var bad = new StringBuilder();
                    for (int p = 0; p < spots.Length; p++)
                    {
                        var pill = FlockFiveApp.TipPlate(fieldW, fieldH, safe, spots[p], Line(spots[p]));
                        int allowed = 0;
                        for (int i = 0; i < plates.Count; i++)
                        {
                            // Plate center x is the bird x; the quad sits above its plate.
                            var c = new Vector2(plates[i].center.x, plates[i].yMin - 1f * ui - icon * 0.5f);
                            var body = FlockFiveApp.AvatarBodyRect(c, icon, pad, ui, tail);
                            if (body.Overlaps(FlockFiveApp.HomePillKeepOut(pill, icon, ui, tail))) continue;
                            allowed++;
                            float a = OverlapArea(pill, plates[i]);
                            if (a > worst) worst = a;
                            if (a > 0f)
                                bad.Append(spots[p]).Append(" ").Append(a.ToString("0")).Append(" px2; ");
                        }
                        if (allowed < allowedMin) allowedMin = allowed;
                        if (pose == 0 && allowed == 0)
                            bad.Append(spots[p]).Append(" no clear air for hover, pill y=")
                                .Append(pill.yMin.ToString("0")).Append("-").Append(pill.yMax.ToString("0")).Append("; ");
                    }
                    row.Append(pn).Append("=").Append(worst.ToString("0")).Append(" (min allowed ")
                        .Append(allowedMin).Append("/").Append(plates.Count).Append(") ");
                    Check("no-overlap-" + fieldW + "-" + pn, plates.Count > 0 && bad.Length == 0,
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
