#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace FlockFive.Editor
{
    public class TapFlightTests
    {
        // Editor updates ignore action state changes. Let InputSystem.Update() dispatch
        // player events while these tests drive the real GardenPressInput bindings.
        sealed class PlayerUpdates : System.IDisposable
        {
            readonly object _manager = typeof(InputSystem)
                .GetField("s_Manager", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            readonly PropertyInfo _setting;
            readonly bool _previous;

            public PlayerUpdates()
            {
                _setting = _manager.GetType().GetProperty("runPlayerUpdatesInEditMode");
                _previous = (bool)_setting.GetValue(_manager);
                _setting.SetValue(_manager, true);
            }

            public void Dispose() => _setting.SetValue(_manager, _previous);
        }

        [Test]
        public void DownAndUpInOneUpdateKeepOneGardenPressAtTheDownPosition()
        {
            using var updates = new PlayerUpdates();
            var screen = InputSystem.AddDevice<Touchscreen>();
            Mouse mouse = null;
            try
            {
                mouse = InputSystem.AddDevice<Mouse>();
                using var presses = new GardenPressInput();
                var down = new Vector2(130, 250);
                var up = new Vector2(180, 330);
                void Touch(int id, Phase phase, Vector2 at) =>
                    InputSystem.QueueStateEvent(screen, new TouchState { touchId = id, phase = phase, position = at });

                // Synthesized mouse first, followed by the real touch in the same input update.
                InputSystem.QueueStateEvent(mouse, new MouseState { position = up }.WithButton(MouseButton.Left));
                Touch(4, Phase.Began, down);
                Touch(4, Phase.Ended, up);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = up });
                InputSystem.Update();
                Assert.IsTrue(presses.TryTake(out var position, out int finger));
                Assert.AreEqual(4, finger);
                Assert.AreEqual(down, position);
                Assert.IsFalse(presses.TryTake(out _, out _));
                presses.EndFrame();

                // Two independent presses must survive even in one slow frame.
                Touch(5, Phase.Began, down);
                Touch(5, Phase.Ended, down);
                Touch(6, Phase.Began, up);
                Touch(6, Phase.Ended, up);
                InputSystem.Update();
                Assert.IsTrue(presses.TryTake(out position, out _));
                Assert.AreEqual(down, position);
                Assert.IsTrue(presses.TryTake(out position, out _));
                Assert.AreEqual(up, position);
                Assert.IsFalse(presses.TryTake(out _, out _));
                presses.EndFrame();

                Touch(7, Phase.Began, down);
                Touch(7, Phase.Canceled, down);
                InputSystem.Update();
                Assert.IsFalse(presses.TryTake(out _, out _));
            }
            finally
            {
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(screen);
            }
        }

        [Test]
        public void MouseClickKeepsDownPointAndBlockedPressExpires()
        {
            using var updates = new PlayerUpdates();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                using var presses = new GardenPressInput();
                var down = new Vector2(75, 325);
                void Click()
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = down }.WithButton(MouseButton.Left));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.zero });
                    InputSystem.Update();
                }
                Click();
                Assert.IsTrue(presses.TryTake(out var position, out int id));
                Assert.AreEqual(PlayPointer.MouseId, id);
                Assert.AreEqual(down, position);
                Assert.IsFalse(presses.TryTake(out _, out _));
                presses.EndFrame();
                Click();
                presses.EndFrame(); // Update returned early under a modal.
                Assert.IsFalse(presses.TryTake(out _, out _));
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [Test]
        public void CloserSeatBeatsNeighborBirdAndSendingKeepsEmptyTargets()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var host = new GameObject("branch-distance");
            try
            {
                var app = host.AddComponent<FlockFiveApp>();
                var board = new Board();
                var views = new BranchView[2];
                for (int i = 0; i < views.Length; i++)
                {
                    var limb = new GameObject("limb");
                    limb.transform.SetParent(host.transform);
                    limb.transform.position = Vector3.up * (i * 1.2f);
                    var view = views[i] = limb.AddComponent<BranchView>();
                    view.Index = i;
                    board.Branches.Add(new BranchState());
                }
                var bird = new GameObject("perched");
                bird.transform.SetParent(views[0].transform);
                bird.transform.localPosition = Vector3.up * BranchView.RestLift;
                views[0].Birds[0] = bird.AddComponent<SpriteRenderer>();
                board.Branches[0].Birds.Add(new Bird(BirdColor.Gold));
                var type = typeof(FlockFiveApp);
                type.GetField("_board", flags).SetValue(app, board);
                type.GetField("_garden", flags).SetValue(app, new WorldBuilder.Garden { Branches = views });
                var hit = type.GetMethod("HitBranch", flags);
                int Pick(float y) => (int)hit.Invoke(app, new object[] { Vector2.up * y });

                Assert.AreEqual(0, Pick(0.70f));
                Assert.AreEqual(1, Pick(1.05f)); // lower bird is also within 1.05
                Assert.AreEqual(1, Pick(1.2f + 2.7f));
                Assert.AreEqual(-1, Pick(1.2f + 3f));
                type.GetField("_sel", flags).SetValue(app, 0);
                Assert.AreEqual(0, Pick(0.59f));
                Assert.AreEqual(1, Pick(0.61f));
                Assert.AreEqual(1, Pick(1.2f + 3.7f));
                Assert.AreEqual(-1, Pick(1.2f + 3.9f));
                board.Branches[1].AdLocked = true;
                Assert.AreEqual(-1, Pick(1.2f + 3.7f));
            }
            finally { Object.DestroyImmediate(host); }
        }

        static WorldBuilder.Garden BuildDawnGarden(Board board, Transform root, RenderTexture target)
        {
            // Match PortraitLock's centered phone viewport. A target prevents the
            // batch editor's smaller Game view from clipping the pixel rect.
            var cameraObject = new GameObject("garden-camera");
            cameraObject.transform.SetParent(root, false);
            var cam = cameraObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = WorldBuilder.CamOrtho;
            cam.transform.position = new Vector3(0, WorldBuilder.CamRestY, -10);
            cam.targetTexture = target;
            cam.aspect = DeviceFit.PlayAspect();
            float h = target.width / cam.aspect / target.height;
            cam.rect = new Rect(0, (1f - h) / 2, 1f, h);

            var spots = new System.Collections.Generic.List<GardenFit.Spot>();
            GardenFit.Collect(board, cam, spots);
            var views = new BranchView[board.Branches.Count];
            foreach (var spot in spots)
            {
                int i = spot.Index;
                var state = board.Branches[i];
                var v = views[i] = state.IsBonus ? WorldBuilder.MakeGift(i, spot.Column == 1, root)
                    : WorldBuilder.MakePlain(i, spot.Column == 1, root);
                v.transform.position = spot.Pos; // fixed layout, no frame-dependent wind
                v.Sync(state, board.IsSleeping(i));
            }
            var feeders = new FeederView[board.Live.Length];
            var makeFeeder = typeof(WorldBuilder).GetMethod("MakeFeeder", BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < feeders.Length; i++)
            {
                var p = new Vector3(FeederRow.X(i, feeders.Length), WorldBuilder.FeederY, 0);
                feeders[i] = (FeederView)makeFeeder.Invoke(null, new object[] { i, p, root });
            }
            return new WorldBuilder.Garden { Root = root, Cam = cam, Branches = views, Feeders = feeders };
        }

        [TestCase(360, 780)]
        [TestCase(402, 874)]
        [TestCase(412, 915)]
        public void GardenOnePressSelectsNearestRowInItsColumn(int width, int height)
        {
            using var updates = new PlayerUpdates();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            const BindingFlags stat = BindingFlags.NonPublic | BindingFlags.Static;
            var window = typeof(PhoneArea);
            var fields = new[] { "EditorWindowOn", "EditorWindowW", "EditorWindowH", "EditorSafeTop", "EditorSafeBottom" };
            var saved = System.Array.ConvertAll(fields, name => window.GetField(name, stat).GetValue(null));
            var pointer = (PlayPointer.Live, PlayPointer.At, PlayPointer.Id, PlayPointer.Down, PlayPointer.Up);
            var previousAspect = DeviceFit.TestWindow;
            var previousTrace = FlockFiveApp.EditorGloveTraceNow;
            // Selecting a branch can lazily create the audio host for its chirp.
            var soundType = typeof(Sfx).Assembly.GetType("FlockFive.SfxHost");
            var soundHost = Object.FindFirstObjectByType(soundType, FindObjectsInactive.Include);
            var prior = (LevelData.Index, LevelData.Current);
            var host = new GameObject("garden-one-input");
            var target = new RenderTexture(width, height, 0);
            var screen = InputSystem.AddDevice<Touchscreen>();
            try
            {
                object[] values = { true, width, height, 0f, 0f };
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, values[i]);
                DeviceFit.TestWindow = (float)width / height;
                var board = LevelData.Open(0);
                var garden = BuildDawnGarden(board, host.transform, target);
                var cam = garden.Cam;
                var views = garden.Branches;
                var app = host.AddComponent<FlockFiveApp>();
                var type = typeof(FlockFiveApp);
                type.GetField("_board", flags).SetValue(app, board);
                type.GetField("_splash", flags).SetValue(app, false);
                type.GetField("_garden", flags).SetValue(app, garden);
                var selection = type.GetField("_sel", flags);
                var hit = type.GetMethod("HitBranch", flags);
                var down = type.GetMethod("GardenDown", flags);
                using var presses = new GardenPressInput();
                int finger = 0;
                float Row(int i) => height - cam.WorldToScreenPoint(views[i].transform.position).y;

                void Tap(float x, float y, int expected, int from = -1)
                {
                    selection.SetValue(app, from);
                    var at = new Vector2(x, height - y);
                    finger++;
                    void Touch(Phase phase) => InputSystem.QueueStateEvent(screen,
                        new TouchState { touchId = finger, phase = phase, position = at });
                    Touch(Phase.Began);
                    Touch(Phase.Ended);
                    InputSystem.Update();
                    Assert.IsTrue(presses.TryTake(out var position, out int id));
                    presses.EndFrame();
                    PlayPointer.CaptureScreenBottom(position, true, false, id);
                    Vector2 world = cam.ScreenToWorldPoint(PlayPointer.PlayBottom);
                    string point = $"{width}x{height} ({x}, {y})";
                    Assert.AreEqual(expected, hit.Invoke(app, new object[] { world }), point);
                    if (expected < 0 || from >= 0) return;
                    down.Invoke(app, new object[] { PlayPointer.PlayBottom, id });
                    Assert.AreEqual(expected, selection.GetValue(app), point + " " + FlockFiveApp.EditorGloveTraceNow.Exit);
                    views[expected].SetReady(false);
                }

                float mid = (Row(2) + Row(4)) / 2;
                Tap(90, mid - 1, 2);
                Tap(90, mid, 2);
                Tap(90, mid + 1, 4);
                Tap(width - 90, mid, 3);
                Tap(width - 90, mid + 1, 5);
                Tap(90, mid, 2, from: 1);
                Tap(90, Row(6), 6, from: 1); // empty destination

                Assert.IsTrue(board.Branches[13].Empty);
                Tap(width - 90, (Row(11) + Row(13)) / 2 + 1, 11);
                Tap(width - 90, Row(13), 13, from: 1);

                if (width == 360) Tap(90, 355, 4); // empty row 6 used to win
                if (width == 402)
                {
                    foreach (int y in new[] { 334, 340, 350, 353, 356, 362 })
                        Tap(90, y, y < mid ? 2 : 4);
                }
                if (width == 412)
                {
                    Tap(70, 382, 4);
                    Tap(310, 400, 5);
                }
                var wood = BranchHit.WoodRect(views[5].transform.position, true, false);
                foreach (float x in new[] { wood.xMin, wood.xMax })
                    Tap(cam.WorldToScreenPoint(new Vector3(x, 0)).x, Row(5), 5);

                // Open a gap wider than twice the picking radius. The right
                // column has a closer pad near the inner tip but cannot win.
                foreach (int i in new[] { 2, 4, 6 }) board.Branches[i].Broken = true;
                Tap(width / 2f - 20, (Row(0) + Row(8)) / 2, 0);
                foreach (var spot in views)
                    if (!spot.FromRight) board.Branches[spot.Index].Broken = true;
                Tap(width / 2f - 20, mid, -1); // no left target, even within reach of a right pad
                Tap(width - 90, 20, -1);
                Tap(width - 90, 20, -1, from: 1);
            }
            finally
            {
                InputSystem.RemoveDevice(screen);
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
                if (soundHost == null && Object.FindFirstObjectByType(soundType) is Component created)
                    Object.DestroyImmediate(created.gameObject);
                DeviceFit.TestWindow = previousAspect;
                FlockFiveApp.EditorGloveTraceNow = previousTrace;
                (PlayPointer.Live, PlayPointer.At, PlayPointer.Id, PlayPointer.Down, PlayPointer.Up) = pointer;
                typeof(LevelData).GetProperty("Index").SetValue(null, prior.Index);
                typeof(LevelData).GetProperty("Current").SetValue(null, prior.Current);
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, saved[i]);
            }
        }

        [TestCase(0.20f)]
        [TestCase(0.40f)]
        [TestCase(0.50f)]
        public void SlowFramesHaveAnAirbornePoseAndBoundedLanding(float frame)
        {
            float step = GardenFlight.Step(Mathf.Min(frame, 1f / 3f), frame, false);
            Assert.AreEqual(frame, step);
            void CheckFlight(float duration, float delay)
            {
                float t = -delay;
                bool airborne = false;
                for (float wall = frame; wall <= 1.001f && t < duration; wall += frame)
                {
                    t = GardenFlight.Advance(t, step, duration);
                    airborne |= t > 0f && t < duration;
                    Assert.AreEqual(t, GardenFlight.Advance(t, GardenFlight.Step(step, 5f, true), duration));
                }
                Assert.IsTrue(airborne);
                Assert.AreEqual(duration, t);
            }
            CheckFlight(GardenFlight.Hop, 0f);
            for (int k = 0; k < BranchState.Cap; k++)
                CheckFlight(GardenFlight.Collect, k * GardenFlight.Stagger);
            float hitch = GardenFlight.Advance(0.016f, 0.6f, GardenFlight.Hop);
            Assert.AreEqual(GardenFlight.Hop * 0.5f, hitch);
            Assert.AreEqual(0.2f, GardenFlight.Step(0f, 0.2f, false));
            Assert.AreEqual(0.3f, GardenFlight.Step(0.3f, 0.2f, false));
        }

        [Test]
        public void GardenInputAndMotionKeepOwnershipAndInterruptionGuards()
        {
            string app = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/App/FlockFiveApp.cs"));
            int sample = app.IndexOf("while (_gardenPress.TryTake(");
            int down = app.IndexOf("void GardenDown(");
            Assert.That(app.IndexOf("GardenDown(PlayPointer.PlayBottom, id);", sample), Is.InRange(sample, down));
            int handle = app.IndexOf("HandleTap(world);", down);
            Assert.That(app.IndexOf("_nextTap = 0f;", down), Is.InRange(down, handle));
            Assert.That(app.IndexOf("GardenHudAct(screen)", down), Is.InRange(down, handle));
            Assert.That(app.IndexOf("HitHud(screen)", down), Is.InRange(down, handle));
            int tap = app.IndexOf("void HandleTap(");
            int branch = app.IndexOf("HitBranch(world)", tap);
            Assert.That(app.IndexOf("HitGiftSign(world)", tap), Is.InRange(tap, branch));
            Assert.That(app.IndexOf("HitFeeder(world)", tap), Is.InRange(tap, branch));
            StringAssert.Contains("finally { _gardenPress?.EndFrame(); }", app);
            StringAssert.Contains("GamePause.Paused || GamePause.TutorHold || AdPause.Active", app);
            StringAssert.Contains("using (core as System.IDisposable)", app);
            StringAssert.Contains("finally { if (ticket != 0) _turnGate.End(ticket); }", app);
            int move = app.IndexOf("IEnumerator DoMoveCore(");
            int unwind = app.IndexOf("finally", move);
            int unlock = app.IndexOf("Unlock(from);", unwind);
            Assert.That(app.IndexOf("if (gen == _motionGen)", unwind), Is.InRange(unwind, unlock));
            Assert.Greater(app.IndexOf("Unlock(to);", unwind), unlock);
            int retire = app.IndexOf("void RetireGardenMotion()");
            int splash = app.IndexOf("void ShowSplash()", retire);
            foreach (var guard in new[] { "_motionGen++;", "_locked.Clear();", "_turnGate.Reset();" })
                Assert.That(app.IndexOf(guard, retire), Is.InRange(retire, splash));
            var gate = new OstrichTurnGate();
            int stale = gate.TryBeginMove();
            Assert.AreEqual(0, gate.TryBeginMove());
            gate.Reset();
            int current = gate.TryBeginMove();
            gate.End(stale);
            Assert.IsTrue(gate.Busy);
            Assert.IsFalse(gate.TryBeginTurn(current, true));
            Assert.IsTrue(gate.TryBeginTurn(current, false));
            Assert.IsFalse(gate.TryBeginTurn(current, false));
        }
    }
}
#endif
