#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // Option A (b126): matched gold tiles, captions under the tiles at 15 pt,
    // unclipped Restart swirl. Batch: -executeMethod FlockFive.Editor.CornerButtonLayoutTests.Run
    public static class CornerButtonLayoutTests
    {
        [MenuItem("Flock Five/Corner Button Layout Tests")]
        public static void Run()
        {
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[corner-buttons] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }

            var devs = new[]
            {
                new[] { 402f, 874f, 62f, 34f },
                new[] { 360f, 780f, 32f, 16f },
                new[] { 1206f, 2622f, 186f, 102f },
                new[] { 820f, 1180f, 24f, 20f },
            };
            var tags = new[] { "402", "360", "1206", "820" };

            var prev = DeviceFit.TestWindow;
            try
            {
                for (int i = 0; i < devs.Length; i++)
                {
                    float w = devs[i][0], h = devs[i][1], top = devs[i][2], bot = devs[i][3];
                    DeviceFit.TestWindow = w / h;
                    var safe = new Rect(0f, bot, w, h - bot - top);
                    CornerAnchor.Garden(w, h, safe, out _, out _, out _, out var restart, out _);
                    var home = CornerAnchor.TopBarHome(restart, w, safe, h);
                    CornerAnchor.HomeMark(home, w, h, out var homeIcon, out var homeWord);
                    var restartIcon = CornerAnchor.RestartIcon(restart);
                    var restartWord = CornerAnchor.RestartWordRect(restart, w, h);
                    string tag = tags[i];

                    Check("tiles-same-size-" + tag,
                        Mathf.Abs(home.width - restart.width) <= 0.05f
                        && Mathf.Abs(home.height - restart.height) <= 0.05f
                        && Mathf.Abs(home.y - restart.y) <= 0.05f,
                        "home " + home.width.ToString("0.00") + "x" + home.height.ToString("0.00")
                        + " restart " + restart.width.ToString("0.00") + "x" + restart.height.ToString("0.00"));

                    bool phoneTap = tag == "820" || restart.width + 0.5f >= 44f * Mathf.Max(h / 852f, 1f);
                    Check("tile-at-least-44pt-" + tag, phoneTap && restart.width >= 44f - 0.05f,
                        "side " + restart.width.ToString("0.00"));

                    Check("restart-icon-inside-seat-" + tag,
                        CornerAnchor.IconFitsSeat(restartIcon, restart),
                        "icon " + restartIcon.x.ToString("0.00") + "," + restartIcon.y.ToString("0.00")
                        + " " + restartIcon.width.ToString("0.00") + "x" + restartIcon.height.ToString("0.00")
                        + " seat " + restart.x.ToString("0.00") + "," + restart.y.ToString("0.00")
                        + " " + restart.width.ToString("0.00") + "x" + restart.height.ToString("0.00"));

                    Check("home-icon-inside-seat-" + tag,
                        CornerAnchor.IconFitsSeat(homeIcon, home),
                        "icon " + homeIcon.width.ToString("0.00") + "x" + homeIcon.height.ToString("0.00"));

                    bool below = homeWord.yMin >= home.yMax + 2f - 0.05f
                        && restartWord.yMin >= restart.yMax + 2f - 0.05f
                        && !homeWord.Overlaps(home) && !restartWord.Overlaps(restart);
                    Check("labels-below-tiles-" + tag, below,
                        "homeWord y " + homeWord.yMin.ToString("0.00") + " tile " + home.yMax.ToString("0.00")
                        + " restartWord y " + restartWord.yMin.ToString("0.00") + " tile " + restart.yMax.ToString("0.00"));

                    float norm = (h - safe.yMax) / h;
                    float tall = CornerAnchor.TallFor(w, h);
                    float fy = WorldBuilder.FeederYFor(tall, norm, w, h);
                    bool clear = true;
                    string hit = "";
                    for (int count = 2; count <= 3 && clear; count++)
                        for (int slot = 0; slot < count; slot++)
                        {
                            float fx = FeederRow.X(slot, count);
                            var a = CornerAnchor.WorldToGui(w, h, fx - FeederRow.BulbHalf, fy + 1.34f);
                            var b = CornerAnchor.WorldToGui(w, h, fx + FeederRow.BulbHalf, fy - 1.47f);
                            var bulb = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                            if (bulb.Overlaps(homeWord) || bulb.Overlaps(restartWord)
                                || bulb.Overlaps(home) || bulb.Overlaps(restart))
                            {
                                clear = false;
                                hit = "feeder " + count + ":" + slot + " " + bulb;
                            }
                        }
                    Check("labels-clear-feeders-" + tag, clear, clear ? "clear" : hit);

                    var homeHit = CornerAnchor.CornerHit(home, w, h, "Home");
                    var restartHit = CornerAnchor.CornerHit(restart, w, h, "Restart");
                    Check("hit-covers-caption-" + tag,
                        homeHit.Contains(homeWord.center) && restartHit.Contains(restartWord.center)
                        && homeHit.Contains(home.center) && restartHit.Contains(restart.center),
                        "homeHit " + homeHit.height.ToString("0.00") + " restartHit " + restartHit.height.ToString("0.00"));
                }
            }
            finally
            {
                DeviceFit.TestWindow = prev;
            }

            Check("label-is-15pt-at-852", CornerAnchor.CornerLabelFontPx(852f) == 15, "px " + CornerAnchor.CornerLabelFontPx(852f));
            Check("label-is-46px-at-2622", CornerAnchor.CornerLabelFontPx(2622f) == 46, "px " + CornerAnchor.CornerLabelFontPx(2622f));

            Debug.Log("[corner-buttons] " + (fail == 0 ? "ALL OK " + pass : "FAILED " + fail + " passed " + pass));
        }
    }
}
#endif
