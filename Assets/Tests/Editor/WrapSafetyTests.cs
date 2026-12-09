#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    // 1.0 ships at 50 gardens (Brandon, 2026-12-02). Past 50 the ladder replays layouts
    // 1-50 while the LEVEL number keeps climbing (LevelData.Open uses Index % Count).
    // These checks keep the replayed gardens as safe as the originals:
    //   - a replayed ostrich layout (77, 88, 93, 127, ...) counts as an ostrich garden,
    //     so no season change lands on it (Brandon's rule);
    //   - the layout of garden 16 keeps its extra empty limb on every replay (66, 116, ...);
    //   - every replayed garden builds the same board as its original.
    // Season changes on honey badger gardens (56, 96, ...) stay where they are: that is the
    // shipped rule in GardenSeason and GardenSeasonTests ("badger levels 56 and 96 stay"),
    // and SeasonScene.BadgerMayStart keeps the two from overlapping.
    public static class WrapSafetyTests
    {
        const int Horizon = 1000;

        [MenuItem("Flock Five/Wrap Safety Tests")]
        public static void Run()
        {
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[wrap-safety] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }

            int count = LevelData.Count;
            int keepIndex = LevelData.Index;
            try
            {
                // Ostrich gardens past the ladder.
                bool wrapOstrich = GardenSeason.IsOstrichLevel(27) && GardenSeason.IsOstrichLevel(27 + count)
                    && GardenSeason.IsOstrichLevel(38 + count) && GardenSeason.IsOstrichLevel(43 + count)
                    && GardenSeason.IsOstrichLevel(27 + 2 * count)
                    && !GardenSeason.IsOstrichLevel(28 + count) && !GardenSeason.IsOstrichLevel(0);
                Check("wrap-ostrich-detected", wrapOstrich,
                    "77 " + GardenSeason.IsOstrichLevel(27 + count) + ", 88 " + GardenSeason.IsOstrichLevel(38 + count)
                    + ", 93 " + GardenSeason.IsOstrichLevel(43 + count) + ", 127 " + GardenSeason.IsOstrichLevel(27 + 2 * count));

                // No season change on any garden that plays an ostrich layout, through 1000.
                // Reads the layout directly, so it does not lean on IsOstrichLevel.
                int clash = 0;
                for (int n = 2; n <= Horizon && clash == 0; n++)
                    if (GardenSeason.IsChangeLevel(n) && LevelData.Peek(n - 1).Ostrich) clash = n;
                Check("no-season-change-on-replayed-ostrich", clash == 0,
                    clash == 0 ? "through " + Horizon : "season change on ostrich layout at garden " + clash);
                Check("first-ostrich-clash-1000", GardenSeason.FirstOstrichClash(Horizon) == 0,
                    "first clash " + GardenSeason.FirstOstrichClash(Horizon));

                // Change 6 (grid 88) sits on the replayed garden-38 ostrich, so it slides to 89.
                Check("change-6-slides-off-ostrich-88", GardenSeason.ChangeAt(6) == 89
                    && GardenSeason.ForLevel(88) == GardenScene.Fall && GardenSeason.ForLevel(89) == GardenScene.Winter,
                    "ChangeAt(6)=" + GardenSeason.ChangeAt(6) + " 88=" + GardenSeason.ForLevel(88) + " 89=" + GardenSeason.ForLevel(89));

                // The slide is +1 for that change only; the fixed grid does not shift.
                Check("grid-does-not-shift-after-slide", GardenSeason.ChangeAt(7) == 96 && GardenSeason.ChangeAt(8) == 104,
                    "ChangeAt(7)=" + GardenSeason.ChangeAt(7) + " ChangeAt(8)=" + GardenSeason.ChangeAt(8));

                // Code-consistent rule (GardenSeason header, GardenSeasonTests rotation-explicit):
                // a change may share a honey badger garden; it does not slide off one.
                Check("badger-gardens-keep-their-change", GardenSeason.ChangeAt(2) == 56 && GardenSeason.ChangeAt(7) == 96
                    && GardenSeason.IsBadgerLevel(56) && GardenSeason.IsBadgerLevel(96),
                    "56 and 96 are badger gardens and stay season changes");

                // No slide ever moves a change onto another ostrich garden.
                int slideBad = 0;
                for (int k = 0; GardenSeason.ChangeAt(k) <= Horizon; k++)
                    if (LevelData.Peek(GardenSeason.ChangeAt(k) - 1).Ostrich) slideBad++;
                Check("rotation-never-on-ostrich", slideBad == 0, slideBad + " rotation changes on an ostrich layout through " + Horizon);

                // Garden 16's extra empty limb follows the layout, not the LEVEL number.
                string g16 = Sig(LevelData.Open(15));
                bool limb = Sig(LevelData.Open(15 + count)) == g16 && Sig(LevelData.Open(15 + 2 * count)) == g16;
                int limbs16 = LevelData.Open(15).Branches.Count;
                int limbs66 = LevelData.Open(15 + count).Branches.Count;
                Check("garden-16-limb-on-replay", limb, "16 has " + limbs16 + " limbs, " + (16 + count) + " has " + limbs66);

                // Every replayed garden builds the same board as its original (limbs, birds, veils, feeders, ostrich).
                string diff = null;
                for (int i = 0; i < count && diff == null; i++)
                {
                    string a = Sig(LevelData.Open(i));
                    var lv = LevelData.Current;
                    string b = Sig(LevelData.Open(i + count));
                    var lw = LevelData.Current;
                    if (a != b || lv != lw) diff = "garden " + (i + 1) + " vs " + (i + 1 + count);
                }
                Check("replay-builds-same-board", diff == null, diff ?? "all " + count + " layouts replay identically at +" + count);

                // The replayed garden-16 board still solves (with and without opening the gift).
                var r66 = GardenSolve.Search(LevelData.Open(15 + count), TrapProbe.NodeCap);
                Check("garden-66-winnable", r66.Outlook == GardenSolve.Outlook.Winnable, r66.Outlook + " in " + r66.Moves + " moves");
            }
            finally
            {
                LevelData.Open(keepIndex);
            }

            Debug.Log("[wrap-safety] " + (fail == 0 ? "ALL OK  " + pass : "FAILED  " + fail + "  passed " + pass));
        }

        static string Sig(Board b)
        {
            var sb = new StringBuilder();
            sb.Append("L").Append(b.Branches.Count).Append(';');
            for (int i = 0; i < b.Branches.Count; i++)
            {
                var br = b.Branches[i];
                sb.Append(br.IsBonus ? 'B' : 'P');
                for (int j = 0; j < br.Count; j++)
                    sb.Append((int)br.Birds[j].Color).Append((int)br.Birds[j].Kit).Append(br.IsShrouded(j) ? '*' : '.');
                sb.Append('|');
            }
            sb.Append("F");
            if (b.Live != null)
                for (int i = 0; i < b.Live.Length; i++)
                    sb.Append(b.Live[i].HasValue ? ((int)b.Live[i].Value).ToString() : "-");
            sb.Append(";Q");
            for (int i = 0; i < b.Queue.Count; i++) sb.Append((int)b.Queue[i]);
            sb.Append(";O").Append(b.Ostrich != null ? "1" : "0");
            return sb.ToString();
        }
    }
}
#endif
