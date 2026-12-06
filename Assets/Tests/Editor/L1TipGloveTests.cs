#if UNITY_EDITOR
using UnityEngine;

namespace FlockFive.Editor
{
    // b126 (Brandon QA on TF125): Level 1 tip gloves missed the birds and sat
    // in the column gap; the Nice plate showed a tiny glove; a visible glove
    // could teleport (Poker "Pick a bet. Tap Deal." jumped onto cards 4-5).
    // iPhone 402 and 360 first, then 1206, then iPad 820.
    public static class L1TipGloveTests
    {
        public static void Run()
        {
            int fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) Debug.Log("[l1-tip-glove] PASS " + name + " " + detail);
                else
                {
                    fail++;
                    Debug.LogError("[l1-tip-glove] FAIL " + name + " " + detail);
                }
            }

            CheckDismissBird(Check);
            CheckNoGloveInPlate(Check);
            CheckDismissWordsNotClipped(Check);
            CheckGloveJump(Check);
            CheckGardenPlaceWideTarget(Check);

            if (fail == 0) Debug.Log("[l1-tip-glove] all passed");
            else Debug.LogError("[l1-tip-glove] " + fail + " failed");
        }

        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(402, 874), new Vector2Int(360, 780),
            new Vector2Int(375, 812), new Vector2Int(377, 816), new Vector2Int(1125, 2436),
            new Vector2Int(1206, 2622), new Vector2Int(820, 1180),
        };

        static void CheckDismissBird(System.Action<string, bool, string> Check)
        {
            bool waitShow = DismissBird.Shows(RuleTips.FeederLine)
                && DismissBird.Shows(RuleTips.KitLine)
                && DismissBird.Shows(RuleTips.SleepLine)
                && DismissBird.Shows(CaptionLayout.LeafLine)
                && DismissBird.Shows(CaptionLayout.HeadlineGap(RuleTips.FeederLine));
            bool actionHide = !DismissBird.Shows(CoachTap.Caption(CoachStep.CoachPickup))
                && !DismissBird.Shows(CaptionLayout.FirstClearLine)
                && !DismissBird.Shows(CoachTap.Caption(CoachStep.PokerBet))
                && !DismissBird.Shows(CoachTap.Caption(CoachStep.DailyRail));
            Check("dismiss-bird-only-on-tap-to-dismiss", waitShow && actionHide,
                "wait " + waitShow + " hide " + actionHide);

            bool laid = true;
            string detail = "";
            for (int i = 0; i < Sizes.Length; i++)
            {
                int w = Sizes[i].x, h = Sizes[i].y;
                int px = w > 1000 ? 84 : 28;
                var plate = new Rect(w * 0.08f, h * 0.70f, w * 0.84f, w > 1000 ? 200f : 88f);
                var text = new Rect(plate.x + 20f, plate.y + 16f, plate.width - 40f, plate.height * 0.48f);
                var slot = DismissBird.IconRect(plate, text, px);
                var fitted = DismissBird.FitText(text, slot, px);
                bool corner = (plate.xMax - slot.xMax) <= 8f && (plate.yMax - slot.yMax) <= 8f
                    && slot.center.x > plate.center.x && slot.center.y > plate.center.y;
                bool ok = slot.width >= DismissBird.SizeMinPx - 0.5f
                    && slot.x >= plate.x - 0.5f && slot.y >= plate.y - 0.5f
                    && slot.xMax <= plate.xMax + 0.5f && slot.yMax <= plate.yMax + 0.5f
                    && !slot.Overlaps(fitted)
                    && fitted.width >= 48f && fitted.height >= 8f
                    && corner;
                if (!ok)
                {
                    laid = false;
                    detail = w + "x" + h + " slot " + slot + " plate " + plate + " text " + text;
                    break;
                }
            }
            Check("dismiss-bird-corner-clear-of-text", laid, detail);
        }

        // b126: words beside the corner bird are slid or re-fit, never clipped by a narrower box.
        static void CheckDismissWordsNotClipped(System.Action<string, bool, string> Check)
        {
            bool ok = true; string detail = "";
            float[] widths = { 300f, 315f, 345f, 360f, 700f };
            foreach (float pw in widths)
            {
                var plate = new Rect(10f, 700f, pw, 100f);
                var words = new Rect(plate.x + 12f, plate.y, pw - 24f, plate.height);
                for (float frac = 0.50f; frac <= 0.96f; frac += 0.06f)
                {
                    float inkW = words.width * frac;
                    var slot = DismissBird.IconRect(plate, words, 28);
                    bool fits = DismissBird.Nudge(words, slot, plate, 28, inkW, 2, out var nudged, out float deficit);
                    float gap = Mathf.Max(4f, 28 * DismissBird.GapEm);
                    float left = nudged.center.x - inkW * 0.5f, right = nudged.center.x + inkW * 0.5f;
                    bool good = fits
                        ? left >= plate.x + 5.5f && (right <= slot.x - gap + 0.5f || nudged.center.y + 28 * 1.2f <= slot.y - gap * 0.5f + 0.5f)
                        : deficit > 0f;
                    if (!good)
                    {
                        ok = false;
                        detail = "plate " + pw + " ink " + inkW + " fits " + fits + " deficit " + deficit + " nudged " + nudged + " slot " + slot;
                    }
                }
            }
            Check("dismiss-words-never-clipped-by-bird", ok, detail);
        }

        static void CheckNoGloveInPlate(System.Action<string, bool, string> Check)
        {
            var plate = new Rect(16f, 700f, 370f, 88f);
            var text = new Rect(plate.x + 24f, plate.y + 18f, plate.width - 48f, 48f);
            var bird = DismissBird.IconRect(plate, text, 28);
            var fitted = DismissBird.FitText(text, bird, 28);
            bool corner = (plate.xMax - bird.xMax) <= 8f && (plate.yMax - bird.yMax) <= 8f
                && bird.center.x > plate.center.x && bird.center.y > plate.center.y;
            bool birdOk = DismissBird.Shows(RuleTips.FeederLine) && bird.width >= DismissBird.SizeMinPx - 0.5f
                && bird.width <= DismissBird.SizeMaxPx + 1f
                && !bird.Overlaps(fitted)
                && fitted.width >= 48f
                && bird.xMax <= plate.xMax + 0.5f && bird.yMax <= plate.yMax + 0.5f
                && corner;
            Check("dismiss-bird-present-on-feeder-plate", birdOk, bird.ToString());
            // b126: readable size, about 28 to 32 pt, gold art (not the dark ruby).
            bool readable = bird.width >= 28f - 0.5f && bird.width <= 32f + 0.5f
                && DismissBird.Sprite() == SpriteCatalog.Bird(BirdColor.Gold);
            Check("dismiss-bird-readable-28-32pt-gold", readable, bird.ToString());
            string coach = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            bool hooked = coach.IndexOf("DismissBird.DrawAt(") >= 0
                && coach.IndexOf("DrawTapWaitGlove(shown") < 0;
            Check("no-subnormal-glove-inside-tip-plate", hooked,
                "hook " + hooked + " bird " + bird);
        }

        static void CheckGloveJump(System.Action<string, bool, string> Check)
        {
            // b126 (Brandon t490): while visible, the anchor stays put except for
            // the poke offset. A 20 px glide or a mid-screen hop while alpha is
            // up is a jump. Hidden or faded hands may change seats.
            float s = 1f;
            var hold = new Vector2(200f, 800f);
            var poke = new Vector2(200f, 800f - 3f);
            bool held = !FlockFiveApp.VisibleGloveJumped(hold, poke, 1f, 1f, s);
            bool hiddenOk = !FlockFiveApp.VisibleGloveJumped(hold, new Vector2(200f, 400f), 0.02f, 1f, s);
            bool fadeOk = !FlockFiveApp.VisibleGloveJumped(hold, new Vector2(200f, 400f), 1f, 0.02f, s);
            bool snap = FlockFiveApp.VisibleGloveJumped(hold, new Vector2(220f, 420f), 1f, 1f, s);
            bool glide = FlockFiveApp.VisibleGloveJumped(hold, new Vector2(200f, 780f), 1f, 1f, s);
            Check("glove-anchor-holds-while-visible", held && hiddenOk && fadeOk,
                "held " + held + " hid " + hiddenOk + " fade " + fadeOk);
            Check("glove-visible-travel-is-a-jump", snap && glide,
                "snap " + snap + " glide " + glide);
        }

        static void CheckGardenPlaceWideTarget(System.Action<string, bool, string> Check)
        {
            // A wide tip-run must not slide to the run's center (that left the
            // fingertip one seat short of the tip bird). GardenPokeTarget aims
            // the pose; this nudge only applies to a narrow poke strip.
            var target = new Rect(80f, 200f, 48f, 8f);
            var pose = new FlockFiveApp.CoachTapPose
            {
                End = new Vector2(target.xMax, target.center.y),
                Rest = new Vector2(target.xMax + 40f, target.center.y),
                Angle = -90f,
                FromLeft = false,
            };
            var moved = FlockFiveApp.GardenPlaceOnBird(pose, target, 402f, 874f);
            bool held = Mathf.Abs(moved.End.x - pose.End.x) < 0.5f;
            Check("garden-place-on-bird-wide-strip", held,
                "end " + moved.End + " from " + pose.End + " mid " + target.center);
        }

    }
}
#endif
