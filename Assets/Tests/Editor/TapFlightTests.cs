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
                // A tap on a bird's visible body picks that bird's row.
                Tap(90, mid - 1, 4);
                Tap(90, mid, 4);
                Tap(90, mid + 1, 4);
                Tap(width - 90, mid, 3);
                Tap(width - 90, mid + 1, 5);
                Tap(90, mid, 4, from: 1);
                Tap(90, Row(6), 6, from: 1); // empty destination

                Assert.IsTrue(board.Branches[13].Empty);
                Tap(width - 90, (Row(11) + Row(13)) / 2 + 1, 11);
                Tap(width - 90, Row(13), 13, from: 1);

                if (width == 360) Tap(90, 355, 4); // empty row 6 used to win
                if (width == 402)
                {
                    foreach (int y in new[] { 334, 340, 350, 353, 356, 362 })
                        Tap(90, y, 4); // these land on the row 4 bird body
                }
                if (width == 412)
                {
                    Tap(70, 382, 4);
                    Tap(310, 400, 7); // lands on the row 7 bird body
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

        [TestCase(360, 780)]
        [TestCase(402, 874)]
        [TestCase(412, 915)]
        [TestCase(820, 1180)]
        public void SelectedLiftStaysBelowTheNextRowAndInsideTheScreen(int width, int height)
        {
            const BindingFlags stat = BindingFlags.NonPublic | BindingFlags.Static;
            var window = typeof(PhoneArea);
            var fields = new[] { "EditorWindowOn", "EditorWindowW", "EditorWindowH", "EditorSafeTop", "EditorSafeBottom" };
            var saved = System.Array.ConvertAll(fields, name => window.GetField(name, stat).GetValue(null));
            var previousAspect = DeviceFit.TestWindow;
            var host = new GameObject("selection-lift-bounds");
            var target = new RenderTexture(width, height, 0);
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
                var appType = typeof(FlockFiveApp);
                const BindingFlags inst = BindingFlags.NonPublic | BindingFlags.Instance;
                appType.GetField("_board", inst).SetValue(app, board);
                appType.GetField("_splash", inst).SetValue(app, false);
                appType.GetField("_garden", inst).SetValue(app, garden);
                var select = appType.GetMethod("Select", inst);
                for (int i = 0; i < views.Length; i++)
                {
                    if (views[i] == null || board.Branches[i].Empty) continue;
                    select.Invoke(app, new object[] { i });
                    SettleBirds(views[i]);
                    var lifted = BirdBounds(views[i]);
                    Assert.IsTrue(lifted.HasValue, width + " branch " + i + " has no birds");
                    int above = i - 2;
                    if (above >= 0 && views[above] != null && !board.Branches[above].Empty)
                    {
                        if (width == 820)
                            AssertOverlapNoWorseThanRest(views[i], views[above], select, app, width, height, i, above);
                        else
                            AssertNoBirdOverlap(views[i], views[above], width, height, i, above);
                    }
                    AssertInsideScreen(cam, lifted.Value, width, height, i);
                    views[i].SetReady(false);
                }
            }
            finally
            {
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, saved[i]);
                DeviceFit.TestWindow = previousAspect;
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void ChangingOrClearingSelectionReturnsThePreviousBirdsToRest()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var host = new GameObject("selection-lift-rest");
            var target = new RenderTexture(402, 874, 0);
            try
            {
                var board = LevelData.Open(0);
                var garden = BuildDawnGarden(board, host.transform, target);
                var app = host.AddComponent<FlockFiveApp>();
                var type = typeof(FlockFiveApp);
                type.GetField("_board", flags).SetValue(app, board);
                type.GetField("_splash", flags).SetValue(app, false);
                type.GetField("_garden", flags).SetValue(app, garden);
                var select = type.GetMethod("Select", flags);
                var views = garden.Branches;
                // Right column: 1 gold above 3 purple.
                var rest = LocalBirds(views[1]);
                select.Invoke(app, new object[] { 1 });
                SettleBirds(views[1]);
                select.Invoke(app, new object[] { 3 });
                SettleBirds(views[1]);
                AssertRest(views[1], rest, "after selecting the lower row");
                select.Invoke(app, new object[] { 3 });
                views[3].SetReady(false);
                type.GetField("_sel", flags).SetValue(app, -1);
                AssertRest(views[3], LocalBirdsAtRest(views[3]), "after deselect");
                AssertRest(views[1], rest, "gold stays at rest after deselect");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        static void SettleBirds(BranchView view)
        {
            foreach (var bird in view.Birds)
            {
                if (bird == null || !bird.enabled) continue;
                var idle = bird.GetComponent<BirdIdle>();
                if (idle != null) idle.SettleShownLift();
            }
        }


        // Compare birds that share a seat column. A row's union box, and the
        // diagonal neighbor on a sloping branch, already overlap at rest because
        // the axis-aligned box is wider than the bird.

        // iPad rows already overlap at rest. The selected row may add only the
        // overlap caused by the capped 0.06 lift. Phone sizes keep the strict
        // no-overlap check.
        static void AssertOverlapNoWorseThanRest(BranchView selected, BranchView upper, System.Reflection.MethodInfo select, object app, int width, int height, int row, int above)
        {
            float selectedOverlap = SameSeatOverlapArea(selected, upper);
            var selectedPos = BirdWorldPositions(selected);
            var selectedScale = BirdScales(selected);
            selected.SetReady(false);
            SettleBirds(selected);
            float restOverlap = SameSeatOverlapArea(selected, upper);
            float liftedRestOverlap = SameSeatOverlapAreaShifted(selected, upper, BirdIdle.SelectionLiftClearance);
            var restPos = BirdWorldPositions(selected);
            var restScale = BirdScales(selected);
            select.Invoke(app, new object[] { row });
            SettleBirds(selected);
            float allowed = restOverlap + Mathf.Max(0f, liftedRestOverlap - restOverlap) + 0.0001f;
            Assert.LessOrEqual(selectedOverlap, allowed,
                width + "x" + height + " selected " + row + " overlap " + selectedOverlap
                + " exceeds resting overlap " + restOverlap + " plus the 0.06 lift allowance, limit " + allowed
                + " with row " + above);
            Assert.AreEqual(selectedPos.Length, restPos.Length, width + "x" + height + " row " + row + " bird count");
            for (int i = 0; i < selectedPos.Length; i++)
            {
                float rise = selectedPos[i].y - restPos[i].y;
                Assert.LessOrEqual(rise, BirdIdle.SelectionLiftClearance + 0.0001f,
                    width + "x" + height + " selected " + row + " bird " + i + " rise " + rise);
                Assert.Less((selectedScale[i] - restScale[i]).sqrMagnitude, 0.000001f,
                    width + "x" + height + " selected " + row + " bird " + i + " scale changed");
            }
        }

        static Vector3[] BirdWorldPositions(BranchView view)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var bird in view.Birds)
                if (bird != null && bird.enabled) list.Add(bird.transform.position);
            return list.ToArray();
        }

        static float SameSeatOverlapAreaShifted(BranchView selected, BranchView upper, float dy)
        {
            float area = 0f;
            foreach (var bird in selected.Birds)
            {
                if (bird == null || !bird.enabled || !bird.gameObject.activeInHierarchy) continue;
                var rest = OpaqueBirdBounds(bird);
                rest.center += new Vector3(0f, dy, 0f);
                foreach (var other in upper.Birds)
                {
                    if (other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
                    if (Mathf.Abs(bird.transform.position.x - other.transform.position.x) > 0.35f) continue;
                    var up = OpaqueBirdBounds(other);
                    float ox = Mathf.Min(rest.max.x, up.max.x) - Mathf.Max(rest.min.x, up.min.x);
                    float oy = Mathf.Min(rest.max.y, up.max.y) - Mathf.Max(rest.min.y, up.min.y);
                    if (ox > 0f && oy > 0f) area += ox * oy;
                }
            }
            return area;
        }

        static float SameSeatOverlapArea(BranchView selected, BranchView upper)
        {
            float area = 0f;
            foreach (var bird in selected.Birds)
            {
                if (bird == null || !bird.enabled || !bird.gameObject.activeInHierarchy) continue;
                var lifted = OpaqueBirdBounds(bird);
                foreach (var other in upper.Birds)
                {
                    if (other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
                    if (Mathf.Abs(bird.transform.position.x - other.transform.position.x) > 0.35f) continue;
                    var up = OpaqueBirdBounds(other);
                    float ox = Mathf.Min(lifted.max.x, up.max.x) - Mathf.Max(lifted.min.x, up.min.x);
                    float oy = Mathf.Min(lifted.max.y, up.max.y) - Mathf.Max(lifted.min.y, up.min.y);
                    if (ox > 0f && oy > 0f) area += ox * oy;
                }
            }
            return area;
        }

        static void AssertNoBirdOverlap(BranchView selected, BranchView upper, int width, int height, int row, int above)
        {
            foreach (var bird in selected.Birds)
            {
                if (bird == null || !bird.enabled || !bird.gameObject.activeInHierarchy) continue;
                var lifted = OpaqueBirdBounds(bird);
                foreach (var other in upper.Birds)
                {
                    if (other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
                    if (Mathf.Abs(bird.transform.position.x - other.transform.position.x) > 0.35f) continue;
                    var up = OpaqueBirdBounds(other);
                    Assert.IsFalse(lifted.Intersects(up),
                        width + "x" + height + " selected " + row + " overlaps row " + above
                        + " lifted=" + lifted + " upper=" + up);
                }
            }
        }

        static Bounds? BirdBounds(BranchView view)
        {
            Bounds? bounds = null;
            foreach (var bird in view.Birds)
            {
                if (bird == null || !bird.enabled || !bird.gameObject.activeInHierarchy) continue;
                var one = OpaqueBirdBounds(bird);
                if (bounds == null) bounds = one;
                else
                {
                    var b = bounds.Value;
                    b.Encapsulate(one);
                    bounds = b;
                }
            }
            return bounds;
        }

        // Visible pixels only. The sprite canvas has transparent padding that
        // already reaches past the screen and into the next row at rest.
        static Bounds OpaqueBirdBounds(SpriteRenderer bird)
        {
            var sprite = bird.sprite;
            if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
                return bird.bounds;
            var rect = sprite.rect;
            int x0 = Mathf.RoundToInt(rect.x);
            int y0 = Mathf.RoundToInt(rect.y);
            int w = Mathf.RoundToInt(rect.width);
            int h = Mathf.RoundToInt(rect.height);
            var pixels = sprite.texture.GetPixels32();
            int tw = sprite.texture.width;
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[(y0 + y) * tw + (x0 + x)].a <= 16) continue;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < minX) return bird.bounds;
            float ppu = sprite.pixelsPerUnit;
            var pivot = sprite.pivot;
            float lx0 = (minX - pivot.x) / ppu;
            float lx1 = (maxX + 1 - pivot.x) / ppu;
            float ly0 = (minY - pivot.y) / ppu;
            float ly1 = (maxY + 1 - pivot.y) / ppu;
            if (bird.flipX)
            {
                float a = -lx1;
                float b = -lx0;
                lx0 = a;
                lx1 = b;
            }
            var tr = bird.transform;
            var corners = new[]
            {
                tr.TransformPoint(new Vector3(lx0, ly0, 0f)),
                tr.TransformPoint(new Vector3(lx0, ly1, 0f)),
                tr.TransformPoint(new Vector3(lx1, ly0, 0f)),
                tr.TransformPoint(new Vector3(lx1, ly1, 0f)),
            };
            var bounds = new Bounds(corners[0], Vector3.zero);
            for (int i = 1; i < corners.Length; i++) bounds.Encapsulate(corners[i]);
            return bounds;
        }

        static void AssertInsideScreen(Camera cam, Bounds bounds, int width, int height, int branch)
        {
            var min = cam.WorldToScreenPoint(bounds.min);
            var max = cam.WorldToScreenPoint(bounds.max);
            float left = Mathf.Min(min.x, max.x);
            float right = Mathf.Max(min.x, max.x);
            float bottom = Mathf.Min(min.y, max.y);
            float top = Mathf.Max(min.y, max.y);
            Assert.GreaterOrEqual(left, -0.5f, width + "x" + height + " branch " + branch + " left " + left);
            Assert.LessOrEqual(right, width + 0.5f, width + "x" + height + " branch " + branch + " right " + right);
            Assert.GreaterOrEqual(bottom, -0.5f, width + "x" + height + " branch " + branch + " bottom " + bottom);
            Assert.LessOrEqual(top, height + 0.5f, width + "x" + height + " branch " + branch + " top " + top);
        }

        static Vector3[] LocalBirds(BranchView view)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var bird in view.Birds)
                if (bird != null && bird.enabled) list.Add(bird.transform.localPosition);
            return list.ToArray();
        }

        static Vector3[] LocalBirdsAtRest(BranchView view)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var bird in view.Birds)
            {
                if (bird == null || !bird.enabled) continue;
                var idle = bird.GetComponent<BirdIdle>();
                list.Add(idle != null ? idle.RestLocal : bird.transform.localPosition);
            }
            return list.ToArray();
        }

        static void AssertRest(BranchView view, Vector3[] rest, string why)
        {
            var now = LocalBirds(view);
            Assert.AreEqual(rest.Length, now.Length, why);
            for (int i = 0; i < rest.Length; i++)
                Assert.Less((now[i] - rest[i]).sqrMagnitude, 0.0001f, why + " bird " + i + " at " + now[i] + " rest " + rest[i]);
        }

        [TestCase(360, 780)]
        [TestCase(402, 874)]
        [TestCase(412, 915)]
        [TestCase(820, 1180)]
        public void TapOnVisibleBirdTopSelectsThatBirdsRow(int width, int height)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            const BindingFlags stat = BindingFlags.NonPublic | BindingFlags.Static;
            var window = typeof(PhoneArea);
            var fields = new[] { "EditorWindowOn", "EditorWindowW", "EditorWindowH", "EditorSafeTop", "EditorSafeBottom" };
            var saved = System.Array.ConvertAll(fields, name => window.GetField(name, stat).GetValue(null));
            var previousAspect = DeviceFit.TestWindow;
            var host = new GameObject("bird-top-hit");
            var target = new RenderTexture(width, height, 0);
            try
            {
                object[] values = { true, width, height, 59f, 34f };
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
                var hit = type.GetMethod("HitBranch", flags);
                for (int i = 0; i < views.Length; i++)
                {
                    if (views[i] == null || board.Branches[i].Empty) continue;
                    if (!TryBirdTop(views[i], cam, height, out float x, out float y)) continue;
                    Vector2 world = cam.ScreenToWorldPoint(new Vector3(x, height - y, 0f));
                    int got = (int)hit.Invoke(app, new object[] { world });
                    Assert.AreEqual(i, got, width + "x" + height + " bird top (" + x.ToString("F1") + ", " + y.ToString("F1") + ") row " + i);
                }
                if (width == 402)
                {
                    foreach (var point in new[] { new Vector2(350f, 348f), new Vector2(310f, 348.5f) })
                    {
                        Vector2 world = cam.ScreenToWorldPoint(new Vector3(point.x, height - point.y, 0f));
                        int got = (int)hit.Invoke(app, new object[] { world });
                        Assert.AreEqual(3, got, "402 (" + point.x + ", " + point.y + ") should select the purple row");
                    }
                }
            }
            finally
            {
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, saved[i]);
                DeviceFit.TestWindow = previousAspect;
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void SelectedRowGlowTurnsOnAndClearsOnDeselect()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var host = new GameObject("selection-glow");
            var target = new RenderTexture(402, 874, 0);
            try
            {
                var board = LevelData.Open(0);
                var garden = BuildDawnGarden(board, host.transform, target);
                var app = host.AddComponent<FlockFiveApp>();
                var type = typeof(FlockFiveApp);
                type.GetField("_board", flags).SetValue(app, board);
                type.GetField("_splash", flags).SetValue(app, false);
                type.GetField("_garden", flags).SetValue(app, garden);
                var select = type.GetMethod("Select", flags);
                var views = garden.Branches;
                select.Invoke(app, new object[] { 3 });
                Assert.IsTrue(RowGlowOn(views[3]), "selected purple row glow");
                Assert.IsFalse(RowGlowOn(views[1]), "gold row glow stays off");
                select.Invoke(app, new object[] { 1 });
                Assert.IsTrue(RowGlowOn(views[1]), "selected gold row glow");
                Assert.IsFalse(RowGlowOn(views[3]), "purple glow clears when selection moves");
                views[1].SetReady(false);
                type.GetField("_sel", flags).SetValue(app, -1);
                Assert.IsFalse(RowGlowOn(views[1]), "glow clears on deselect");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void SelectedBirdsKeepTheirScaleAt820()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            const BindingFlags stat = BindingFlags.NonPublic | BindingFlags.Static;
            var window = typeof(PhoneArea);
            var fields = new[] { "EditorWindowOn", "EditorWindowW", "EditorWindowH", "EditorSafeTop", "EditorSafeBottom" };
            var saved = System.Array.ConvertAll(fields, name => window.GetField(name, stat).GetValue(null));
            var previousAspect = DeviceFit.TestWindow;
            var host = new GameObject("selection-scale-820");
            var target = new RenderTexture(820, 1180, 0);
            try
            {
                object[] values = { true, 820, 1180, 0f, 0f };
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, values[i]);
                DeviceFit.TestWindow = 820f / 1180f;
                var board = LevelData.Open(0);
                var garden = BuildDawnGarden(board, host.transform, target);
                var app = host.AddComponent<FlockFiveApp>();
                var type = typeof(FlockFiveApp);
                type.GetField("_board", flags).SetValue(app, board);
                type.GetField("_splash", flags).SetValue(app, false);
                type.GetField("_garden", flags).SetValue(app, garden);
                var select = type.GetMethod("Select", flags);
                var views = garden.Branches;
                for (int i = 0; i < views.Length; i++)
                {
                    if (views[i] == null || board.Branches[i].Empty) continue;
                    var before = BirdScales(views[i]);
                    select.Invoke(app, new object[] { i });
                    var after = BirdScales(views[i]);
                    Assert.AreEqual(before.Length, after.Length);
                    for (int b = 0; b < before.Length; b++)
                        Assert.Less((after[b] - before[b]).sqrMagnitude, 0.000001f, "820 selected row " + i + " bird " + b + " scale changed");
                    views[i].SetReady(false);
                }
            }
            finally
            {
                for (int i = 0; i < fields.Length; i++) window.GetField(fields[i], stat).SetValue(null, saved[i]);
                DeviceFit.TestWindow = previousAspect;
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        static bool RowGlowOn(BranchView view)
        {
            return view != null && view.BranchGlowActive;
        }

        static Vector3[] BirdScales(BranchView view)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var bird in view.Birds)
                if (bird != null && bird.enabled) list.Add(bird.transform.localScale);
            return list.ToArray();
        }

        static bool TryBirdTop(BranchView view, Camera cam, int height, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            SpriteRenderer best = null;
            float bestTop = float.NegativeInfinity;
            foreach (var bird in view.Birds)
            {
                if (bird == null || !bird.enabled) continue;
                var bounds = OpaqueBirdBounds(bird);
                if (bounds.max.y > bestTop) { bestTop = bounds.max.y; best = bird; }
            }
            if (best == null) return false;
            var top = OpaqueBirdBounds(best);
            var screen = cam.WorldToScreenPoint(new Vector3(top.center.x, top.max.y - 0.04f, 0f));
            x = screen.x;
            y = height - screen.y;
            return true;
        }
    }
}
#endif
