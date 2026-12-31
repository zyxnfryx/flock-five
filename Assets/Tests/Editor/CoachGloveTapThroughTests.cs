#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // Garden 1 coach glove: a short tap must pick up the cued branch even when release arrives before the queued down, and an echo down must not drop the latch.
    public static class CoachGloveTapThroughTests
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static;

        static object Get(object o, string n)
        {
            var t = o as Type ?? o.GetType();
            var f = t.GetField(n, F);
            if (f != null) return f.GetValue(o is Type ? null : o);
            var p = t.GetProperty(n, F);
            return p.GetValue(o is Type ? null : o);
        }

        static void Set(object o, string n, object v)
        {
            var t = o as Type ?? o.GetType();
            var f = t.GetField(n, F);
            if (f != null) { f.SetValue(o is Type ? null : o, v); return; }
            t.GetProperty(n, F).SetValue(o is Type ? null : o, v);
        }

        static object Call(object o, string n, params object[] args)
        {
            var t = o as Type ?? o.GetType();
            var ms = t.GetMethods(F);
            foreach (var m in ms)
                if (m.Name == n && m.GetParameters().Length == args.Length) return m.Invoke(o is Type ? null : o, args);
            throw new Exception("no method " + n);
        }

        static BranchView Limb(GameObject go, int index, Vector3 pos)
        {
            go.transform.position = pos;
            var v = go.AddComponent<BranchView>();
            for (int s = 0; s < BranchState.Cap; s++)
            {
                var seat = new GameObject("seat");
                seat.transform.SetParent(go.transform, false);
                seat.transform.localPosition = new Vector3(0f, 0.35f * s, 0f);
                v.Seats[s] = seat.transform;
            }
            return v;
        }

        public static void Run()
        {
            var sizes = new[] { new Vector2Int(412, 915), new Vector2Int(412, 915), new Vector2Int(402, 874), new Vector2Int(360, 780), new Vector2Int(820, 1180) };
            foreach (var sz in sizes)
            {
                try { One(sz.x, sz.y); }
                catch (Exception ex)
                {
                    var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                    _fails++; Debug.Log("[coach-glove-tapthrough] FAIL " + sz.x + "x" + sz.y + " THREW " + inner.GetType().Name + ": " + inner.Message + " | " + inner.StackTrace);
                }
            }
            Debug.Log("[coach-glove-tapthrough] failures=" + _fails);

        }

        static void One(int w, int h)
        {
            Set(typeof(PhoneArea), "EditorWindowOn", true);
            Set(typeof(PhoneArea), "EditorWindowW", w);
            Set(typeof(PhoneArea), "EditorWindowH", h);
            Set(typeof(PhoneArea), "EditorSafeTop", 59f);
            Set(typeof(PhoneArea), "EditorSafeBottom", 34f);
            DeviceFit.TestWindow = (float)w / h;
            var go = new GameObject("palm-app");
            var rootGo = new GameObject("palm-root");
            var app = go.AddComponent<FlockFiveApp>();
            var t = typeof(FlockFiveApp);
            var board = LevelData.Open(0);
            bool ok = FlockFiveApp.Level1First(board, i => false, i => false, out int from, out int to);
            var target = new RenderTexture(w, h, 0);
            var cameraObject = new GameObject("garden-camera");
            cameraObject.transform.SetParent(rootGo.transform, false);
            var cam = cameraObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = WorldBuilder.CamOrtho;
            cam.transform.position = new Vector3(0, WorldBuilder.CamRestY, -10);
            cam.targetTexture = target;
            cam.aspect = DeviceFit.PlayAspect();
            float hh = target.width / cam.aspect / target.height;
            cam.rect = new Rect(0, (1f - hh) / 2, 1f, hh);
            var spots = new System.Collections.Generic.List<GardenFit.Spot>();
            GardenFit.Collect(board, cam, spots);
            var views = new BranchView[board.Branches.Count];
            foreach (var spot in spots)
            {
                int i = spot.Index;
                var state = board.Branches[i];
                var v = views[i] = state.IsBonus ? WorldBuilder.MakeGift(i, spot.Column == 1, rootGo.transform)
                    : WorldBuilder.MakePlain(i, spot.Column == 1, rootGo.transform);
                v.transform.position = spot.Pos;
                v.Sync(state, board.IsSleeping(i));
            }
            var garden = new WorldBuilder.Garden { Root = rootGo.transform, Cam = cam, Branches = views, Feeders = new FeederView[0] };
            Set(app, "_board", board);
            Set(app, "_garden", garden);
            Set(app, "_splash", false);
            Set(app, "_coach", true);
            Set(app, "_coachMoves", 0);
            Set(app, "_sel", -1);
            Set(t, "_resumeInputUntil", float.NegativeInfinity);
            // Let the coach pose its glove.
            for (int i = 0; i < 90; i++)
            {
                try { Call(app, "UpdateBody"); } catch (Exception) { }
                try { Call(app, "CoachAdvance"); } catch (Exception) { }
                try { Call(app, "CoachPlace"); } catch (Exception guiEx) { if (i == 3) { var gi = guiEx.InnerException ?? guiEx; Debug.Log("[palm] gui " + gi.GetType().Name + ": " + gi.Message + " | " + gi.StackTrace); } }
            }
            Set(app, "_gloveDip", 1f); Set(app, "_glovePhase", 0.45f); try { Call(app, "CoachPlace"); } catch (Exception) { }
            bool cueForce = (bool)Get(app, "_cueForce");
            bool gloveVis = (bool)Get(app, "_gloveVis");
            bool cueHand = (bool)Get(app, "_cueHand");
            int cueBranch = (int)Get(app, "_cueBranch");
            var live = (Rect)Call(app, "OnScreenGlove");
            object hit = Get(app, "_gloveTapHit");
            bool rectOn = (bool)Get(app, "_gloveTapRectOn");
            int tapFrame = (int)Get(app, "_gloveTapFrame");
            Debug.Log("[palm] " + w + "x" + h + " level1=" + ok + " from=" + from + " cueForce=" + cueForce + " gloveVis=" + gloveVis
                + " cueHand=" + cueHand + " cueBranch=" + cueBranch + " glove=" + live + " tapHit=" + (hit != null) + " rectOn=" + rectOn
                + " tapFrame=" + tapFrame + " frame=" + Time.frameCount + " PhoneArea=" + PhoneArea.W + "x" + PhoneArea.H
                + " paused=" + GamePause.Paused + " ruleTip=" + Get(app, "_ruleTip"));

            // Palm: reported point relative to reported rect, scaled into this glove rect.
            var palm = new Vector2(live.x + live.width * (123f - 88f) / 72f, live.y + live.height * (366f - 303f) / 64f);
            if (w == 412) Probe(app, t, w, h, "reported-palm", new Vector2(123f, 366f), from);
            if (w == 412) Probe(app, t, w, h, "reported-birds", new Vector2(70f, 300f), from);
            var sb = new System.Text.StringBuilder(); for (int bi = 0; bi < views.Length; bi++) { if (views[bi] == null) continue; var spb = cam.WorldToScreenPoint(views[bi].transform.position); sb.Append(bi + ":" + spb.x.ToString("0") + "," + (PhoneArea.H - spb.y).ToString("0") + " "); } Debug.Log("[palm] " + w + "x" + h + " tipBirds=" + FlockFiveApp.FirstGardenTipBirds(PhoneArea.W, PhoneArea.H) + " branches " + sb + " shown=" + Get(app, "_gloveShown") + " live=" + Call(app, "LiveGloveRect") + " body=" + Get(app, "_gloveBody") + " bodyFrame=" + Get(app, "_gloveBodyFrame") + " ang=" + Get(app, "_gloveShownAng") + " mirror=" + Get(app, "_gloveMirror") + " dip=" + Get(app, "_gloveDip") + " phase=" + Get(app, "_glovePhase") + " dip=" + Get(app, "_gloveDip") + " dt=" + Time.deltaTime + " camRect=" + cam.rect + " aspect=" + cam.aspect);
            Probe(app, t, w, h, "palm", palm, from);
            Probe(app, t, w, h, "center", live.center, from);
            // Branch birds: project the cued branch.
            var bw = views[Mathf.Max(0, cueBranch)].transform.position;
            var bs = cam.WorldToScreenPoint(bw);
            Probe(app, t, w, h, "branch", new Vector2(bs.x, PhoneArea.H - bs.y), from);
                        Set(app, "_sel", from);
            Set(app, "_coachMoves", 1);
            for (int k = 0; k < 8; k++) { try { Call(app, "CoachAdvance"); } catch (Exception) { } try { Call(app, "CoachPlace"); } catch (Exception) { } }
            Set(app, "_gloveDip", 1f);
            try { Call(app, "CoachPlace"); } catch (Exception) { }
            var live2 = (Rect)Call(app, "OnScreenGlove");
            Debug.Log("[palm] " + w + "x" + h + " PLACE cueBranch=" + Get(app, "_cueBranch") + " sel=" + Get(app, "_sel") + " glove=" + live2 + " force=" + Get(app, "_cueForce") + " vis=" + Get(app, "_gloveVis"));
            var palm2 = new Vector2(live2.x + live2.width * 0.5f, live2.yMax - 2f);
            Probe(app, t, w, h, "place-palm", palm2, from);
            Probe(app, t, w, h, "place-center", live2.center, from);
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rootGo);
            Set(typeof(PhoneArea), "EditorWindowOn", false);
            Set(typeof(PhoneArea), "EditorSafeTop", 0f);
            Set(typeof(PhoneArea), "EditorSafeBottom", 0f);
        }


        static int _fails;
        static int _tw, _th, _from;
        static void Expect(string name, bool ok, string detail)
        {
            if (!ok) _fails++;
            Debug.Log("[coach-glove-tapthrough] " + (ok ? "PASS " : "FAIL ") + name + " " + detail);
        }

        static void Probe(FlockFiveApp app, Type t, int w, int h, string tag, Vector2 gui, int from)
        {
            if (tag == "palm" || tag == "reported-palm") { var gl = (Rect)Call(app, "OnScreenGlove"); gui = new Vector2(gl.x + gl.width * (123f - 88f) / 72f, gl.y + gl.height * (366f - 303f) / 64f); } else if (tag == "center") { gui = ((Rect)Call(app, "OnScreenGlove")).center; }
            gui = new Vector2(gui.x + PhoneArea.OffX, gui.y);
            _tw = w; _th = h; _from = from;
            Debug.Log("[order] TAG " + tag + " dip=" + Get(app, "_gloveDip") + " phase=" + Get(app, "_glovePhase"));
            RunOrder(app, tag + " down-then-up", gui, false);
            RunOrder(app, tag + " up-before-update-down", gui, true);
            ResetTap(app);
            Inject(app, true, false, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            string gdown = Exit();
            bool glatch = (bool)Get(app, "_glovePressLatched");
            Inject(app, false, true, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            Debug.Log("[order] " + tag + " gui-down-only downExit=" + gdown + " latched=" + glatch + " upExit=" + Exit() + " sel=" + Get(app, "_sel"));
            ResetTap(app);
            Inject(app, true, false, 4, gui);
            Safe(app, "UpdateBody");
            bool latched2 = (bool)Get(app, "_glovePressLatched");
            string dexit = Exit();
            Call(app, "DropGlovePress"); try { Set(app, "_gloveEarlyRelease", false); } catch (Exception) { } Set(app, "_gloveDip", 1f); Set(app, "_sel", -1); Set(app, "_coachMoves", 0); try { Call(app, "CoachAdvance"); Call(app, "CoachPlace"); } catch (Exception) { } Set(app, "_gloveDip", 1f); try { Call(app, "CoachPlace"); } catch (Exception) { }
            Inject(app, false, true, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            Debug.Log("[order] " + tag + " drop-latch downExit=" + dexit + " latched=" + latched2 + " upExit=" + Exit() + " sel=" + Get(app, "_sel"));
            FlockFiveApp.EditorPointerInject = default;
            ResetTap(app);
            Inject(app, true, false, 4, gui);
            Safe(app, "UpdateBody");
            string hd = Exit();
            bool hl = (bool)Get(app, "_glovePressLatched");
            FlockFiveApp.EditorPointerInject = default;
            for (int i = 0; i < 24; i++)
            {
                Safe(app, "UpdateBody");
                Safe(app, "CoachAdvance");
                Safe(app, "CoachPlace");
            }
            bool hl2 = (bool)Get(app, "_glovePressLatched");
            var g2 = (Rect)Call(app, "OnScreenGlove");
            Inject(app, false, true, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            Debug.Log("[order] " + tag + " hold-animate downExit=" + hd + " latchedDown=" + hl + " latchedBeforeUp=" + hl2 + " upExit=" + Exit() + " sel=" + Get(app, "_sel") + " gloveBeforeUp=" + g2 + " dip=" + Get(app, "_gloveDip") + " inside=" + g2.Contains(gui));
            FlockFiveApp.EditorPointerInject = default;

            FlockFiveApp.EditorPointerInject = default;
            ResetTap(app);
            Inject(app, true, false, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            string gd = Exit();
            bool gl1 = (bool)Get(app, "_glovePressLatched");
            FlockFiveApp.EditorPointerInject = default;
            for (int i = 0; i < 8; i++) { Safe(app, "UpdateBody"); Safe(app, "CoachAdvance"); Safe(app, "CoachPlace"); }
            var gm = (Rect)Call(app, "OnScreenGlove");
            Inject(app, true, false, 4, gui);
            Safe(app, "UpdateBody");
            string ud = Exit();
            bool gl2 = (bool)Get(app, "_glovePressLatched");
            Inject(app, false, true, PlayPointer.MouseId, gui);
            Safe(app, "TakeGuiPointer");
            Debug.Log("[order] " + tag + " gui-down-then-update guiDown=" + gd + " latchedGui=" + gl1 + " updateDown=" + ud + " latchedAfterUpdate=" + gl2 + " upExit=" + Exit() + " sel=" + Get(app, "_sel") + " gloveMid=" + gm + " insideMid=" + gm.Contains(gui) + " dip=" + Get(app, "_gloveDip"));
            if (tag == "center") { var gnow = (Rect)Call(app, "OnScreenGlove"); if (gnow.x < 160f || w != 412) Expect(w + "x" + h + " " + tag + " gui-down-then-echo-down", (int)Get(app, "_sel") == from, "sel=" + Get(app, "_sel") + " from=" + from + " guiDown=" + gd + " updateDown=" + ud + " up=" + Exit()); }
            FlockFiveApp.EditorPointerInject = default;

        }

        static string Exit()
        {
            return FlockFiveApp.EditorGloveTraceNow.Exit;
        }

        static void Safe(object app, string n)
        {
            try { Call(app, n); } catch (Exception) { }
        }

        static void Inject(object app, bool down, bool up, int id, Vector2 gui)
        {
            FlockFiveApp.EditorPointerInject = new FlockFiveApp.EditorPointer { On = true, Down = down, Up = up, Id = id, Window = gui };
        }

        static void ResetTap(FlockFiveApp app)
        {
            Set(app, "_sel", -1);
            Set(app, "_nextTap", 0f);
            Set(app, "_lessonGuardUntil", float.NegativeInfinity);
            Set(app, "_coachAteFrame", -1);
            Call(app, "DropGlovePress"); try { Set(app, "_gloveEarlyRelease", false); } catch (Exception) { } Set(app, "_gloveDip", 1f); Set(app, "_sel", -1); Set(app, "_coachMoves", 0); try { Call(app, "CoachAdvance"); Call(app, "CoachPlace"); } catch (Exception) { } Set(app, "_gloveDip", 1f); try { Call(app, "CoachPlace"); } catch (Exception) { }
            Set(app, "_gloveEchoFrame", -1);
            Set(app, "_gloveEchoId", int.MinValue);
            Set(app, "_gloveTookFrame", -1);
            FlockFiveApp.EditorPointerInject = default;
        }

        static void RunOrder(FlockFiveApp app, string name, Vector2 gui, bool upFirst)
        {
            ResetTap(app);
            string a = "", b = "", c = "";
            bool latched = false;
            int selAfterUp = -9;
            if (!upFirst)
            {
                Inject(app, true, false, 4, gui);
                Safe(app, "UpdateBody");
                a = Exit();
                latched = (bool)Get(app, "_glovePressLatched");
                Inject(app, true, false, PlayPointer.MouseId, gui);
                Safe(app, "TakeGuiPointer");
                b = Exit();
                Inject(app, false, true, PlayPointer.MouseId, gui);
                Safe(app, "TakeGuiPointer");
                c = Exit();
            }
            else
            {
                Inject(app, false, true, PlayPointer.MouseId, gui);
                Safe(app, "TakeGuiPointer");
                a = Exit();
                selAfterUp = (int)Get(app, "_sel");
                Inject(app, true, false, 4, gui);
                Safe(app, "UpdateBody");
                b = Exit();
                latched = (bool)Get(app, "_glovePressLatched");
                Inject(app, true, false, PlayPointer.MouseId, gui);
                Safe(app, "TakeGuiPointer");
                c = Exit();
            }
            int sel = (int)Get(app, "_sel");
            if (name.Contains("center") && !name.Contains("place")) { var gg = (Rect)Call(app, "OnScreenGlove"); if (!(_tw == 412 && gg.x > 160f)) Expect(_tw + "x" + _th + " " + name, sel == _from, "sel=" + sel + " from=" + _from + " first=" + a + " second=" + b + " third=" + c); }
            Debug.Log("[order] " + name + " gui=" + gui.ToString("0") + " first=" + a + " second=" + b + " third=" + c + " latched=" + latched + " selAfterEarlyUp=" + selAfterUp + " sel=" + sel + " glove=" + Call(app, "OnScreenGlove"));
            FlockFiveApp.EditorPointerInject = default;
        }
    }
}
#endif
