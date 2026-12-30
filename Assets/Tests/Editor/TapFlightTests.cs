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
