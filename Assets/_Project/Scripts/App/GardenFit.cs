using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FlockFive
{
    public static class GardenFit
    {
        public struct Spot
        {
            public int Index;
            public int Column; // 0 left, 1 right
            public int Row;
            public Vector3 Pos;
            public Vector3 Scale;
        }

        // Length stays 1 so perch gaps and the gap to center never change
        // when a limb is gone. Only the row pitch is recomputed.
        public static readonly Vector3 LimbScale = Vector3.one;

        // Long enough that a row, or a short stack, reads as a slide.
        const float SettleSeconds = 0.62f;
        // One hitch cannot swallow the whole ease (two RowGap steps in a frame).
        public const float EaseStepCap = 1f / 30f;

        public static float EaseDelta(float dt)
        {
            if (dt < 0f) dt = 0f;
            return dt > EaseStepCap ? EaseStepCap : dt;
        }
        const float GapTol = 0.16f;

        static int _fitSerial;
        static bool _busy;
        static readonly List<Spot> _snapSpots = new List<Spot>(16);
        static readonly List<int> _packLeft = new List<int>(8);
        static readonly List<int> _packRight = new List<int>(8);

        public static bool Busy => _busy;

        // A stopped tween must not leave the snap guard stuck.
        public static void ClearBusy()
        {
            _fitSerial++;
            _busy = false;
        }

        public static IEnumerator Tween(WorldBuilder.Garden garden, Board board, bool instant)
        {
            return Settle(garden, board, instant);
        }

        // One settle for every caller, including a gap noticed mid-play.
        // X stays on the column bezel. Only Y eases. A falling limb is left to BreakAway.
        static IEnumerator Settle(WorldBuilder.Garden garden, Board board, bool instant)
        {
            // A play settle already owns this gap. Wait it out. A newer serial
            // (ClearBusy, or an instant fit) owns the pose, so do not start another ease.
            if (!instant && _busy)
            {
#if UNITY_EDITOR
                // Edit mode never ticks the coroutine UpdateBody started, so Busy
                // stays set and a pumped move yields null here until the cap.
                // Take the pose. The abandoned ease exits when its serial changes.
                if (!Application.isPlaying)
                    ClearBusy();
                else
#endif
                {
                    int waitFor = _fitSerial;
                    while (_busy && _fitSerial == waitFor)
                        yield return null;
                    if (_fitSerial != waitFor)
                        yield break;
                }
            }

            int run = ++_fitSerial;
            _busy = true;
            try
            {
                if (garden.Branches == null || board == null) yield break;
                var spots = new List<Spot>(board.Branches.Count);
                Collect(board, garden.Cam, spots);
                var views = new List<BranchView>(spots.Count);
                var fromPos = new List<Vector3>(spots.Count);
                var fromS = new List<Vector3>(spots.Count);
                var toPos = new List<Vector3>(spots.Count);
                for (int i = 0; i < spots.Count; i++)
                {
                    int bi = spots[i].Index;
                    if ((uint)bi >= (uint)garden.Branches.Length) continue;
                    var v = garden.Branches[bi];
                    if (v == null || v.Breaking) continue;
                    views.Add(v);
                    fromPos.Add(v.Planted);
                    fromS.Add(v.transform.localScale);
                    toPos.Add(spots[i].Pos);
                }

                int n = views.Count;
                if (n <= 0) yield break;
                if (instant)
                {
                    for (int i = 0; i < n; i++)
                        views[i].Fit(toPos[i], LimbScale);
                    yield break;
                }
                if (!NeedsEase(views, fromPos, toPos)) yield break;

                float u = 0f;
                while (u < 1f)
                {
                    if (run != _fitSerial) yield break;
                    float dt = Time.deltaTime;
#if UNITY_EDITOR
                    // An EditMode pump has no player loop, so delta stays 0 and the ease never lands.
                    if (!Application.isPlaying && dt <= 0f) dt = 0.25f;
#endif
                    u += EaseDelta(dt) / SettleSeconds;
                    if (u > 1f) u = 1f;
                    float k = Mathf.SmoothStep(0f, 1f, u);
                    for (int i = 0; i < n; i++)
                        ApplyEase(views[i], fromPos[i], fromS[i], toPos[i], k);
                    yield return null;
                }
                if (run != _fitSerial) yield break;
                for (int i = 0; i < n; i++)
                {
                    if (views[i] == null || views[i].Breaking) continue;
                    var end = toPos[i];
                    end.x = fromPos[i].x;
                    var endS = LimbScale;
                    endS.x = fromS[i].x;
                    views[i].Fit(end, endS);
                }
            }
            finally
            {
                if (run == _fitSerial) _busy = false;
            }
        }

        static bool NeedsEase(List<BranchView> views, List<Vector3> fromPos, List<Vector3> toPos)
        {
            const float eps = 0.0008f;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (v == null || v.Breaking) continue;
                if (Mathf.Abs(fromPos[i].y - toPos[i].y) > eps) return true;
                if (Mathf.Abs(fromPos[i].x - toPos[i].x) > eps) return true;
                var s = v.transform.localScale;
                if (Mathf.Abs(s.x - LimbScale.x) > eps || Mathf.Abs(s.y - LimbScale.y) > eps)
                    return true;
            }
            return false;
        }

        // Outer X and width stay. Only the vertical slide eases, so a column
        // cannot jump sideways or change width on the first sample.
        static void ApplyEase(BranchView view, Vector3 fromPos, Vector3 fromS, Vector3 toPos, float k)
        {
            if (view == null || view.Breaking) return;
            var p = new Vector3(fromPos.x, Mathf.Lerp(fromPos.y, toPos.y, k), fromPos.z);
            var s = new Vector3(fromS.x, Mathf.Lerp(fromS.y, LimbScale.y, k), fromS.z);
            view.Fit(p, s);
        }

        // Packed Y is the source of truth. Wind moves the transform, not Planted.
        // True when a survivor (or its bonus sign) sits off the packed Y.
        // The caller starts one Tween(..., false). Fitting here would park the
        // column before that ease could see a delta.
        public static bool SnapIfGapped(WorldBuilder.Garden garden, Board board)
        {
            if (_busy || board == null || garden.Branches == null) return false;
            Collect(board, garden.Cam, _snapSpots);
            for (int i = 0; i < _snapSpots.Count; i++)
            {
                var view = SpotView(garden, _snapSpots[i].Index);
                if (view == null || view.Breaking) continue;
                if (Mathf.Abs(view.Planted.y - _snapSpots[i].Pos.y) > GapTol)
                    return true;
            }
            return false;
        }

        static BranchView SpotView(WorldBuilder.Garden garden, int index)
        {
            if (garden.Branches == null || (uint)index >= (uint)garden.Branches.Length) return null;
            return garden.Branches[index];
        }

        public static void Collect(Board board, Camera cam, List<Spot> into)
        {
            if (into == null) return;
            into.Clear();
            if (board == null) return;
            var left = _packLeft;
            var right = _packRight;
            left.Clear();
            right.Clear();
            int plain = 0;
            for (int i = 0; i < board.Branches.Count; i++)
            {
                var st = board.Branches[i];
                if (st == null || st.IsBonus) continue;
                if (!st.Broken)
                {
                    if ((plain & 1) == 1) right.Add(i);
                    else left.Add(i);
                }
                plain++;
            }
            // Bonus limbs are the last row of their own column, then the same
            // pitch as every other limb. A clear packs that column from the top,
            // so the sign rises with the limbs under the gap. Ordinal keeps the
            // side when the other gift is gone, so it cannot slide across.
            int giftOrd = 0;
            for (int i = 0; i < board.Branches.Count; i++)
            {
                var st = board.Branches[i];
                if (st == null || !st.IsBonus) continue;
                if (!st.Broken)
                {
                    if ((giftOrd & 1) == 1) right.Add(i);
                    else left.Add(i);
                }
                giftOrd++;
            }

            // Before any vertical fit. Pitch and count must not revise this.
            float x = WorldBuilder.ColumnX();

            float y0 = WorldBuilder.RowY0;
            FitRows(PortraitLock.TallFactor(), Mathf.Max(left.Count, right.Count),
                WorldBuilder.FeederShelf(), HudFloor(cam), ref y0, out float gap);

            for (int i = 0; i < left.Count; i++)
                into.Add(new Spot { Index = left[i], Column = 0, Row = i, Pos = new Vector3(-x, y0 - i * gap, 0f), Scale = LimbScale });
            for (int i = 0; i < right.Count; i++)
                into.Add(new Spot { Index = right[i], Column = 1, Row = i, Pos = new Vector3(x, y0 - i * gap, 0f), Scale = LimbScale });
        }

        // On tall phones the island can bring the tray down to the first crown.
        // Preserve the original shelf fit on the 9:16 pillar.
        static float RowCeiling(float tall, float shelf)
            => shelf - (tall > 1.01f ? CornerAnchor.BirdAbovePivot(false) : 1.30f);

        // After the authored drop limit, the tray can still push the packed
        // board down. Include that step in the coach and HUD projections.
        internal static float TopRowFor(float w, float h, float safeTopNorm)
        {
            float tall = CornerAnchor.TallFor(w, h);
            float y = WorldBuilder.RowY0For(tall, w, h, safeTopNorm);
            float fy = WorldBuilder.FeederYFor(tall, safeTopNorm, w, h);
            return Mathf.Min(y, RowCeiling(tall, WorldBuilder.FeederShelfFor(fy)));
        }

        // The HUD also projects a full board before any branch views exist.
        internal static void FitRows(float tall, int rows, float shelf, float floor,
            ref float y0, out float gap)
        {
            gap = WorldBuilder.RowGapFor(tall);
            float yCap = RowCeiling(tall, shelf);
            y0 = Mathf.Min(y0, yCap);
            if (rows > 1)
            {
                float bottom = y0 - (rows - 1) * gap;
                if (bottom < floor)
                {
                    float span = yCap - floor;
                    if (span > 0f && (rows - 1) * gap > span)
                        gap = Mathf.Max(1.12f, span / (rows - 1));
                    float lifted = floor + (rows - 1) * gap;
                    y0 = lifted < yCap ? lifted : yCap;
                }
            }
        }

        internal const float HudFraction = 0.175f;

        public static float HudFloor(Camera cam)
            => HudFloor(cam, PhoneArea.W, PhoneArea.H, PhoneArea.Safe);

        internal static float HudFloor(Camera cam, float w, float h, Rect safe)
        {
            float camY = cam != null ? cam.transform.position.y : WorldBuilder.CamRestY;
            float half = cam != null ? cam.orthographicSize : WorldBuilder.CamOrtho;
            float bottom = camY - half;
            float tall = CornerAnchor.TallFor(w, h);
            float letter = (tall - 1f) / (2f * tall);
            float overlap = Mathf.Max(0f, HudFraction - letter);
            float inset = overlap * tall * (half * 2f);
            float floor = bottom + inset;
            // The fixed lesson seat is cached per window. Its top can reach
            // above the nominal band when the home indicator pushes it up.
            if (w > 2f && h > 2f && CornerAnchor.TallPhone(w, h))
            {
                CornerAnchor.Garden(w, h, safe, out float scale, out _, out _, out _, out var hive);
                float caption = FlockFiveApp.GardenFixedSeatY(w, h, safe, scale, 0f);
                float limit = Mathf.Min(h - safe.yMin, Mathf.Min(hive.yMin, caption));
                floor = Mathf.Max(floor, CornerAnchor.GuiYToWorld(w, h, limit));
            }
            return floor + 0.70f;
        }

        public static bool RowsPacked(List<Spot> spots, int column)
        {
            int n = 0;
            var seen = new bool[32];
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].Column != column) continue;
                if (spots[i].Row < 0 || spots[i].Row >= seen.Length) return false;
                if (seen[spots[i].Row]) return false;
                seen[spots[i].Row] = true;
                n++;
            }
            for (int r = 0; r < n; r++)
                if (!seen[r]) return false;
            return true;
        }
    }
}
