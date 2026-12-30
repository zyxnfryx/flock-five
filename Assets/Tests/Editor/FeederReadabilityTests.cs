#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FlockFive.Editor
{
    public class FeederReadabilityTests
    {
        const string Scripts = "Assets/_Project/Scripts/";
        const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;

        static WorldBuilder.Garden SleepingGarden(GameObject root, out FlockFiveApp app)
        {
            var board = LevelData.Open(0);
            Assert.IsTrue(board.TryMove(4, 6, out _));
            Assert.IsTrue(board.TryMove(4, 3, out _));
            Assert.IsTrue(board.IsSleeping(3));
            var garden = new WorldBuilder.Garden {
                Cam = new GameObject("Camera").AddComponent<Camera>(),
                Branches = new BranchView[board.Branches.Count]
            };
            garden.Cam.transform.SetParent(root.transform);
            garden.Cam.orthographic = true;
            garden.Cam.orthographicSize = WorldBuilder.CamOrtho;
            garden.Cam.aspect = WorldBuilder.PortraitAspect;
            garden.Cam.transform.position = new Vector3(0, WorldBuilder.CamRestY, -10);
            var spots = new List<GardenFit.Spot>();
            GardenFit.Collect(board, garden.Cam, spots);
            foreach (var spot in spots)
            {
                int i = spot.Index;
                if (board.Branches[i].IsBonus) continue;
                var row = WorldBuilder.MakePlain(i, spot.Column == 1, root.transform);
                row.Fit(spot.Pos, spot.Scale);
                row.Sync(board.Branches[i], board.IsSleeping(i));
                garden.Branches[i] = row;
            }
            app = root.AddComponent<FlockFiveApp>();
            typeof(FlockFiveApp).GetField("_board", Instance).SetValue(app, board);
            typeof(FlockFiveApp).GetField("_garden", Instance).SetValue(app, garden);
            return garden;
        }

        [TestCase(-1)]
        [TestCase(0)]
        public void GardenOneSleepingTapReplaysWithoutStealingNeighborHits(int selected)
        {
            var root = new GameObject("Garden 1");
            int previous = LevelData.Index;
            try
            {
                var rows = SleepingGarden(root, out var app).Branches;
                var selection = typeof(FlockFiveApp).GetField("_sel", Instance);
                selection.SetValue(app, selected);
                var hit = typeof(FlockFiveApp).GetMethod("HitBranch", Instance);
                Vector2 BirdAt(int i) => rows[i].Birds[0].transform.position;
                foreach (int i in new[] { 1, 5, 3 })
                    Assert.AreEqual(i, hit.Invoke(app, new object[] { BirdAt(i) }), "branch " + i);
                var row = rows[3];
                row.ClearFeederWait();
                typeof(FlockFiveApp).GetMethod("HandleTap", Instance).Invoke(app, new object[] { BirdAt(3) });
                Assert.AreEqual(selected, selection.GetValue(app));
                float now = AdPause.Unscaled;
                Assert.AreEqual("No purple feeder yet. Fill a feeder.", row.WaitReason);
                Assert.AreEqual(1f, row.WaitAlpha(now));
                Assert.Greater(row.WaitAlpha(now + 1.60f), 0f);
                Assert.AreEqual(0f, row.WaitAlpha(now + 1.70f));
            }
            finally { Object.DestroyImmediate(root); LevelData.Open(previous); }
        }

        [Test]
        public void GardenOneWaitClearsNeighboringBirds()
        {
            var root = new GameObject("Garden 1 label");
            int previous = LevelData.Index;
            try
            {
                var garden = SleepingGarden(root, out var app);
                var cam = garden.Cam;
                cam.pixelRect = new Rect(0, 0, 360, 640);
                var blocks = new List<Rect>();
                typeof(FlockFiveApp).GetMethod("AddFeederWaitObstacles", Instance)?.Invoke(app, new object[] { blocks });
                var field = new Rect(6, PhoneArea.H - 560, 348, 510);
                var seat = cam.WorldToScreenPoint(garden.Branches[3].SeatWorld(2));
                var anchor = new Vector2(seat.x, PhoneArea.H - seat.y + 5);
                var style = FlockFiveApp.CoachCaptionStyle();
                style.fontSize = 13;
                var ink = style.CalcSize(new GUIContent("No purple feeder yet. Fill a feeder."));
                var box = FlockFiveApp.FeederWaitRect(anchor, ink, 1, field, blocks);
                Assert.Greater(box.width, ink.x);
                foreach (var row in garden.Branches)
                {
                    if (row == null) continue;
                    foreach (var bird in row.Birds)
                    {
                        if (!bird.enabled) continue;
                        var lo = cam.WorldToScreenPoint(bird.bounds.min);
                        var hi = cam.WorldToScreenPoint(bird.bounds.max);
                        var bounds = Rect.MinMaxRect(lo.x, PhoneArea.H - hi.y, hi.x, PhoneArea.H - lo.y);
                        Assert.IsFalse(box.Overlaps(bounds), $"branch {row.Index} {bounds}, label {box}");
                    }
                }
            }
            finally { Object.DestroyImmediate(root); LevelData.Open(previous); }
        }

        [Test]
        public void FifthBirdWaitsOnTheBranchUntilItsColorIsLive()
        {
            var board = new Board();
            board.Live[0] = BirdColor.Gold;
            board.Live[1] = BirdColor.Ruby;
            board.Queue.Add(BirdColor.Peach);
            var from = new BranchState();
            var to = new BranchState();
            board.Branches.Add(from);
            board.Branches.Add(to);
            from.Birds.Add(new Bird(BirdColor.Peach));
            for (int i = 1; i < BranchState.Cap; i++) to.Birds.Add(new Bird(BirdColor.Peach));
            Assert.IsTrue(board.TryMove(0, 1, out int moved));
            Assert.AreEqual(1, moved);
            Assert.IsTrue(board.IsSleeping(1));
            Assert.IsFalse(board.CanPick(1));
            Assert.AreEqual(-1, board.FindCollect());
            Assert.AreEqual(5, to.Count);
            board.ScoreFeeder(0);
            Assert.IsFalse(board.IsSleeping(1));
            Assert.AreEqual(1, board.FindCollect());
        }

        [Test]
        public void EveryBirdColorHasAPlayerFacingName()
        {
            var internalNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
                { "ruby", "violet", "peach" };
            foreach (BirdColor color in System.Enum.GetValues(typeof(BirdColor)))
            {
                string name = BranchView.ColorDisplayName(color);
                Assert.IsFalse(string.IsNullOrWhiteSpace(name), color.ToString());
                Assert.IsFalse(internalNames.Contains(name), name);
            }
            Assert.AreEqual("red", BranchView.ColorDisplayName(BirdColor.Ruby));
            Assert.AreEqual("gold", BranchView.ColorDisplayName(BirdColor.Gold));
            Assert.AreEqual("teal", BranchView.ColorDisplayName(BirdColor.Teal));
            Assert.AreEqual("purple", BranchView.ColorDisplayName(BirdColor.Violet));
            Assert.AreEqual("orange", BranchView.ColorDisplayName(BirdColor.Peach));
        }

        [Test]
        public void NapAndReplayGiveAShortReasonWithoutTakingPause()
        {
            var go = new GameObject("Waiting row");
            try
            {
                var row = go.AddComponent<BranchView>();
                bool paused = GamePause.Paused, tutor = GamePause.TutorHold;
                float scale = Time.timeScale;
                for (int i = 0; i < 2; i++)
                {
                    row.ShowFeederWait(BirdColor.Peach);
                    float now = AdPause.Unscaled;
                    Assert.AreEqual("No orange feeder yet. Fill a feeder.", row.WaitReason);
                    Assert.AreEqual(1f, row.WaitAlpha(now));
                    Assert.AreEqual(1f, row.WaitAlpha(now + 1f));
                    Assert.AreEqual(0f, row.WaitAlpha(now + 1.95f));
                    row.ClearFeederWait();
                    Assert.AreEqual(0f, row.WaitAlpha(now));
                }
                row.ShowFeederWait(null);
                Assert.AreEqual("Feeder busy", row.WaitReason);
                Assert.AreEqual(0f, row.WaitAlpha(AdPause.Unscaled + 1.95f));
                Assert.AreEqual(paused, GamePause.Paused);
                Assert.AreEqual(tutor, GamePause.TutorHold);
                Assert.AreEqual(scale, Time.timeScale);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SleepEdgesBothTapPathsAndTheWakingSlotAreWired()
        {
            string row = File.ReadAllText(Scripts + "View/BranchView.cs");
            string app = File.ReadAllText(Scripts + "App/FlockFiveApp.cs");
            int edge = row.IndexOf("if (sleeping && !_sleeping)");
            Assert.That(edge, Is.GreaterThanOrEqualTo(0));
            StringAssert.Contains("ShowFeederWait(state.Birds[0].Color)", row.Substring(edge, 200));
            const string tap = "if (_board.IsSleeping(hit)) ReplayNapReason(hit);";
            Assert.That(app.IndexOf(tap), Is.GreaterThanOrEqualTo(0));
            Assert.That(app.LastIndexOf(tap), Is.GreaterThan(app.IndexOf(tap)));
            StringAssert.Contains("ShowFeederWait(_board.Branches[hit].Birds[0].Color)", app);
            StringAssert.Contains("DrawFeederWaits();", app);
            StringAssert.Contains("_garden.Feeders[slot].BusyForFlock", app);
            StringAssert.Contains("HawkView.Live.BlockingSlot == slot", app);
            StringAssert.Contains("SparrowView.Live.BlockingSlot == slot", app);
            StringAssert.Contains("yield return WakeRow(_wakeBranch, feeder, gen)", app);
            string wake = app.Substring(app.IndexOf("IEnumerator WakeRow("), 950);
            StringAssert.Contains("feeder.PulseMatch(color)", wake);
            StringAssert.Contains("idle.WakeAlert()", wake);
        }

        static float Hue(Color color)
        {
            Color.RGBToHSV(color, out float h, out _, out _);
            return h * 360f;
        }

        // Sample the actual sheets before platform compression. A feeder's
        // wooden tray and brass hardware should not count as liquid.
        static float PaintHue(string name, bool glass)
        {
            var tex = new Texture2D(2, 2);
            try
            {
                string path = "Assets/_Project/Art/Resources/Sprites/" + name + ".png";
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)));
                var pixels = tex.GetPixels32();
                if (!name.Contains("ruby"))
                    SpriteImport.GradeWarmPaint(pixels, tex.width, tex.height, glass, name.Contains("gold"));
                var hues = new List<float>();
                for (int y = 0; y < tex.height; y += 8)
                {
                    if (glass && (y < tex.height * 0.34f || y > tex.height * 0.61f)) continue;
                    for (int x = 0; x < tex.width; x += 8)
                    {
                        var p = pixels[y * tex.width + x];
                        if (p.a > 192 && p.r > 80 && p.r - p.b > 55)
                            hues.Add(Mathf.DeltaAngle(0f, Hue(p)));
                    }
                }
                Assert.That(hues.Count, Is.GreaterThan(100), name);
                hues.Sort();
                return hues[hues.Count / 2];
            }
            finally { Object.DestroyImmediate(tex); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WarmPaintAndRingsHaveSeparateHues(bool glass)
        {
            string prefix = glass ? "feeder_" : "bird_";
            float peach = PaintHue(prefix + (glass ? "peach" : "peach_f"), glass);
            Assert.That(PaintHue(prefix + "gold", glass) - peach, Is.GreaterThan(20f));
            Assert.That(peach - PaintHue(prefix + "ruby", glass), Is.GreaterThan(14f));
            float rim = Hue(FeederView.RingColor(BirdColor.Peach));
            foreach (var other in new[] { BirdColor.Gold, BirdColor.Ruby })
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(rim, Hue(FeederView.RingColor(other)))), Is.GreaterThan(20f));
        }

        [Test]
        public void LiveRingTravelsWithJarPulsesOnlyOnMatchAndHidesWhenEmpty()
        {
            var go = new GameObject("Live feeder");
            try
            {
                var feeder = go.AddComponent<FeederView>();
                feeder.Art = go.AddComponent<SpriteRenderer>();
                feeder.Art.sortingOrder = FeederView.BaseOrder;
                var inks = new HashSet<Color32>();
                foreach (BirdColor color in System.Enum.GetValues(typeof(BirdColor)))
                {
                    feeder.Show(color, false);
                    var ring = go.transform.Find("FeederRing").GetComponent<SpriteRenderer>();
                    Assert.IsTrue(ring.enabled);
                    Assert.IsNotNull(ring.sprite);
                    Assert.AreSame(go.transform, ring.transform.parent);
                    Assert.AreEqual((Color32)FeederView.RingColor(color), (Color32)ring.color);
                    Assert.IsTrue(inks.Add(ring.color));
                    feeder.PulseMatch(color == BirdColor.Teal ? BirdColor.Ruby : BirdColor.Teal);
                    feeder.Step(0.25f, 0f);
                    Assert.AreEqual(Vector3.one, ring.transform.localScale);
                    feeder.PulseMatch(color);
                    feeder.Step(0.25f, 0f);
                    Assert.Greater(ring.transform.localScale.x, 1.2f);
                    feeder.Step(0.3f, 0f);
                    Assert.AreEqual(Vector3.one, ring.transform.localScale);
                    feeder.Show(null, false);
                    Assert.IsFalse(ring.enabled);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(360, 780)]
        [TestCase(402, 874)]
        [TestCase(412, 915)]
        [TestCase(820, 1180)]
        public void LabelsFitAndClearCornersCaptionGloveAndEachOther(int width, int height)
        {
            PhoneArea.PlayPixels(width, height, out int w, out int h);
            var safe = new Rect(0, 34, w, h - 59 - 34);
            CornerAnchor.Garden(w, h, safe, out float s, out _, out _, out var restart, out var hive);
            var home = CornerAnchor.TopBarHome(restart, w, safe, h);
            var left = CornerAnchor.CornerHit(home, w, h, "Home");
            var right = CornerAnchor.CornerHit(restart, w, h, "Restart");
            var field = FlockFiveApp.FeederWaitField(h, safe, s, left, right);
            var style = FlockFiveApp.CoachCaptionStyle();
            style.fontSize = Mathf.RoundToInt(13f * s);
            foreach (string line in new[] { "No orange feeder yet", "No purple feeder yet", "Feeder busy", "No purple feeder yet. Fill a feeder." })
            {
                var blocks = new List<Rect> { hive, new Rect(0, h - 150 * s, w, 110 * s),
                    new Rect(w * 0.2f, h * 0.4f, w * 0.6f, h * 0.2f) };
                var ink = style.CalcSize(new GUIContent(line));
                foreach (var at in new[] { Vector2.zero, new Vector2(w, h), new Vector2(w / 2f, h / 2f) })
                {
                    var box = FlockFiveApp.FeederWaitRect(at, ink, s, field, blocks);
                    Assert.Greater(box.width, ink.x);
                    Assert.Greater(box.height, ink.y);
                    Assert.GreaterOrEqual(box.xMin, 0f);
                    Assert.LessOrEqual(box.xMax, w);
                    Assert.GreaterOrEqual(box.yMin, 59f);
                    Assert.LessOrEqual(box.yMax, h - 34);
                    Assert.IsFalse(box.Overlaps(left) || box.Overlaps(right));
                    foreach (var block in blocks) Assert.IsFalse(box.Overlaps(block));
                    blocks.Add(box);
                }
            }
        }
    }
}
#endif
