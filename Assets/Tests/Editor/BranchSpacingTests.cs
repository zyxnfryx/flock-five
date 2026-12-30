#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    public static class BranchSpacingTests
    {
        const float Epsilon = 0.001f;

        static void Check(bool ok, string detail)
        {
            if (!ok) throw new System.InvalidOperationException("[branch-spacing] " + detail);
        }

        [MenuItem("Flock Five/Branch Spacing Tests")]
        public static void Run()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var fields = new[] { "EditorWindowOn", "EditorWindowW", "EditorWindowH", "EditorSafeTop", "EditorSafeBottom" };
            var hooks = System.Array.ConvertAll(fields, name => typeof(PhoneArea).GetField(name, flags));
            var saved = System.Array.ConvertAll(hooks, field => field.GetValue(null));
            var window = DeviceFit.TestWindow;
            int level = LevelData.Index;
            try
            {
                hooks[0].SetValue(null, true);
                void Window(int width, int height, float top, float bottom, bool pillar = false)
                {
                    hooks[1].SetValue(null, width);
                    hooks[2].SetValue(null, height);
                    hooks[3].SetValue(null, top);
                    hooks[4].SetValue(null, bottom);
                    DeviceFit.TestWindow = (float)PhoneArea.W / PhoneArea.H;
                    Check(PhoneArea.Pillar == pillar, "unexpected play area at " + width);
                    CheckWindow($"{width}x{height} insets {top}/{bottom}", pillar, top == 0f);
                }

                Window(360, 780, 0, 0);
                Window(360, 780, 32, 16);
                Window(402, 874, 0, 0);
                Window(402, 874, 62, 34);
                Window(412, 915, 59, 34);
                Window(820, 1180, 24, 20, true);
                Debug.Log("[branch-spacing] ALL OK");
            }
            finally
            {
                for (int i = 0; i < hooks.Length; i++) hooks[i].SetValue(null, saved[i]);
                DeviceFit.TestWindow = window;
                LevelData.Open(level);
            }
        }

        static void CheckWindow(string tag, bool pillar, bool fullHeight)
        {
            float w = PhoneArea.W, h = PhoneArea.H;
            var safe = PhoneArea.Safe;
            CornerAnchor.Garden(w, h, safe, out float scale, out _, out _, out var restart, out var hive);
            var home = CornerAnchor.TopBarHome(restart, w, safe, h);
            var left = CornerAnchor.CornerHit(home, w, h, "Home");
            var right = CornerAnchor.CornerHit(restart, w, h, "Restart");
            int font = CornerAnchor.CornerLabelFontPx(h);
            Check(CornerAnchor.CornerLabelRect(home, "Home", w, h).width >= CornerAnchor.CornerLabelInk("Home", font)
                && CornerAnchor.RestartWordRect(restart, w, h).width >= CornerAnchor.CornerLabelInk("Restart", font),
                tag + " truncated label");
            float feederTop = CornerAnchor.WorldToGui(w, h, 0f, WorldBuilder.FeederY + WorldBuilder.FeederCrown).y;
            Check(left.xMin >= safe.xMin && right.xMax <= safe.xMax && !left.Overlaps(right)
                && Mathf.Min(left.yMin, right.yMin) >= h - safe.yMax - Epsilon
                && Mathf.Max(left.yMax, right.yMax) < feederTop, tag + " corner labels / feeder");
            float field = CornerAnchor.PlayfieldTopGui(w, h, (h - safe.yMax) / h);
            Check(right.yMax <= field && left.yMax <= field, tag + " corner labels / branch reach");
            Check(hive.yMax <= h - safe.yMin + Epsilon, tag + " hive outside bottom safe edge");
            float caption = FlockFiveApp.GardenFixedSeatY(w, h, safe, scale, 0f);
            float limit = Mathf.Min(h * 0.825f, Mathf.Min(caption, hive.yMin));
            float floor = GardenFit.HudFloor(null);
            float shelf = WorldBuilder.FeederShelf();
            var spots = new List<GardenFit.Spot>();

            // Six play rows and a gift under the island. Without insets the
            // opening garden also has room for its seventh play row.
            var board = new Board();
            int rows = fullHeight ? 8 : 7;
            for (int i = 0; i < rows * 2; i++)
                board.Branches.Add(new BranchState { IsBonus = i >= (rows - 1) * 2 });
            GardenFit.Collect(board, null, spots);
            Check(spots.Count == rows * 2, tag + " missing rows");
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                CheckEdges(tag, spot, board.Branches[spot.Index].IsBonus);
                if (spot.Row == 0)
                {
                    float top = Mathf.Min(WorldBuilder.RowY0, shelf - (pillar ? 1.30f : CornerAnchor.BirdAbovePivot(false)));
                    Check(Mathf.Abs(spot.Pos.y - top) < Epsilon, tag + " first row moved");
                    continue;
                }
                float pitch = spots[i - 1].Pos.y - spot.Pos.y;
                Check(pillar ? Mathf.Abs(pitch - 1.50f) < Epsilon
                    : pitch >= 1.50f * 1.15f && pitch <= 1.50f * 1.20f, tag + " pitch " + pitch);
            }

            // Includes the extra plain limb in Garden 16 and both gifts on
            // every board. Deep columns can use the existing compression rule.
            for (int level = 0; level < LevelData.Count; level++)
            {
                board = LevelData.Open(level);
                GardenFit.Collect(board, null, spots);
                if (level == 0)
                {
                    var art = new Rect[CornerAnchor.GardenArtMax];
                    int count = CornerAnchor.CopyGardenArt(w, h, safe, art);
                    Check(count >= spots.Count, tag + " missing projected art");
                    foreach (var spot in spots)
                    {
                        float dy = board.Branches[spot.Index].IsBonus ? BranchHit.GiftY0 : BranchHit.MainY0;
                        float bottom = CornerAnchor.WorldToGui(w, h, spot.Pos.x, spot.Pos.y + dy).y;
                        Check(Mathf.Abs(art[spot.Row * 2 + spot.Column].yMax - bottom) < Epsilon,
                            tag + " opening garden HUD projection row " + spot.Row);
                    }
                }
                int gifts = 0;
                foreach (var spot in spots)
                {
                    bool gift = board.Branches[spot.Index].IsBonus;
                    float y = spot.Pos.y;
                    float reach = pillar ? 1.30f : CornerAnchor.BirdAbovePivot(false);
                    Check(y + reach <= shelf + Epsilon, tag + " tray G" + (level + 1));
                    float wood = y + (gift ? BranchHit.GiftY0 : BranchHit.MainY0);
                    float bottom = CornerAnchor.WorldToGui(w, h, spot.Pos.x, wood).y;
                    Check(y >= floor - Epsilon && bottom < limit && bottom < h - safe.yMin,
                        tag + " wood G" + (level + 1) + " bottom " + bottom + " limit " + limit);
                    if (!gift) continue;
                    gifts++;
                    // 0.50 includes the sign's 6 degree tilt, idle rotation and bob.
                    float sign = CornerAnchor.WorldToGui(w, h, spot.Pos.x, y + WorldBuilder.GiftSignUp - 0.50f).y;
                    Check(sign < limit && sign < h - safe.yMin, tag + " gift sign G" + (level + 1));
                }
                Check(gifts == 2, tag + " missing gift G" + (level + 1));
            }
        }

        static void CheckEdges(string tag, GardenFit.Spot spot, bool gift)
        {
            bool right = spot.Column == 1;
            float side = right ? 1f : -1f;
            float half = WorldBuilder.CamOrtho * WorldBuilder.PortraitAspect;
            float room = half - side * spot.Pos.x;
            var bark = SpriteCatalog.MeasureOpaque(gift ? SpriteCatalog.BranchGift : SpriteCatalog.Branch);
            var body = SpriteCatalog.MeasureOpaque(SpriteCatalog.Bird(BirdColor.Gold));
            Check(bark.Ok && body.Ok, tag + " missing sprite bounds");
            float wood = room + bark.Left * WorldBuilder.WoodScaleX;
            float seat = room - side * WorldBuilder.SeatLocal(0, gift, right).x;
            // BirdIdle sleep at full inhale. Gold has the largest body.
            // Project the entire lower outer corner, then allow for wet wind.
            var mood = BirdMood.Of(BirdColor.Gold);
            float angle = (16f + 3.2f + Mathf.Abs(mood.Lean) * 0.25f) * Mathf.Deg2Rad;
            float tail = seat + mood.Scale * (body.Left * BranchView.BirdScale.x * 1.045f * Mathf.Cos(angle)
                + body.Bottom * BranchView.BirdScale.y * 0.955f * 0.98f * Mathf.Sin(angle));
            float pixel = 2f * half / PhoneArea.W;
            Check(wood - 0.02f > pixel && tail - 0.03f > pixel,
                tag + " column " + spot.Column + " wood " + wood + " tail " + tail);
        }
    }
}
#endif
