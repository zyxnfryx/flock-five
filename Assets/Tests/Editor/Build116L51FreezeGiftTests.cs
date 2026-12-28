#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // Build 116 Garden 51 replayed Nectar Pinch, the thirteenth ladder entry.
    static class Build116L51FreezeGiftTests
    {
        [MenuItem("Flock Five/Build 116 L51 Freeze Gift Tests")]
        public static void Run()
        {
            AdRetry.Begin();
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[b116-l51] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }

            // Replay entry 13 after one full ladder (Garden 88 with 75 entries).
            int replay = LevelData.Count + 12;
            var b = LevelData.Open(replay);
            Check("replay loads nectar-pinch", LevelData.DisplayNumber == replay + 1 && LevelData.Current.Id == "nectar-pinch",
                LevelData.Current.Id + " disp " + LevelData.DisplayNumber);
            Check("L51 has two locked gifts", BonusBranches.CountOn(b) == 2, "gifts " + BonusBranches.CountOn(b));
            Check("L51 winnable with no gift", GardenSolve.Look(b.Clone(), 200000) == GardenSolve.Outlook.Winnable, "");

            var claimed = new bool[2];
            Check("fresh board offers continue", BonusBranches.ContinueOffered(b, claimed), "");

            int n1 = RewardEffects.Branch(b, claimed, -1, out int i1);
            Check("first ad opens a branch", n1 == 1 && i1 >= 0 && !b.Branches[i1].AdLocked, "n " + n1 + " i " + i1);
            Check("one gift left still offers continue", BonusBranches.ContinueOffered(b, claimed), "");

            CheckFreeze(b, claimed, true);

            int n2 = RewardEffects.Branch(b, claimed, -1, out int i2);
            Check("second ad opens the other branch", n2 == 1 && i2 >= 0 && i2 != i1, "n " + n2 + " i " + i2);

            // The bug: this third grant used to be sold by the freeze card and paid nothing.
            int n3 = RewardEffects.Branch(b, claimed, -1, out int i3);
            Check("third ad has nothing to open", n3 == 0 && i3 < 0, "n " + n3 + " i " + i3);
            Check("both spent: continue not offered", !BonusBranches.ContinueOffered(b, claimed), "");

            CheckFreeze(b, claimed, false);

            // One claimed + one lightning-burned is the same dead end.
            var b2 = LevelData.Open(replay);
            var c2 = new bool[2];
            RewardEffects.Branch(b2, c2, -1, out _);
            int burn = LightningStrike.Target(b2, c2, null);
            if (burn >= 0) LightningStrike.Burn(b2.Branches[burn]);
            Check("claimed + burned: continue not offered", burn >= 0 && !BonusBranches.ContinueOffered(b2, c2), "burn " + burn);

            CheckFreeze(b2, c2, false);

            // Retry keeps the earned gifts open (ApplyClaims), so a restart is a real way out.
            var r = LevelData.Open(replay);
            BonusBranches.ApplyClaims(r, claimed);
            int open = 0;
            for (int i = 0; i < r.Branches.Count; i++)
                if (r.Branches[i].IsBonus && !r.Branches[i].AdLocked) open++;
            Check("retry keeps both earned branches", open == 2, "open " + open);

            void CheckFreeze(Board board, bool[] claims, bool available)
            {
                var go = new GameObject("FreezeGiftTest");
                go.SetActive(false);
                try
                {
                    var app = go.AddComponent<FlockFiveApp>();
                    var type = typeof(FlockFiveApp);
                    const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic;
                    type.GetField("_board", flags).SetValue(app, board);
                    claims.CopyTo((bool[])type.GetField("_bonusOn", flags).GetValue(app), 0);
                    type.GetField("_freezeOffer", flags).SetValue(app, true);
                    string head = (string)type.GetMethod("GiftHeadline", flags).Invoke(app, null);
                    Check("freeze headline", head == (available ? "No more moves, you're frozen!"
                        : "No more moves! Tap Retry to try again"), head);

                    object[] layout = { DeviceFit.Ui(), null, null, null };
                    type.GetMethod("PlaceFreeze", System.Reflection.BindingFlags.Static
                        | System.Reflection.BindingFlags.NonPublic).Invoke(null, layout);
                    bool Hit(Rect rect) => (bool)type.GetMethod("FreezeControlAt", flags)
                        .Invoke(app, new object[] { rect.center });
                    Check("Retry stays live", Hit((Rect)layout[2]), head);
                    Check("Continue hit follows availability", Hit((Rect)layout[3]) == available, head);

                    type.GetMethod("StartWatchGift", flags).Invoke(app, null);
                    int requests = (int)type.GetField("EditorWatchRequests", flags).GetValue(app);
                    Check("freeze ad requests", requests == (available ? 1 : 0), "requests " + requests);
                }
                finally { Object.DestroyImmediate(go); }
            }

            Debug.Log("[b116-l51] " + pass + " passed, " + fail + " failed");
        }
    }
}
#endif
