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
            CheckGloveJump(Check);
            CheckGardenPlaceWideTarget(Check);
            CheckPokerDealAim(Check);

            if (fail == 0) Debug.Log("[l1-tip-glove] all passed");
            else Debug.LogError("[l1-tip-glove] " + fail + " failed");
        }

        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(402, 874), new Vector2Int(360, 780),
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
                bool ok = slot.width >= DismissBird.SizeMinPx - 0.5f
                    && slot.x >= plate.x - 0.5f && slot.y >= plate.y - 0.5f
                    && slot.xMax <= plate.xMax + 0.5f && slot.yMax <= plate.yMax + 0.5f
                    && !slot.Overlaps(fitted)
                    && fitted.width >= 48f && fitted.height >= 8f
                    && slot.center.x > plate.center.x
                    && slot.center.y > plate.center.y;
                if (!ok)
                {
                    laid = false;
                    detail = w + "x" + h + " slot " + slot + " plate " + plate + " text " + text;
                    break;
                }
            }
            Check("dismiss-bird-corner-clear-of-text", laid, detail);
        }

        static void CheckNoGloveInPlate(System.Action<string, bool, string> Check)
        {
            var plate = new Rect(16f, 700f, 370f, 88f);
            var text = new Rect(plate.x + 24f, plate.y + 18f, plate.width - 48f, 48f);
            var bird = DismissBird.IconRect(plate, text, 28);
            var fitted = DismissBird.FitText(text, bird, 28);
            bool birdOk = DismissBird.Shows(RuleTips.FeederLine) && bird.width >= DismissBird.SizeMinPx - 0.5f
                && bird.width <= DismissBird.SizeMaxPx + 1f
                && !bird.Overlaps(fitted)
                && fitted.width >= 48f
                && bird.xMax <= plate.xMax + 0.5f && bird.yMax <= plate.yMax + 0.5f;
            Check("dismiss-bird-present-on-feeder-plate", birdOk, bird.ToString());
            string coach = System.IO.File.ReadAllText("Assets/_Project/Scripts/App/FlockFiveApp.Coach.cs");
            bool hooked = coach.IndexOf("DismissBird.DrawAt(") >= 0
                && coach.IndexOf("DrawTapWaitGlove(shown") < 0;
            Check("no-subnormal-glove-inside-tip-plate", hooked,
                "hook " + hooked + " bird " + bird);
        }

        static void CheckGloveJump(System.Action<string, bool, string> Check)
        {
            float s = 1f;
            bool bobOk = !FlockFiveApp.VisibleGloveJumped(new Vector2(100f, 200f), new Vector2(104f, 203f), 1f, 1f, 1f / 60f, s);
            bool hiddenOk = !FlockFiveApp.VisibleGloveJumped(new Vector2(100f, 800f), new Vector2(200f, 400f), 0.02f, 1f, 1f / 60f, s);
            bool fadeOk = !FlockFiveApp.VisibleGloveJumped(new Vector2(100f, 800f), new Vector2(200f, 400f), 1f, 0.02f, 1f / 60f, s);
            bool snap = FlockFiveApp.VisibleGloveJumped(new Vector2(200f, 800f), new Vector2(220f, 420f), 1f, 1f, 1f / 60f, s);
            bool glideOk = !FlockFiveApp.VisibleGloveJumped(new Vector2(200f, 800f), new Vector2(200f, 800f - 20f), 1f, 1f, 1f / 60f, s);
            Check("glove-jump-allows-bob-and-fade", bobOk && hiddenOk && fadeOk && glideOk,
                "bob " + bobOk + " hid " + hiddenOk + " fade " + fadeOk + " glide " + glideOk);
            Check("glove-jump-flags-teleport", snap, "mid-screen snap should fail");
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

        static void CheckPokerDealAim(System.Action<string, bool, string> Check)
        {
            for (int i = 0; i < Sizes.Length; i++)
            {
                float w = Sizes[i].x, h = Sizes[i].y;
                var safe = new Rect(0f, 34f, w, h - 34f - 20f);
                var deal = FlockFiveApp.PokerDealRect(w, h, safe);
                var plus = new Rect(deal.x - 80f, deal.y + 8f, 36f, 36f);
                if (plus.x < 4f) plus.x = 4f;
                float top = 20f, bot = 34f;
                float s = DeviceFit.Ui(w, h);
                var aim = FlockFiveApp.PokerBetGloveAim(plus, deal, w, h, top, bot, s);
                bool onDeal = deal.width > 8f && FlockFiveApp.PokerDealPainted(deal, aim);
                bool offCards = aim.y > h * 0.52f;
                Check("poker-bet-aim-on-deal-" + (int)w, onDeal && offCards,
                    "aim " + aim + " deal " + deal + " on " + onDeal + " offCards " + offCards);
            }
        }
    }
}
#endif
