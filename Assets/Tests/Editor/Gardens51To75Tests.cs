#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FlockFive.Editor
{
    // Gardens 51-75: solvability without the ad branch, bird/feeder counts,
    // unique openings, branch shape, and a 14-55 move band.
    static class Gardens51To75Tests
    {
        const int NodeCap = 250000;
        const int MoveLo = 14;
        const int MoveHi = 55;

        public static void Run()
        {
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[gardens51-75] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }

            Check("ladder-count-75", LevelData.Count == 75, "count " + LevelData.Count);

            bool kept = true;
            string keptWhy = "gardens 1-50 stay numbered 1-50";
            for (int n = 1; n <= 50; n++)
            {
                var lv = LevelData.Peek(n - 1);
                if (lv == null || lv.Number != n) { kept = false; keptWhy = "slot " + n; break; }
            }
            Check("gardens-1-50-order", kept, keptWhy);

            var keys = new Dictionary<string, int>();
            for (int i = 0; i < 50 && i < LevelData.Count; i++)
                keys[GardenSolve.Key(LevelData.Open(i))] = i + 1;

            int minMoves = int.MaxValue, maxMoves = 0, sumMoves = 0;
            string lost = null, shape = null, birds = null, feed = null, dup = null, band = null, degener = null;
            int pinch = 0, leaves = 0, breeze = 0;

            for (int n = 51; n <= 75; n++)
            {
                int idx = n - 1;
                var lv = LevelData.Peek(idx);
                var b = LevelData.Open(idx);
                var again = LevelData.Open(idx);
                string key = GardenSolve.Key(b);
                if (lv == null || lv.Number != n || lv.Id != "garden-" + n || lv.Title != "Garden " + n)
                    shape = shape ?? ("L" + n + " id");
                if (LevelData.DisplayNumber != n)
                    shape = shape ?? ("L" + n + " display " + LevelData.DisplayNumber);
                if (GardenSolve.Key(again) != key)
                    shape = shape ?? ("L" + n + " restart key changed");

                GardenSolve.Drain(b);
                if (b.Won || b.RemainingBirds <= 0 || (!b.HasHop() && b.FindCollect() < 0))
                    degener = degener ?? ("L" + n + " degenerate opening");

                int limbs = 0, gifts = 0, leafN = 0;
                for (int i = 0; i < b.Branches.Count; i++)
                {
                    var br = b.Branches[i];
                    if (br.AdLocked) gifts++;
                    else limbs++;
                    if (br.TipLocked) leafN++;
                }
                if (limbs != 14 || gifts != 2)
                    shape = shape ?? ("L" + n + " limbs " + limbs + " gifts " + gifts);
                if (!LevelData.LeafLockedLimbsAreFull(b))
                    shape = shape ?? ("L" + n + " partial leaf");
                if (b.Live == null || b.Live.Length < 1 || b.Live.Length > 3)
                    shape = shape ?? ("L" + n + " feeders");
                if (leafN > 0) leaves++;
                if (b.BreezeOnCollect) breeze++;
                bool pinched = false;
                if (b.Live != null)
                    for (int f = 0; f < b.Live.Length; f++)
                        if (!b.Live[f].HasValue) pinched = true;
                if (pinched) pinch++;

                var kit = BoardValidator.CheckKitSets(b);
                if (!kit.Ok) birds = birds ?? ("L" + n + " " + kit.Message);
                var counts = BoardValidator.Counts(b);
                var visits = new int[Palette.Max];
                if (b.Live != null)
                    for (int f = 0; f < b.Live.Length; f++)
                        if (b.Live[f].HasValue) visits[(int)b.Live[f].Value]++;
                for (int q = 0; q < b.Queue.Count; q++) visits[(int)b.Queue[q]]++;
                for (int c = 0; c < Palette.Max; c++)
                {
                    if (counts[c] % BranchState.Cap != 0)
                        birds = birds ?? ("L" + n + " " + (BirdColor)c + " count " + counts[c]);
                    if (visits[c] != counts[c] / BranchState.Cap)
                        feed = feed ?? ("L" + n + " " + (BirdColor)c + " visits " + visits[c] + " sets " + (counts[c] / BranchState.Cap));
                }

                if (keys.ContainsKey(key))
                    dup = dup ?? ("L" + n + " matches garden " + keys[key]);
                else keys[key] = n;

                var bare = GardenSolve.Search(LevelData.Open(idx), NodeCap);
                if (bare.Outlook != GardenSolve.Outlook.Winnable)
                    lost = lost ?? ("L" + n + " " + bare.Outlook + " without gift");
                var giftBoard = LevelData.Open(idx);
                for (int i = 0; i < giftBoard.Branches.Count; i++) giftBoard.Branches[i].AdLocked = false;
                var gift = GardenSolve.Search(giftBoard, NodeCap);
                if (gift.Outlook != GardenSolve.Outlook.Winnable)
                    lost = lost ?? ("L" + n + " " + gift.Outlook + " with gift");

                int moves = ShortPath(LevelData.Open(idx), MoveHi + 15);
                if (moves < MoveLo || moves > MoveHi)
                    band = band ?? ("L" + n + " moves " + moves);
                if (moves > 0)
                {
                    if (moves < minMoves) minMoves = moves;
                    if (moves > maxMoves) maxMoves = moves;
                    sumMoves += moves;
                }
            }

            Check("gardens-51-75-shape", shape == null, shape ?? "14 play limbs, 2 gifts, restart stable");
            Check("gardens-51-75-opening", degener == null, degener ?? "no empty or already-won openings");
            Check("gardens-51-75-birds", birds == null, birds ?? "each color is a multiple of 5, kit sets ok");
            Check("gardens-51-75-feeders", feed == null, feed ?? "feeder visits match sets");
            Check("gardens-51-75-unique", dup == null, dup ?? "openings unique vs 1-75");
            Check("gardens-51-75-winnable", lost == null, lost ?? "all Winnable with and without the gift");
            Check("gardens-51-75-moves", band == null, band ?? ("moves " + minMoves + "-" + maxMoves));
            Check("gardens-51-75-kit-mix", leaves > 0 && breeze > 0 && pinch > 0,
                "leaves " + leaves + " breeze " + breeze + " pinch " + pinch);

            var wrap = LevelData.Peek(75);
            Check("wrap-after-75", wrap != null && wrap.Number == 1, wrap == null ? "null" : "peek 75 -> " + wrap.Number);

            LevelData.Open(0);
            float mean = sumMoves / 25f;
            Debug.Log("[gardens51-75] MOVES min=" + minMoves + " max=" + maxMoves + " mean=" + mean.ToString("0.00"));
            Debug.Log(fail == 0
                ? "gardens51-75 tests DONE " + pass + "/" + (pass + fail)
                : "gardens51-75 tests FAIL " + fail + " failed, " + pass + " passed");
        }

        // Deterministic short winning path. GardenSolve proves winnable; this
        // walk records a playable hop count for the 14-55 band.
        static int ShortPath(Board start, int moveCap)
        {
            var s = start.Clone();
            GardenSolve.Drain(s);
            if (GardenSolve.Cleared(s)) return 0;
            int best = int.MaxValue;
            var hops = new List<GardenSolve.HopChoice>(48);
            for (int t = 0; t < 40; t++)
            {
                var walk = s.Clone();
                int moves = 0;
                ulong rng = 0x9E3779B97F4A7C15UL * (ulong)(t + 3) + 17;
                var seen = new HashSet<string>();
                seen.Add(GardenSolve.Key(walk));
                for (int step = 0; step < moveCap; step++)
                {
                    GardenSolve.CollectHops(walk, hops);
                    if (hops.Count == 0) break;
                    rng = rng * 0xBF58476D1CE4E5B9UL + 1;
                    int pick = 0;
                    if (t > 0 && hops.Count > 1)
                    {
                        int span = hops.Count < (t < 12 ? 2 : 4) ? hops.Count : (t < 12 ? 2 : 4);
                        pick = (int)(rng % (ulong)span);
                    }
                    if (!walk.TryMove(hops[pick].From, hops[pick].To, out _)) break;
                    GardenSolve.AfterMove(walk);
                    moves++;
                    if (GardenSolve.Cleared(walk))
                    {
                        if (moves < best) best = moves;
                        break;
                    }
                    if (!seen.Add(GardenSolve.Key(walk))) break;
                }
            }
            return best == int.MaxValue ? -1 : best;
        }
    }
}
#endif
