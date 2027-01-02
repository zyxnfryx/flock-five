using System.Collections.Generic;
using UnityEngine;

namespace FlockFive
{
    // First garden: every hint shares one thick black edge, a soft glow under the
    // branch the step wants, and one gloved hand. The hand points sideways. A
    // target on the left half is a right hand from the right, pointing left. A
    // target on the right half mirrors the sprite into a left hand from the left,
    // pointing right. The cuff sits off to that side and above the target. The
    // tap lifts, arcs over the top, and the fingertip descends onto the target.
    // A required step fades the hand only on its own target. An informational
    // step (CoachTap) advances on a tap anywhere and eats that tap. It stays hidden
    // until the next step's start pose is locked, then fades in on that arc.
    // It is never drawn at a stale or default perch, and never dragged while visible.
    // SeatTutorialCaption places the plate once. PlaceTutorCaption keeps a clear
    // preferred seat, including one under a button. A low target is lifted only
    // when that seat is blocked and a seat under the control is blocked too.
    // The gift line still sits above its branch. The plate does not move when
    // the glove animates. ClearGloveOfCaption still keeps the perch off that
    // plate. DrawTutorOverlay paints the glove after the caption, so the hand
    // is on top. Poker Back paints its bottom tip after the glove, so that
    // plate stays the highest layer on that step.
    // The pose clock is PlayClock, so a suspension cannot skip the arc.
    // Other taps wait. One glove on screen at a time.
    public sealed partial class FlockFiveApp
    {
        const string CoachKey = "flockfive.coach.done";
        const string CoachGiftKey = "flockfive.coach.gift";
        const string CoachAdHandKey = "flockfive.coach.adhand";
        const string CoachHiveKey = "flockfive.coach.hive";
        const string CoachPokerKey = "flockfive.coach.poker";
        const string CoachDailyKey = "flockfive.coach.daily";
        const string CoachLeafKey = "flockfive.coach.leaf";
        const string CoachSparrowKey = "flockfive.coach.sparrow";
        const string CoachHawkKey = "flockfive.coach.hawk";
        const string CoachOstrichKey = "flockfive.coach.ostrich";
        // Badger first-fight lesson stamp lives on BadgerCopy.CoachPref (PrefGuard).
        const string AdHandLine = "Tap to unlock your bonus!";
        const string GiftStuckLine = "Stuck? Tap the gift\nbranch for a bonus.";
        // How long the bonus-branch caption stays up. A reset restarts this whole
        // window so the landing frame cannot replay the 0.5s fade-out tail.
        const float GiftHintSeconds = 0f; // b115: the "Stuck? Tap the gift branch" cue is removed (was 4.5 s)
        // Old clear CoachLineY rest under the hud, in reference pixels. Not the logo floor.
        // Gap under top chrome (back medal / logo row) for caption text boxes.
        // Build 64: a little more air so plates clear the gold Back.
        const float TutorCaptionGap = 14f;
        // Gap between a caption plate and the glove sweep, in reference pixels.
        const float CaptionGloveMargin = 12f;
        // GUI y is down. An aim below this fraction of the screen is a low target.
        const float TutorAimLow = 0.68f;
        // Gift line only. Reference pixels under the shared PlaceCaption seat.
        const float GiftCaptionDrop = 24f;
        const string HiveIntroLine = CaptionLayout.HiveGardenLine;
        const string HiveHomeLine = "Tap the hive to see your bee collection.";
        // Two lines, snug. The break is the wrap; the plate is measured to these lines.
        const string PokerIntroLine = "You earned coins!\nTap poker to bet them.";
        // The first time after the badger win the line also says poker is unlocked.
        static string PokerIntroNow => PokerUnlock.Fresh ? PokerUnlock.UnlockLine : PokerIntroLine;
        float _pokerMomentT0 = -1f;
        // Break is the two-line wrap. The plate is measured to these lines.
        const string DailyIntroLine = "Tap Daily\nfor a bonus!";
        const string DailyClaimLine = "Tap to claim!";
        // Informational only. Any tap dismisses it, and so does a collect (that
        // collect is what calls Board.Breeze). It does not point a glove, and it
        // does not wait for the leaf to lift.
        const string LeafIntroLine = CaptionLayout.LeafLine;
        // A tap does not scare a sparrow. One full match (five birds) into its feeder does.
        // Build 61: pest intros draw in the shared StandardCaptionBox at the standard lesson
        // font, so the copy is one sentence the box wraps (three lines on SE, like the other
        // garden lessons). The old four- and five-line forced wraps only fit at a small font.
        const string SparrowIntroLine = CaptionLayout.SparrowLine;
        // HitsNeeded is two collects on the blocked feeder. Five birds twice is ten.
        const string HawkIntroLine = CaptionLayout.HawkLine;
        // RevealExposed frees the furthest bee once the birds stacked above it move off.
        // That is the bee card (Hive.TakeVisitor), not a five-bird feeder match.
        const string BeeIntroLine = CaptionLayout.BeePestLine;
        const string OstrichIntroLine = CaptionLayout.OstrichLine;
        const int PestCueSparrow = 1;
        const int PestCueHawk = 2;
        const int PestCueBee = 3;
        const int PestCueOstrich = 4;
        // b110 (Brandon): the first lightning fire. Informational like the bee line: any tap dismisses it,
        // and it leaves on the bee plate's timer.
        const int PestCueFire = 5;
        const string CoachFireKey = "flockfive.coach.fire";
        const string FireIntroLine = CaptionLayout.FireLine;
        const string CoachBeeKey = "flockfive.coach.bee";
        const string CoachHiveGardenKey = "flockfive.coach.hive.garden";
        const float PestCueSeconds = 4.5f;
        // Bee plate used to stay until a tap (~38s in the L5 recheck). It does not freeze play.
        const float BeePlateSeconds = 8f;
        // Hawk waits out the sparrow line, then this long, so the two never share a frame.
        const float PestCueGap = 1.05f;
        // One pointing-finger size for every glove draw. 64 keeps the sideways
        // hand inside a 360-wide play canvas and the 59/34 safe band. The old
        // lesson hand was 94.4, itself about 20% under 118.
        public const float GlovePx = 64f;
        public static float GloveSize(float s) => GlovePx * s;
        public static float GloveDh(float s) => GloveSize(s);
        static float GloveDrawW(float dh)
        {
            var tex = CoachGloveTex();
            if (tex == null) return dh * (220f / 300f);
            return dh * (tex.width / (float)Mathf.Max(1, tex.height));
        }
        // b95 (Brandon): the angled glove's entry start used to sit 0.9 hand-heights beyond its
        // rest, "a mile away". The whole start-to-target distance is cut by a third, on the same
        // line, so the hand still comes in right to left from beneath the banner.
        public const float GloveEntryScale = 0.67f;
        public static Vector2 GloveEntryPoint(Vector2 rest, Vector2 aim, Vector2 away, float dh)
        {
            var far = rest + away * (dh * 0.9f);
            return GloveScaleTravel(aim + (far - aim) * GloveEntryScale, aim, dh);
        }
        // b125 (Brandon QA): tutorial gloves still began on the far side of the screen. THE shared tunable:
        // every glove start (angled entry and the side/perch start) keeps this share of its previous
        // start-to-target distance. 0.5 = half the travel. Raise toward 1 to lengthen, never above 1.
        public const float GloveTravelScale = 0.5f;
        // The start never sits closer to the fingertip target than this many hand-heights (the hand body
        // trails away from the tip, so the palm stays off the target). Never lengthens a short start.
        public const float GloveMinStartHands = 0.4f;
        // Pure: pull `start` toward `aim` on the same line (so the side the glove enters from is kept).
        public static Vector2 GloveScaleTravel(Vector2 start, Vector2 aim, float dh)
        {
            var d = start - aim;
            float len = d.magnitude;
            if (len < 0.0001f) return start;
            float scale = Mathf.Clamp01(GloveTravelScale);
            float floor = Mathf.Min(len, GloveMinStartHands * dh);
            float target = Mathf.Max(len * scale, floor);
            return aim + d * (target / len);
        }
        // How far above the target the wind-up perch sits, in GUI pixels (y down).
        static float GloveRise(float s) => Mathf.Max(28f * s, GloveDh(s) * 0.34f);
        // Extra height of the apex above that perch, so the path rises before it falls.
        static float GloveArch(float s) => Mathf.Max(18f * s, GloveDh(s) * 0.20f);

        // Center of the real control. Older cues still read this. First-garden
        // cues use CoachTapAt, which seats the fingertip on the edge.
        public static Vector2 GloveTarget(Rect r)
        {
            float w = PhoneArea.W > 2f ? PhoneArea.W : 402f;
            float h = PhoneArea.H > 2f ? PhoneArea.H : 874f;
            return GloveOutside(r, null, w, h, DeviceFit.Ui(w, h));
        }

        // How far the finger pokes toward the control, in GUI pixels. 8 read as
        // a still hand. The clamp shortens this only when the screen edge is close.
        public const float CoachTapPressPx = 28f;

        // CoachTapPressPx is in points. A native-pixel phone (1206x2622) pokes 3x as far,
        // the same distance on the glass as the 402 class it was tuned on.
        public static float CoachTapPress(float playW, float playH) => CoachTapPressPx * TipPill.PointScale(playW, playH);

        // A label sitting in the middle of a control. The fingertip stays outside it.
        public static Rect CoachTapLabel(Rect control)
        {
            if (control.width < 4f || control.height < 4f) return default;
            float ix = control.width * 0.28f;
            float iy = control.height * 0.30f;
            return new Rect(control.x + ix, control.y + iy, Mathf.Max(4f, control.width - ix * 2f), Mathf.Max(4f, control.height - iy * 2f));
        }

        // Sample targets for the CoachTapAt sites. Play-canvas pixels, y down.
        public static Rect CoachTapSiteRect(string site, float w, float h)
        {
            if (site == "branch") return L1BranchRect(0, w, h);
            if (site == "bird") return new Rect(w * 0.62f, 59f + 28f, 54f, 48f);
            if (site == "daily") return new Rect(18f, 59f + 86f, 64f, 64f);
            if (site == "claim") return new Rect(w * 0.5f - 80f, h * 0.62f, 160f, 110f);
            if (site == "deal") return new Rect(w - 86f, h - 34f - 96f, 72f, 72f);
            if (site == "back") return new Rect(16f, 59f + 8f, 48f, 48f);
            if (site == "poker") return new Rect(w - 86f, 59f + 150f, 64f, 64f);
            if (site == "watch") return new Rect(w * 0.28f, h * 0.58f, 140f, 52f);
            return new Rect(w * 0.5f - 70f, h * 0.72f, 140f, 64f);
        }

        // Landed fingertip for a horizontal poke. On the target's near edge.
        public static Vector2 CoachTapSeat(Rect target, Rect avoid, float screenW, float screenH, Rect safe)
        {
            return CoachTapSide(target, avoid, screenW, screenH, safe, default, default, default).End;
        }

        public struct CoachTapPose
        {
            public bool FromLeft;
            public bool Flipped;
            public bool Mirror;
            public float Angle;
            public Vector2 Rest;
            public Vector2 End;
            public Rect Glove;
        }

        // Glove on the left of a right-half target, pointing right. Otherwise on
        // the right, pointing left. The other side is used when the first one
        // leaves the play canvas, the safe band, a caption, or Home, Restart,
        // or the gift X. safe is PhoneArea.Safe (bottom-origin).
        public static CoachTapPose CoachTapSide(Rect target, Rect avoid, float playW, float playH, Rect safe,
            Rect home, Rect restart, Rect giftX)
            => CoachTapSide(target, avoid, playW, playH, safe, home, restart, giftX, default);

        public static CoachTapPose CoachTapSide(Rect target, Rect avoid, float playW, float playH, Rect safe,
            Rect home, Rect restart, Rect giftX, Rect keep)
        {
            float top = 0f;
            float bot = playH;
            if (safe.height > 2f && playH > 2f)
            {
                top = playH - safe.yMax;
                bot = playH - safe.yMin;
                if (bot < top)
                {
                    float swap = top;
                    top = bot;
                    bot = swap;
                }
            }
            bool preferLeft = target.center.x >= playW * 0.5f;
            bool fitPrefer = TryCoachTap(target, preferLeft, playW, playH, top, bot, avoid, keep, home, restart, giftX, out var prefer, out float preferBad);
            bool fitOther = TryCoachTap(target, !preferLeft, playW, playH, top, bot, avoid, keep, home, restart, giftX, out var other, out float otherBad);
            prefer.Flipped = false;
            other.Flipped = true;
            // Daily only. The shared pivot is the press reach, which leaves the
            // rest frame inside the icon when both dips are drawn there. Push
            // this one seat out by the difference. Every other glove is unchanged.
            float ui = DeviceFit.Ui(playW, playH);
            CoachTapPose DailySeat(CoachTapPose pose)
            {
                if (keep.width <= 2f || pose.FromLeft) return pose;
                if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f) return pose;
                MeasureTap(false, ui, 1f, out float pastPress, out _, out _, out _);
                MeasureTap(false, ui, 0f, out float pastRest, out _, out _, out _);
                float extra = pastRest - pastPress;
                if (extra < 0.01f) return pose;
                pose.End.x += extra;
                pose.Rest.x += extra;
                pose.Glove = PokeBounds(pose.Rest, pose.End, false, ui);
                return pose;
            }
            CoachTapPose chosen;
            if (fitPrefer) chosen = DailySeat(prefer);
            else if (fitOther) chosen = DailySeat(other);
            else
            {
                // The shared pivot leaves the rest frame inside the icon, so a slide
                // along that edge can never clear it. Seat Daily first, then slide.
                // A caption is not a keep-out: the first-garden hand stays on the
                // chest, and the tip plate moves instead of the fingertip.
                if (keep.width > 2f)
                {
                    prefer = DailySeat(prefer);
                    other = DailySeat(other);
                }
                if (keep.width > 2f && TrySlideOffKeep(ref prefer, target, avoid, keep, home, restart, giftX, playW, playH, top, bot))
                    chosen = prefer;
                else if (keep.width > 2f && TrySlideOffKeep(ref other, target, avoid, keep, home, restart, giftX, playW, playH, top, bot))
                    chosen = other;
                else if (keep.width > 2f && TryCoachTapDown(target, playW, playH, top, bot, avoid, keep, home, restart, giftX, out var down))
                    chosen = down;
                else
                {
                    chosen = preferBad <= otherBad ? prefer : other;
                    Debug.Log("[coach-tap] neither side fits target " + target
                        + " preferLeft " + preferLeft
                        + " leftBad " + (preferLeft ? preferBad : otherBad).ToString("0.0")
                        + " rightBad " + (preferLeft ? otherBad : preferBad).ToString("0.0")
                        + " chose " + (chosen.FromLeft ? "left" : "right"));
                }
            }
            if (keep.width > 2f)
                chosen = LiftDailyOffHomePlate(chosen, playW, playH, safe, top, ui);
            return SeatPokerHand(chosen, target, playW, playH, top, bot);
        }

        // b125 (live 124, "Tap Daily for a bonus!"): the side poke seats the glove's box on
        // the medal's edge, and the drawn fingertip is the box's reach back from that edge,
        // so on 1206x2622 it stopped about 59 px right of the gift and never touched it.
        // The pressed frame now lands DailyPressInset of the medal's width in from its near
        // edge, on the gift. The rest frame pulls in until its box just meets that edge, so
        // the hand still starts beside the icon and the poke is not a long slide.
        public const float DailyPressInset = 0.24f;

        public static CoachTapPose DailyPressOnMedal(CoachTapPose pose, Rect medal, float playW, float playH)
            => DailyPressOnMedal(pose, medal, default, default, playW, playH);

        public static CoachTapPose DailyPressOnMedal(CoachTapPose pose, Rect medal, Rect avoid, Rect keep, float playW, float playH)
        {
            if (medal.width < 4f || medal.height < 4f) return pose;
            if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f) return pose;
            float s = DeviceFit.Ui(playW, playH);
            MeasureTap(pose.FromLeft, s, 0f, out float pastRest, out _, out _, out _);
            float inset = medal.width * DailyPressInset;
            bool moved = false;
            if (pose.FromLeft)
            {
                float end = medal.xMin + inset;
                if (end > pose.End.x)
                {
                    pose.End.x = end;
                    pose.Rest.x = Mathf.Max(pose.Rest.x, medal.xMin - 0.05f - pastRest);
                    if (pose.Rest.x > pose.End.x) pose.Rest.x = pose.End.x;
                    moved = true;
                }
            }
            else
            {
                float end = medal.xMax - inset;
                if (end < pose.End.x)
                {
                    pose.End.x = end;
                    pose.Rest.x = Mathf.Min(pose.Rest.x, medal.xMax + 0.05f + pastRest);
                    if (pose.Rest.x < pose.End.x) pose.Rest.x = pose.End.x;
                    moved = true;
                }
            }
            if (DailyPressTowardCenter(ref pose, medal, avoid, keep, s)) moved = true;
            if (moved) pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, s);
            return pose;
        }

        // 360x780: the side seat drops the hand under the coin amount, and the pressed
        // fingertip landed below the medal (off the button). When the press is not well
        // inside the disc, step it back toward the medal's center to the first height
        // where both painted frames miss the coin ink and the logo. The rest frame may
        // pull in toward the medal (never under half its stroke) to clear the coins.
        static bool DailyPressTowardCenter(ref CoachTapPose pose, Rect medal, Rect avoid, Rect keep, float s)
        {
            float disc = Mathf.Min(medal.width, medal.height) * 0.5f;
            if ((pose.End - medal.center).magnitude <= disc * 0.6f) return false;
            float dh = GloveDh(s);
            float stroke = Mathf.Abs(pose.Rest.x - pose.End.x);
            float span = medal.center.y - pose.End.y;
            int steps = Mathf.FloorToInt(Mathf.Abs(span));
            for (int i = 0; i < steps; i++)
            {
                float y = medal.center.y - Mathf.Sign(span) * i;
                var press = new Vector2(pose.End.x, y);
                if ((press - medal.center).magnitude > disc * 0.8f) continue;
                var pressBox = GlovePaintedBox(press, pose.Angle, dh, 1f, pose.Mirror);
                if (DailyBoxHits(pressBox, avoid) || DailyBoxHits(pressBox, keep)) continue;
                var rest = new Vector2(pose.Rest.x, y);
                var restBox = GlovePaintedBox(rest, pose.Angle, dh, 0f, pose.Mirror);
                if (DailyBoxHits(restBox, keep))
                {
                    float pull = pose.FromLeft ? restBox.xMin - (keep.xMax + 1f) : restBox.xMax - (keep.xMin - 1f);
                    rest.x -= pull;
                    if (Mathf.Abs(rest.x - pose.End.x) < stroke * 0.5f) continue;
                    if ((rest - medal.center).magnitude < disc) continue;
                    restBox = GlovePaintedBox(rest, pose.Angle, dh, 0f, pose.Mirror);
                    if (DailyBoxHits(restBox, keep)) continue;
                }
                if (DailyBoxHits(restBox, avoid)) continue;
                pose.End = press;
                pose.Rest = rest;
                return true;
            }
            return false;
        }

        static bool DailyBoxHits(Rect box, Rect r) => r.width > 2f && r.height > 2f && box.Overlaps(r);

        // b125 (Inspector, round 2 on 86c836cb): the Daily fingertip only touched the gift
        // medal's gold rim (1206 / 402 / 820) and missed it below the rim at 360, and the
        // Back fingertip stopped 11-40 px right of the back button, where a tap does nothing.
        // These side pokes now press the button's middle. The pressed fingertip steps off the
        // center only as far as it must for both painted frames to miss the keep-outs (the
        // coin ink and the logo) and stay on the glass, never past CenterPressReach of the
        // button's radius. The hand may turn palm-down (the garden bird poke's flip) so its
        // tall finger side does not ride up into the logo. The rest frame starts beside the
        // button, so the poke still reads as a tap from outside.
        public const float CenterPressReach = 0.55f;

        // b125 (Inspector round 3 on e3d0d1ab): at 360x780 with the 59 pt inset the logo
        // sits right above the gift, so the flat side poke stopped 19 px below the medal's
        // middle. A flat hand is taller above its fingertip than a raised one, so the Daily
        // poke may raise the hand up to DailyTiltSteps (still coming in from the side) until
        // the fingertip is within DailyNearCenter of the radius. Both frames keep the same
        // keep-outs; nothing else changes on the sizes that already press near the middle.
        public const float DailyNearCenter = 0.35f;
        static readonly float[] DailyTiltSteps = { 30f, 20f, 15f };

        public static bool PressAtCenterNear(ref CoachTapPose pose, Rect target, Rect avoid, Rect keep,
            float playW, float playH, Rect safe)
        {
            var flat = pose;
            bool ok = PressAtCenter(ref flat, target, avoid, keep, playW, playH, safe);
            float disc = Mathf.Min(target.width, target.height) * 0.5f;
            float near = disc * DailyNearCenter;
            if (ok && (flat.End - target.center).magnitude <= near + 0.01f)
            {
                pose = flat;
                return true;
            }
            if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f)
            {
                if (ok) pose = flat;
                return ok;
            }
            var best = flat;
            float bestOff = ok ? (flat.End - target.center).magnitude : float.MaxValue;
            for (int k = 0; k < DailyTiltSteps.Length; k++)
            {
                var tilted = pose;
                if (!PressAtCenter(ref tilted, target, avoid, keep, playW, playH, safe,
                        Mathf.Sign(pose.Angle) * DailyTiltSteps[k])) continue;
                float off = (tilted.End - target.center).magnitude;
                if (off + 0.5f < bestOff)
                {
                    best = tilted;
                    bestOff = off;
                }
                if (off <= near + 0.01f) break;
            }
            if (bestOff == float.MaxValue) return false;
            pose = best;
            return true;
        }

        public static bool PressAtCenter(ref CoachTapPose pose, Rect target, Rect avoid, Rect keep,
            float playW, float playH, Rect safe, float tilt = float.NaN)
        {
            if (target.width < 4f || target.height < 4f) return false;
            if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f) return false;
            float ang = float.IsNaN(tilt) ? pose.Angle : tilt;
            float top = 0f;
            float bot = playH;
            if (safe.height > 2f && playH > 2f)
            {
                top = Mathf.Min(playH - safe.yMax, playH - safe.yMin);
                bot = Mathf.Max(playH - safe.yMax, playH - safe.yMin);
            }
            float s = DeviceFit.Ui(playW, playH);
            float dh = GloveDh(s);
            float disc = Mathf.Min(target.width, target.height) * 0.5f;
            var center = target.center;
            float stroke = Mathf.Max(Mathf.Abs(pose.Rest.x - pose.End.x), CoachTapPress(playW, playH) * 0.5f);
            int reach = Mathf.FloorToInt(disc * CenterPressReach);
            bool keepMirror = pose.Mirror;
            bool palmMirror = GardenPalmDownMirror(pose.FromLeft);
            float dir = pose.FromLeft ? -1f : 1f; // the side the hand comes from
            bool OnGlass(Rect b) => b.xMin >= -0.5f && b.xMax <= playW + 0.5f && b.yMin >= top - 0.5f && b.yMax <= bot + 0.5f;
            for (int i = 0; i <= reach; i++)
            {
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    if (i == 0 && sign < 0) continue;
                    var press = new Vector2(center.x, center.y + sign * i);
                    for (int m = 0; m < 2; m++)
                    {
                        bool mirror = m == 0 ? keepMirror : palmMirror;
                        if (m == 1 && mirror == keepMirror) continue;
                        var pressBox = GlovePaintedBox(press, ang, dh, 1f, mirror);
                        if (!OnGlass(pressBox) || DailyBoxHits(pressBox, avoid) || DailyBoxHits(pressBox, keep)) continue;
                        // Rest: the stroke back out, and its box beside the button.
                        var rest = new Vector2(press.x + dir * stroke, press.y);
                        var restBox = GlovePaintedBox(rest, ang, dh, 0f, mirror);
                        float shy = pose.FromLeft ? restBox.xMax - target.xMin : target.xMax - restBox.xMin;
                        if (shy > 0f)
                        {
                            rest.x += dir * shy;
                            restBox = GlovePaintedBox(rest, ang, dh, 0f, mirror);
                        }
                        if (DailyBoxHits(restBox, keep) || !OnGlass(restBox))
                        {
                            // The coin amount crowds that seat (360x780). Pull the rest frame in
                            // until it clears, keeping its fingertip off the disc and the hand
                            // clear of the button's middle, and at least half the stroke.
                            float pull = 0f;
                            if (DailyBoxHits(restBox, keep))
                                pull = pose.FromLeft ? (keep.xMax + 1f) - restBox.xMin : restBox.xMax - (keep.xMin - 1f);
                            if (pose.FromLeft ? restBox.xMin < 0f : restBox.xMax > playW)
                                pull = Mathf.Max(pull, pose.FromLeft ? -restBox.xMin : restBox.xMax - playW);
                            rest.x -= dir * pull;
                            restBox = GlovePaintedBox(rest, ang, dh, 0f, mirror);
                            if (Mathf.Abs(rest.x - press.x) < stroke * 0.5f) continue;
                            if ((rest - center).magnitude < disc) continue;
                            bool clearMiddle = pose.FromLeft ? restBox.xMax <= center.x - disc * 0.5f : restBox.xMin >= center.x + disc * 0.5f;
                            if (!clearMiddle) continue;
                            if (DailyBoxHits(restBox, keep) || !OnGlass(restBox)) continue;
                        }
                        if (DailyBoxHits(restBox, avoid)) continue;
                        pose.End = press;
                        pose.Rest = rest;
                        pose.Mirror = mirror;
                        pose.Angle = ang;
                        pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, s);
                        return true;
                    }
                }
            }
            return false;
        }

        // b126 (Inspector Dec 4, ff6278ce79): the pressed Daily fingertip sat ~0.40R below the
        // gift's middle at 360x780 (59 pt inset) and ~0.43R off it at 402x874, past the 0.35R
        // the near-middle check asks for. The earlier checks measure the rail rect's half width
        // (36.5 at 360), but the Inspector's R is the painted gift medal, ~0.89 of that
        // (~32-33 at 360). Moving the hand straight up runs into the logo above the gift on
        // these phones, but raising the hand further toward finger-up lets PressAtCenter seat
        // the pressed fingertip higher. On phone fields, try the raised angles from the current
        // one toward finger-up, 5 degrees at a time; each candidate goes through PressAtCenter,
        // so both painted frames keep the coin-ink and logo keep-outs and stay on the glass.
        // The closest legal press wins, and only if it beats the current press. Tablets (iPad
        // 820 and up) keep their pose.
        public const float DailyPaintedRadius = 0.89f;
        public const float DailyRaisePhoneMaxW = 500f;

        static CoachTapPose NudgeDailyPressToMedal(CoachTapPose pose, Rect medal, Rect avoid, Rect keep, float playW, float playH)
        {
            if (medal.width < 4f || medal.height < 4f) return pose;
            if (playW >= DailyRaisePhoneMaxW) return pose;
            if (Mathf.Abs(pose.Angle) > 90.5f) return pose;
            float bestOff = (medal.center - pose.End).magnitude;
            float disc = Mathf.Min(medal.width, medal.height) * 0.5f;
            if (bestOff <= disc * DailyPaintedRadius * DailyNearCenter * 0.5f) return pose;
            var best = pose;
            float sign = pose.Angle > 0f ? 1f : -1f;
            for (float a = Mathf.Abs(pose.Angle) - 5f; a >= -0.01f; a -= 5f)
            {
                var tp = pose;
                tp.Angle = ClampUpright(tp.Mirror);
                if (!PressAtCenter(ref tp, medal, avoid, keep, playW, playH, PhoneArea.Safe, sign * Mathf.Max(0f, a))) continue;
                float off = (medal.center - tp.End).magnitude;
                if (off + 0.5f < bestOff)
                {
                    best = tp;
                    bestOff = off;
                }
            }
            return best;
        }

        // Flush 820 only. The side poke centered on Daily hangs into the home
        // plate. Raise that hand until the rest and press frames end 4 px above
        // the plate. X stays, so the fingertip remains on the icon's right edge.
        // A notched iPad keeps the lower seat and the plate moves aside instead.
        // Phones never reach this: the field is the 664 column.
        static CoachTapPose LiftDailyOffHomePlate(CoachTapPose pose, float playW, float playH, Rect safe, float guiTop, float ui)
        {
            if (pose.FromLeft || guiTop > 1f || !IpadHomeField(playW, playH)) return pose;
            if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f) return pose;
            // Use the painted home plate, now on the floor under the LEVEL words.
            var plate = TipFrame(playW, playH, safe, "home.daily");
            float limit = Mathf.Round(plate.y) - 4f;
            float dh = GloveDh(ui);
            float low = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(pose.End, pose.Angle, dh, dip, pose.Mirror);
                if (box.yMax > low) low = box.yMax;
            }
            float dy = limit - low;
            if (dy >= -0.01f) return pose;
            pose.End.y += dy;
            pose.Rest.y += dy;
            pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, ui);
            return pose;
        }

        // Side poke, fingertip on the icon's near edge. The rest frame drawn at
        // that pivot hangs into the icon, so the pivot steps out until both dips
        // miss it. The hand then drops until it is under the full-width coins plate.
        static CoachTapPose SeatPokerHand(CoachTapPose pose, Rect target, float playW, float playH, float top, float bot)
        {
            float yMin = playH - bot;
            float yMax = playH - top;
            var safe = new Rect(0f, yMin, playW, Mathf.Max(2f, yMax - yMin));
            var poker = SettledRailIcon(playW, playH, safe, true, 2);
            if (poker.width < 2f || !target.Overlaps(poker)) return pose;
            float s = DeviceFit.Ui(playW, playH);
            float dh = GloveDh(s);
            float over = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(pose.End, pose.Angle, dh, dip, pose.Mirror);
                float past = pose.FromLeft
                    ? box.xMax - (target.xMin - 0.05f)
                    : (target.xMax + 0.05f) - box.xMin;
                if (past > over) over = past;
            }
            if (over > 0f)
            {
                float dx = pose.FromLeft ? -over : over;
                pose.End.x += dx;
                pose.Rest.x += dx;
            }
            // Phones: the hand stays on the icon's side. Dropping it under the
            // full-width band walks the fingertip onto the LEVEL plate.
            if (TipPill.PhoneField(playW, playH))
            {
                pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, s);
                return pose;
            }
            var plate = TipFrame(playW, playH, safe, "home.poker");
            for (int i = 0; i < 48; i++)
            {
                bool hit = false;
                float low = 0f;
                for (int dip = 0; dip <= 1; dip++)
                {
                    var box = GlovePaintedBox(pose.End, pose.Angle, dh, dip, pose.Mirror);
                    if (box.yMax > low) low = box.yMax;
                    if (plate.width > 2f && box.Overlaps(plate)) hit = true;
                }
                if (!hit || low > bot - 2f) break;
                pose.End.y += 4f;
                pose.Rest.y += 4f;
            }
            pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, s);
            return pose;
        }

        // The sprite hangs past the fingertip, and the press widens it. Place the
        // pivot so the deepest dip touches the target edge, and every frame of
        // the poke (rest, path, dip, settle) stays inside the safe band.
        static bool TryCoachTap(Rect target, bool fromLeft, float playW, float playH, float top, float bot,
            Rect avoid, Rect keep, Rect home, Rect restart, Rect giftX, out CoachTapPose pose, out float bad)
        {
            float s = DeviceFit.Ui(playW, playH);
            MeasureTap(fromLeft, s, 1f, out float pastPress, out float backPress, out float abovePress, out float belowPress);
            MeasureTap(fromLeft, s, 0f, out float pastRest, out float backRest, out float aboveRest, out float belowRest);
            float above = Mathf.Max(abovePress, aboveRest);
            float below = Mathf.Max(belowPress, belowRest);
            float back = Mathf.Max(backPress, backRest);
            float contact = fromLeft ? target.xMin - 0.05f : target.xMax + 0.05f;
            float endX = fromLeft ? contact - pastPress : contact + pastPress;
            float yLo = Mathf.Max(target.yMin, top + above);
            float yHi = Mathf.Min(target.yMax, bot - below);
            bool yOnEdge = yHi >= yLo - 0.01f;
            float y = yOnEdge
                ? Mathf.Clamp(target.center.y, yLo, yHi)
                : Mathf.Clamp(target.center.y, top + above, Mathf.Max(top + above, bot - below));
            var end = new Vector2(endX, y);
            float outward = fromLeft ? endX - back : playW - (endX + back);
            float need = Mathf.Max(0f, pastRest - pastPress);
            bool pokeFits = outward + 0.01f >= need;
            float press = pokeFits
                ? Mathf.Clamp(CoachTapPress(playW, playH), need, Mathf.Max(need, outward))
                : Mathf.Max(0f, outward);
            var rest = end + new Vector2((fromLeft ? -1f : 1f) * press, 0f);
            var glove = PokeBounds(rest, end, fromLeft, s);
            bad = 0f;
            if (glove.xMin < 0f) bad += -glove.xMin;
            if (glove.yMin < top) bad += top - glove.yMin;
            if (glove.xMax > playW) bad += glove.xMax - playW;
            if (glove.yMax > bot) bad += glove.yMax - bot;
            if (bad > 0.01f) bad += 5000f;
            bad += CoachTapOverlap(glove, avoid);
            bad += CoachTapOverlap(glove, keep);
            bad += CoachTapOverlap(glove, home);
            bad += CoachTapOverlap(glove, restart);
            bad += CoachTapOverlap(glove, giftX);
            bad += CoachTapOverlap(glove, target) * 4f;
            if (!yOnEdge || !pokeFits) bad += 1000f;
            pose = new CoachTapPose
            {
                FromLeft = fromLeft,
                Mirror = fromLeft,
                Angle = ClampUpright(fromLeft),
                Rest = rest,
                End = end,
                Glove = glove
            };
            return bad <= 0.5f;
        }

        // Shift the settled fingertip along the edge it already touches until the
        // painted hand, rest and pressed, misses the keepout. X stays put, so the
        // tip does not leave the target's outer edge.
        static bool TrySlideOffKeep(ref CoachTapPose pose, Rect target, Rect avoid, Rect keep,
            Rect home, Rect restart, Rect giftX, float playW, float playH, float top, float bot)
        {
            float s = DeviceFit.Ui(playW, playH);
            if (PaintedHandClear(pose.End, pose.Angle, pose.Mirror, s, playW, top, bot,
                target, avoid, keep, home, restart, giftX))
                return true;
            float step = Mathf.Max(4f, GloveDh(s) * 0.06f);
            var end0 = pose.End;
            var rest0 = pose.Rest;
            for (int i = 1; i <= 18; i++)
            {
                for (int dir = 0; dir < 2; dir++)
                {
                    float dy = (dir == 0 ? -1f : 1f) * step * i;
                    var end = end0 + new Vector2(0f, dy);
                    if (!PaintedHandClear(end, pose.Angle, pose.Mirror, s, playW, top, bot,
                        target, avoid, keep, home, restart, giftX))
                        continue;
                    pose.End = end;
                    pose.Rest = rest0 + new Vector2(0f, dy);
                    pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, s);
                    return true;
                }
            }
            return false;
        }

        static bool PaintedHandClear(Vector2 tip, float ang, bool mirror, float s, float playW, float top, float bot,
            Rect target, Rect avoid, Rect keep, Rect home, Rect restart, Rect giftX)
        {
            float dh = GloveDh(s);
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(tip, ang, dh, dip, mirror);
                if (box.xMin < -0.5f || box.xMax > playW + 0.5f || box.yMin < top - 0.5f || box.yMax > bot + 0.5f)
                    return false;
                if (target.width > 2f && box.Overlaps(target)) return false;
                if (CoachTapOverlap(box, avoid) > 0f) return false;
                if (CoachTapOverlap(box, keep) > 0f) return false;
                if (CoachTapOverlap(box, home) > 0f) return false;
                if (CoachTapOverlap(box, restart) > 0f) return false;
                if (CoachTapOverlap(box, giftX) > 0f) return false;
            }
            return true;
        }

        // Finger points up at the icon from underneath. Used when both sides
        // would sit on a label (the coin row beside Daily).
        static bool TryCoachTapDown(Rect target, float playW, float playH, float top, float bot,
            Rect avoid, Rect keep, Rect home, Rect restart, Rect giftX, out CoachTapPose pose)
        {
            pose = default;
            if (target.width < 4f || target.height < 4f) return false;
            float s = DeviceFit.Ui(playW, playH);
            float dh = GloveDh(s);
            float past = 0f, below = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(Vector2.zero, 0f, dh, dip, false);
                if (-box.yMin > past) past = -box.yMin;
                if (box.yMax > below) below = box.yMax;
            }
            float y = target.yMax + 0.5f + past;
            float x = target.center.x;
            float step = Mathf.Max(4f, dh * 0.06f);
            for (int i = 0; i <= 16; i++)
            {
                var aim = new Vector2(x, y + step * i);
                bool clear = true;
                Rect glove = default;
                for (int dip = 0; dip <= 1 && clear; dip++)
                {
                    var box = GlovePaintedBox(aim, 0f, dh, dip, false);
                    glove = dip == 0 ? box : Encapsulate(glove, box);
                    if (box.xMin < -0.5f || box.xMax > playW + 0.5f || box.yMin < top - 0.5f || box.yMax > bot + 0.5f)
                        clear = false;
                    if (box.Overlaps(target)) clear = false;
                    if (CoachTapOverlap(box, avoid) > 0f) clear = false;
                    if (CoachTapOverlap(box, keep) > 0f) clear = false;
                    if (CoachTapOverlap(box, home) > 0f) clear = false;
                    if (CoachTapOverlap(box, restart) > 0f) clear = false;
                    if (CoachTapOverlap(box, giftX) > 0f) clear = false;
                }
                if (!clear) continue;
                pose = new CoachTapPose
                {
                    FromLeft = false,
                    Mirror = false,
                    Angle = 0f,
                    Rest = aim + new Vector2(0f, Mathf.Min(CoachTapPress(playW, playH), Mathf.Max(0f, bot - (y + below)))),
                    End = aim,
                    Glove = glove
                };
                return true;
            }
            return false;
        }

        static void MeasureTap(bool fromLeft, float s, float dip, out float past, out float back, out float above, out float below)
        {
            var box = TapGloveBox(Vector2.zero, fromLeft, s, dip);
            if (fromLeft)
            {
                past = box.xMax;
                back = -box.xMin;
            }
            else
            {
                past = -box.xMin;
                back = box.xMax;
            }
            above = -box.yMin;
            below = box.yMax;
        }

        // Rest, the press, and the points between them. This is the box the tests clamp.
        static Rect PokeBounds(Vector2 rest, Vector2 end, bool fromLeft, float s)
        {
            var box = TapGloveBox(rest, fromLeft, s, 0f);
            for (int i = 1; i <= 4; i++)
            {
                float dip = i / 4f;
                var pivot = Vector2.Lerp(rest, end, dip);
                box = Encapsulate(box, TapGloveBox(pivot, fromLeft, s, dip));
            }
            return box;
        }

        static Rect Encapsulate(Rect a, Rect b)
        {
            return Rect.MinMaxRect(
                Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
        }

        public static Rect CoachTapFrameBox(Vector2 pivot, bool fromLeft, float dip, float playW, float playH)
        {
            return TapGloveBox(pivot, fromLeft, DeviceFit.Ui(playW, playH), dip);
        }

        static Rect TapGloveBox(Vector2 tip, bool fromLeft, float s, float dip)
        {
            float dh = GloveSize(s);
            GloveSpan(tip, ClampUpright(fromLeft), dh, dip, fromLeft, out float x0, out float y0, out float x1, out float y1);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static float CoachTapOverlap(Rect a, Rect b)
        {
            if (b.width < 2f || b.height < 2f || !a.Overlaps(b)) return 0f;
            float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return Mathf.Max(0f, x) + Mathf.Max(0f, y);
        }

        // dip 0 is the rest, just outside the target. dip 1 is the near edge.
        public static Vector2 CoachTapPoint(Vector2 seat, Rect target, Rect avoid, float dip)
        {
            bool fromLeft = seat.x <= target.center.x;
            var rest = seat + new Vector2((fromLeft ? -1f : 1f) * CoachTapPressPx, 0f);
            var p = Vector2.Lerp(rest, seat, Mathf.Clamp01(dip));
            if (avoid.width > 2f && avoid.height > 2f && avoid.Contains(p) && dip < 0.95f)
                p = seat;
            return p;
        }

        // Fingertip for a Claim or Upgrade label. On the plate, just off the word,
        // on the side the hand approaches from, so the palm and the tip leave the glyphs readable.
        // fromLeft: the hand comes from the left (palm trails left); the tip sits just left of the label.
        public static Vector2 ButtonLabelAim(Rect button, Rect label, bool fromLeft)
        {
            if (button.width < 4f || button.height < 4f) return button.center;
            if (label.width < 4f || label.height < 4f)
            {
                float ix = button.width * 0.16f;
                float iy = button.height * 0.22f;
                label = new Rect(button.x + ix, button.y + iy, Mathf.Max(4f, button.width - ix * 2f), Mathf.Max(4f, button.height - iy * 2f));
            }
            float gap = Mathf.Max(4f, label.height * 0.12f);
            float x = fromLeft ? label.xMin - gap : label.xMax + gap;
            float y = label.center.y;
            float inset = Mathf.Max(4f, button.height * 0.10f);
            float x0 = button.xMin + inset;
            float x1 = button.xMax - inset;
            float y0 = button.yMin + inset;
            float y1 = button.yMax - inset;
            if (x1 < x0) x = button.center.x;
            else x = Mathf.Clamp(x, x0, x1);
            if (y1 < y0) y = button.center.y;
            else y = Mathf.Clamp(y, y0, y1);
            return new Vector2(x, y);
        }

        // A point inside the real control at fractions of its rect (0,0 = top-left). For a
        // button whose art body is not centred in its square. The fingertip lands here.
        static Vector2 GloveTargetAt(Rect r, float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);

        // Poker rail button (fx_poker): the front card of the fan sits right of centre and
        // the coin dish fills the bottom, so the fingertip aims a touch right of and below
        // the hit rect's centre, on the card fan itself.
        public const float PokerGloveU = 0.56f;
        public const float PokerGloveV = 0.80f; // b118: low on the button (the coin dish), so the hand stays under the coin row
        // Unlock glove only. The first seat moved 4 pt right and still stopped
        // short of the cards: about 16 pt more on a 402 phone, scaled across
        // 360/412, and 41 px more on the iPad 820 pillar.
        public const float UnlockGloveNudgePt = 4f;
        public const float UnlockGlovePhoneExtraPt = 16f;
        public const float UnlockGloveIpadExtraPx = 41f;

        public static float UnlockGloveNudgeX(float playW, float playH)
        {
            int k = TipPill.PointScale(playW, playH);
            if (k < 1) k = 1;
            if (!TipPill.PhoneField(playW, playH))
                return (UnlockGloveNudgePt + UnlockGloveIpadExtraPx) * k;
            float phone = playW / k;
            float extra = UnlockGlovePhoneExtraPt * (phone / 402f);
            return (UnlockGloveNudgePt + extra) * k;
        }

        // Phone unlock tip only. +10 pt lifts the drawn home.poker plate so
        // "Tap poker to bet." clears the bottom safe inset. iPad stays put.
        public const float UnlockTipLiftPt = 10f;

        public static float UnlockTipLiftY(float playW, float playH)
        {
            if (!TipPill.PhoneField(playW, playH)) return 0f;
            int k = TipPill.PointScale(playW, playH);
            if (k < 1) k = 1;
            return UnlockTipLiftPt * k;
        }
        // b118 (Brandon): the coins line's hand rides in from the LEFT at a height where neither the hand nor its
        // tap arc reaches the coin balance or the piggy above the poker button. Perch lift is how far the perch sits
        // ABOVE the fingertip (negative = below). rowBottom is the lowest edge of the balance / piggy row.
        public static float PokerGlovePerchLift(float aimY, float rowBottom, float s)
        {
            float above = Mathf.Max(GloveAbove(ClampUpright(true), s, true, 0f), GloveAbove(ClampUpright(true), s, true, 1f));
            float perchY = rowBottom + 6f * s + above + GloveArch(s);
            float lift = aimY - perchY;
            return Mathf.Min(lift, GloveRise(s));
        }

        // Air between the coins tip and the glove. The plate moves under the whole path;
        // this is only the gap once that split is made.
        public static float PokerTipClearGap(float s) => CaptionGloveMargin * (s > 0.01f ? s : 1f);

        // How far a right-pointing poker hand reaches past its fingertip (GUI y down).
        public static void PokerPointingReach(float s, out float above, out float below)
        {
            if (s < 0.2f) s = 0.2f;
            GloveSpan(Vector2.zero, ClampUpright(true), GloveDh(s), 0f, true, out _, out float y0, out _, out float y1);
            above = y0 < 0f ? -y0 : 0f;
            below = y1 > 0f ? y1 : 0f;
        }

        // Perch the coins glove actually uses. No coin row: the shared rise, which sits above the aim.
        public static float PokerGlovePerchY(float aimY, float coinRowBottom, float s)
        {
            if (float.IsNaN(coinRowBottom) || float.IsNegativeInfinity(coinRowBottom))
                return aimY - GloveRise(s);
            return aimY - PokerGlovePerchLift(aimY, coinRowBottom, s);
        }

        // Vertical corridor of the pointing-right hand from the perch, through the tap arc, to the aim.
        // Top is the highest pixel (smallest GUI y). Bottom is the lowest (largest GUI y).
        public static void PokerGlovePathExtent(float aimY, float coinRowBottom, float s, out float top, out float bottom)
        {
            PokerPointingReach(s, out float above, out float below);
            float perchY = PokerGlovePerchY(aimY, coinRowBottom, s);
            float high = perchY < aimY ? perchY : aimY;
            float low = perchY > aimY ? perchY : aimY;
            float apex = high - GloveArch(s);
            // The arc is a quadratic inside the hull of perch, apex, and aim, so the pivot
            // never goes below the lower endpoint or above the apex.
            top = apex - above;
            bottom = low + below;
        }

        public static float PokerGlovePathBottom(float aimY, float coinRowBottom, float s)
        {
            PokerGlovePathExtent(aimY, coinRowBottom, s, out _, out float bottom);
            return bottom;
        }

        // Pivot samples along that arc (perch, bow, aim). Tests judge the whole motion, not one frame.
        public static int PokerGlovePathPivots(float aimY, float coinRowBottom, float s, float[] ys)
        {
            if (ys == null || ys.Length < 1) return 0;
            float perchY = PokerGlovePerchY(aimY, coinRowBottom, s);
            float high = perchY < aimY ? perchY : aimY;
            float apex = high - GloveArch(s);
            int n = ys.Length < 5 ? ys.Length : 5;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 1f : i / (float)(n - 1);
                float u = 1f - t;
                ys[i] = perchY * (u * u) + apex * (2f * u * t) + aimY * (t * t);
            }
            return n;
        }

        // Full-width coins tip. `pathBottom` is the lowest pixel of the glove path.
        // The band stays under that path. A short screen may run it over the LEVEL face;
        // it is not pulled back up onto the finger.
        public static float PokerTipBandY(float pathBottom, float bandH, float minTop, float safeBottom, float gap)
        {
            if (gap < 0f) gap = 0f;
            if (bandH < 1f) bandH = 1f;
            float floor = pathBottom + gap;
            float y = floor > minTop ? floor : minTop;
            if (y + bandH > safeBottom)
            {
                float pinned = safeBottom - bandH;
                if (pinned < floor) pinned = floor;
                y = pinned;
            }
            return y;
        }

        // Drawn poker hand, fingertip on the pivot, pointing right. Same quad DrawGloveAt paints.
        public static Rect PokerDrawnHand(Vector2 pivot, float s)
        {
            if (s < 0.2f) s = 0.2f;
            GloveSpan(pivot, ClampUpright(true), GloveDh(s), 0f, true, out float x0, out float y0, out float x1, out float y1);
            return new Rect(x0, y0, Mathf.Max(1f, x1 - x0), Mathf.Max(1f, y1 - y0));
        }

        // Right-rail button. The hand enters from the left and points right.
        public const bool PokerGloveFromLeft = true;

        // Same point as GloveTarget. Callers that still say TopTouch share it.
        static Vector2 TopTouch(Rect r) => GloveTarget(r);

        // Body of a bird quad that was actually drawn. Pass that rect, not the
        // sheet's empty margin. The fingertip wants its center.
        static Vector2 BodyTouch(Rect drawn) => GloveTarget(drawn);

        // Rest, ease in, hold on the bird, ease out, short rest.
        // 0.22+0.14+0.36+0.14+0.10 = 0.96s. The hold is the part a player can see.
        const float TapHover = 0.22f;
        const float TapPress = 0.14f;
        const float TapHold = 0.36f;
        const float TapLift = 0.14f;
        const float TapPause = 0.10f;
        const float TapCycle = TapHover + TapPress + TapHold + TapLift + TapPause;
        // Tap hides the hand. The next step brings it back at the arc start.
        const float GloveFadeOutDur = 0.16f;
        const float GloveFadeInDur = 0.18f;
        const int RipplePool = 4;
        const float RippleLife = 0.46f;
        // Wing-up opaque extent of the 1536 flap sheet at 220 ppu, BirdScale 0.42,
        // mood scale ≤ 1.07, plus the selection rim. The hop span is added on top.
        const float LiftHead = 1.62f;
        const float LiftFoot = 0.95f;
        const float LiftHalfW = 1.28f;

        bool _coach;
        bool _adHand;
        bool _hiveIntro;
        bool _hiveIntroLive;
        bool _hiveIntroSaw;
        bool _pokerIntro;
        bool _pokerIntroLive;
        bool _pokerIntroSaw;
        bool _dailyIntro;
        bool _dailyIntroLive;
        bool _dailyIntroSaw;
        // True once this session has seen NextPlay still on level 1. That unlock slides
        // the gift in. A save that already cleared level 1 leaves this false.
        bool _dailyRailLocked;
        bool _dailyGloveOnClaim;
        bool _leafIntro;
        float _leafSeen;
        // Screen rect of the leafy branches, so the caption can sit off them.
        // _leafSeatKeep is the rect the latched plate was cleared against.
        bool _leafKeepOn;
        Rect _leafKeep;
        bool _leafSeatOn;
        Rect _leafSeatKeep;
        readonly List<SpriteRenderer> _leafMark = new List<SpriteRenderer>(24);
        int _pestCue;
        int _tutorPause;
        bool _hiveLevelCue;
        bool _hiveLevelLive;
        float _pestCueUntil;
        // Bee and lightning plate deadline. GateNow is wall time minus ads.
        // PlayClock drops frames over 0.5s and stands still while the garden is
        // paused, and the paused tick never reads _pestCueUntil, so those plates
        // stayed up. -1 while neither plate is showing. A new BeginPestCue restarts it.
        float _firePlateUntil = -1f;
        float _pestNext;
        int _pestSlot = -1;
        bool _hivePopping;
        float _hivePop;
        float _hivePopMul = 1f;
        int _coachMoves;
        int _coachFrom = -1, _coachTo = -1;
        float _coachFade;
        int _tipFrame = -1;
        string _tipLast;
        float _tipLastFade;
        string _tipLastSpot;
        float _tipOut;
        bool _tipTail;
        float _coachGiftUntil = -1f;
        // Board-reset vs tutorial. See CoachResetGuard.
        CoachResetGuard _coachReset;
        CoachResetVerb _coachResetVerb;
        bool _coachResetWant;
        // Gift caption only: the next frames fade in from 0 instead of the countdown.
        bool _coachResumeFade;

        bool _cueHand;
        bool _cueForce;
        bool _cueFreeze;
        bool _cueGift;
        int _cueBranch = -1;
        string _cueLine;
        // Survives CoachClearCue, which nulls _cueLine every coach frame and then sets it again.
        string _cueSpoken;
        Vector2 _cueAimGui;
        Vector2 _cueHoleGui;
        float _cueHolePx;

        bool _gloveVis;
        bool _gloveReady;
        Vector2 _gloveTip;
        // b124: a caller may seat the angled glove's entry point (poker Back rises from just below the medal).
        Vector2 _gloveEntryOverride;
        bool _gloveEntryOverrideOn;
        // Poker Back: once the fingertip reaches the medal it stays there, inside the hitbox.
        bool _pokerBackGloveHeld;
        Vector2 _gloveVel;
        Vector2 _gloveAway;
        float _gloveAng;
        float _gloveAngVel;
        float _gloveWiggle;
        float _gloveShownAng;
        float _gloveApproach = float.NaN;
        float _glovePerchLift = float.NaN;
        bool _gloveFromLeft;
        // While set, CoachAimAway's gap reaches past this rect so the palm misses it.
        // Cleared at the start of every CoachPlace. Daily claim sets the frame.
        // The Watch lesson sets the button.
        Rect _gloveKeepOff;
        // Rail / icon-column targets: the hand enters from the side AWAY from that
        // column (left hand from the left for a right-hand icon). Set by the lesson that
        // poses, cleared at the top of every CoachPlace.
        bool _gloveInward;
        bool _glovePosing;
        // Set at the start of CoachPlace. A new sentence waits for this frame's
        // pose before it latches, so the seat is not taken against last step's hand.
        int _glovePoseFrame = -1;
        Vector2 _gloveShown;
        Vector2 _gloveRest;
        float _gloveRestAng;
        float _glovePhase;
        float _gloveDip;
        bool _tapSent;
        int _gloveBranch = -1;
        bool _gloveMirror;
        // One veil for every lesson glove, including the home avatar.
        enum TutorGloveAct { None, Reappear, Live, FadeOutOnTap, Hidden }
        int _gloveHidStep = -1;
        float _gloveHidAt;
        // Step that started the fade, and a dismiss that landed while it ran.
        // The fade must not arm a return after the lesson has already moved.
        int _gloveFadeStep = -1;
        bool _gloveFadeDismissed;
        const float GloveReturnSec = 0.9f;
        public static int GloveReturns;
        TutorGloveAct _gloveAct;
        float _gloveAlpha;
        float _gloveFadeFrom;
        float _gloveActT;
        bool _gloveLockOn;
        bool _gloveSettled;
        bool _gloveRouted;
        Rect _lessonWoodGui;
        // b88: approach heading, committed in GloveLockPose before the first pixel.
        // Draw reads these and does not re-aim. Cleared with the veil.
        bool _gloveFaceOn;
        float _gloveFaceAng;
        bool _gloveFaceMirror;
        bool _gloveHoldPose;
        float _gloveHoldDip;
        Vector2 _gloveLockAim;
        Vector2 _gloveStepAim;
        string _gloveStepLine;
        int _gloveStepBranch = -1;
        bool _gloveStepFromLeft;
        float _gloveStepApproach = float.NaN;
        int _gloveClaimFrame = -1;
        bool _coachTapOn;
        int _coachTapFrame = -1;
        Vector2 _coachTapSeat;
        Vector2 _coachTapPoint;
        // What the posing step calls a valid tap. Rect is GUI, y down.
        // Hit, when set, is screen space (y up), same as Pressed, and wins over the rect.
        // Armed only while that step is actually posing, so a stale target cannot fire.
        Rect _gloveTapRect;
        bool _gloveTapRectOn;
        System.Func<Vector2, bool> _gloveTapHit;
        int _gloveTapFrame = -1;
        int _glovePestKind;
        System.Func<Vector2, bool> _fnVipTap, _fnCueTap, _fnPestTap, _fnAdoptTap;
        bool _restVis;
        bool _restMirror;
        Vector2 _restShown;
        float _restAng;
        Vector2 _restTip;
        Vector2 _restAim;
        Vector2 _restAway;
        float _restTravelHi;
        float _coachGlowKick;
        Vector3 _cueAimWorld;
        SpriteRenderer _coachGlow;
        SpriteRenderer[] _ripples;
        float[] _rippleAge;
        bool _holdRuleForLesson;
        // Lesson that was up when Restart began. -1 if none. The caption is not this.
        int _restartFrom = -1;
        bool _coachLineHeld;
        float _coachLineHold;
        float _coachLineHoldX;
        bool _coachHoldXOn;
        string _coachLineFor;
        // Tutorial plate, stored on the first draw of a step. Not the splash nudge latch.
        bool _tutorSeatOn;
        float _tutorSeatX;
        float _tutorSeatY;
        string _tutorSeatFor;
        // Last painted tutorial plate (text plus the soft corner). Not a seat latch.
        Rect _tutorPlate;
        int _tutorPlateFrame = -1;
        bool _tutorPlateOn;
        // Lowest GUI y the arc apex may use. NaN keeps the full arch.
        float _gloveApexMinY = float.NaN;
        ScreenBox[] _blocks;
        int _blockN;

        struct ScreenBox
        {
            public float X0, Y0, X1, Y1;
        }

        // A live level-1 coach goes back to the first hop. CoachBegin is not on
        // the Restart path. SnapRound and its landing both call this so a guided
        // hop cannot stay counted while the board is restored.
        void ResetLiveCoachStep()
        {
            if (!_coach) return;
            _coachMoves = 0;
            _coachFrom = -1;
            _coachTo = -1;
            _cueSpoken = null;
        }

        void CoachBegin(int index)
        {
            _coach = index == 0 && PlayerPrefs.GetInt(CoachKey, 0) == 0;
            _coachMoves = 0;
            _coachFade = 0f;
            _coachGiftUntil = -1f;
            _coachFrom = -1;
            _coachTo = -1;
            _gloveReady = false;
            _gloveWiggle = 0f;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _gloveBranch = -1;
            _gloveMirror = false;
            _restVis = false;
            _restMirror = false;
            _coachGlowKick = 0f;
            _coachLineHeld = false;
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueLine = null;
            _cueSpoken = null;
            _cueBranch = -1;
            _gloveVis = false;
            DropGlovePress();
            GloveVeilReset();
            _adHand = false;
            _pestCue = 0;
            _pestCueUntil = 0f;
            _firePlateUntil = -1f;
            _pestNext = 0f;
            _pestSlot = -1;
            if (!_coach) CoachRelease();
            else
            {
                CoachHideGlow();
                CoachHideRipples();
            }
        }

        // Called after every successful move.
        void CoachMoved(int from, int to, int collects)
        {
            if (!_coach) return;
            bool ownIdea = _coachFrom >= 0 && (from != _coachFrom || to != _coachTo);
            _coachMoves++;
            if (ownIdea || collects > 0 || _coachMoves >= 2) CoachDone();
        }

        void CoachDone()
        {
            if (!_coach) return;
            _coach = false;
            _holdRuleForLesson = false;
            PlayerPrefs.SetInt(CoachKey, 1);
            if (PlayerPrefs.GetInt(CoachGiftKey, 0) == 0 && GiftBranch() >= 0)
            {
                _coachGiftUntil = PlayClock.Now + GiftHintSeconds;
                PlayerPrefs.SetInt(CoachGiftKey, 1);
            }
            PlayerPrefs.Save();
            NoteLessonDismiss(CoachStep.CoachPlace);
            // Step 2's finger must not keep eating releases after the lesson.
            HideCoachTap();
            _gloveTapRect = default;
            _gloveTapRectOn = false;
            _gloveTapHit = null;
            _gloveTapFrame = -1;
            _gloveBody = default;
            _gloveBodyFrame = -10;
            _gloveVis = false;
        }

        // Build 89. Last hops, so a take-back is not counted as a real move.
        readonly HopTrail _hopTrail = new HopTrail();
        // One gift nudge per stuck spell. A real move re-arms it.
        bool _deadEndNudged;

        void ResetHopTrail()
        {
            _hopTrail.Reset();
            _deadEndNudged = false;
        }

        // True when the player has no real move, or keeps hopping one flock
        // back and forth. CheckOver ices the first case on its own.
        bool DeadEndStuck() => _hopTrail.Stuck(_board);

        // Build 89. Stuck: the gift glove and glow point at the locked ad
        // branch again, whatever the once-per-install tutorial flag says. It
        // only points at an offer that is already there and never plays an ad.
        // With no gift left, the ice card is the way out.
        void DeadEndNudge()
        {
            if (_coach || _won || _board == null) return;
            if (!DeadEndStuck())
            {
                _deadEndNudged = false;
                return;
            }
            if (_deadEndNudged || PlayClock.Now < _coachGiftUntil) return;
            if (GiftBranch() < 0) return;
            _deadEndNudged = true;
            _coachGiftUntil = PlayClock.Now + GiftHintSeconds;
            _coachResumeFade = true;
            Debug.Log("[deadend] gift nudge (" + (_hopTrail.BackAndForth ? "back and forth" : "no real move") + ")");
        }

        int GiftBranch()
        {
            if (_board == null) return -1;
            for (int i = 0; i < _board.Branches.Count; i++)
                if (_board.Branches[i].AdLocked) return i;
            return -1;
        }

        // The other locked gift. -1 when this hint has only one reward branch.
        int OtherGiftBranch(int branch)
        {
            if (_board == null || branch < 0) return -1;
            int other = -1;
            for (int i = 0; i < _board.Branches.Count; i++)
            {
                if (i == branch) continue;
                var st = _board.Branches[i];
                if (st == null || !st.IsBonus || st.Broken || !st.AdLocked) continue;
                other = i;
            }
            return other;
        }

        // The usable extra limb on the left (ordinal 0). A locked sign is a reward
        // branch, so this is never the two-sign pair.
        bool LeftOpenBonus(int branch)
        {
            if (_board == null || (uint)branch >= (uint)_board.Branches.Count) return false;
            var st = _board.Branches[branch];
            if (st == null || !st.IsBonus || st.Broken || st.AdLocked) return false;
            int ord = BonusBranches.Ordinal(_board, branch);
            return ord < 0 || (ord & 1) == 0;
        }

        // The first visible limb with a run of 2+ of one colour, and a limb holding exactly one bird of that
        // colour to hop onto (Dawn Garden: branch 0, RRR, onto branch 5, the lone red).
        public static bool Level1First(Board b, System.Func<int, bool> locked, System.Func<int, bool> giftLocked, out int from, out int to)
        {
            from = -1; to = -1;
            if (b == null) return false;
            for (int a = 0; a < b.Branches.Count; a++)
            {
                if (!b.CanPick(a) || locked(a) || giftLocked(a) || b.Branches[a].IsBonus) continue;
                if (b.Branches[a].TipRun() < 2) continue;
                for (int c = 0; c < b.Branches.Count; c++)
                {
                    if (c == a || locked(c) || giftLocked(c) || b.Branches[c].Birds.Count != 1) continue;
                    if (!b.CanMove(a, c, out _)) continue;
                    from = a; to = c; return true;
                }
                return false;
            }
            return false;
        }

        bool CoachPick(out int from, out int to)
        {
            from = -1; to = -1;
            int fallFrom = -1, fallTo = -1;
            // b98 (Brandon): Level 1 step 1 starts with the TOP branch's top birds (the three reds, top-left),
            // then hops them onto the lone red. Step 2 (the generic pick below) then takes the red tip of the
            // mixed limb onto that stack, which completes the red set. See Level1First.
            if (_coachMoves == 0 && Level1First(_board, Locked, GiftLocked, out from, out to)) return true;
            // First lesson: a single bird hops onto a matching bird.
            if (_coachMoves == 0)
                for (int a1 = 0; a1 < _board.Branches.Count; a1++)
                {
                    if (!_board.CanPick(a1) || Locked(a1) || GiftLocked(a1) || _board.Branches[a1].TipRun() != 1) continue;
                    for (int b1 = 0; b1 < _board.Branches.Count; b1++)
                    {
                        if (b1 == a1 || Locked(b1) || GiftLocked(b1) || _board.Branches[b1].Birds.Count != 1) continue;
                        if (!_board.CanMove(a1, b1, out _)) continue;
                        from = a1; to = b1; return true;
                    }
                }
            for (int a = 0; a < _board.Branches.Count; a++)
            {
                if (!_board.CanPick(a) || Locked(a) || GiftLocked(a)) continue;
                for (int b = 0; b < _board.Branches.Count; b++)
                {
                    if (b == a || Locked(b) || GiftLocked(b)) continue;
                    if (!_board.CanMove(a, b, out _)) continue;
                    // Prefer joining a matching color over dropping on an empty branch.
                    if (!_board.Branches[b].Empty) { from = a; to = b; return true; }
                    if (fallFrom < 0) { fallFrom = a; fallTo = b; }
                }
            }
            from = fallFrom; to = fallTo;
            return from >= 0;
        }

        void CoachClearCue()
        {
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueLine = null;
            _cueBranch = -1;
            _gloveVis = false;
        }

        // Same-frame hide. SnapRound and the splash set this before the glove draws.
        void CoachHideNow()
        {
            _coachFade = 0f;
            _gloveReady = false;
            _gloveWiggle = 0f;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _gloveApproach = float.NaN;
            _gloveBranch = -1;
            _gloveMirror = false;
            _restVis = false;
            _restMirror = false;
            _coachGlowKick = 0f;
            _coachLineHeld = false;
            _cueSpoken = null;
            GloveVeilReset();
            CoachClearCue();
            DropGlovePress();
            ClearSwallowedGlove();
            CoachHideGlow();
            CoachHideRipples();
            _pestCue = 0;
            _pestCueUntil = 0f;
            _firePlateUntil = -1f;
            _pestSlot = -1;
        }

        // Parade in flight, or the landing frame that must stay dark.
        bool CoachResetHolds() =>
            _coachReset.Flying || CoachResetGuard.BlocksDraw(_coachResetVerb);

        // Steps the reset keeps and shows again from the start: the garden coach,
        // the bonus-branch hint, the leaf lesson, and the level-bee lesson.
        // A pest cue and the watch-ad glove are dropped (their subject is gone)
        // and re-arm at the next natural trigger. Same split HealInterruptedTutorials
        // uses when a lesson's screen is gone.
        bool ResumableCoachStep()
        {
            bool garden = _coach || _cueGift || _leafIntro || _hiveLevelLive;
            if (_pestCue != 0 && !garden) return false;
            if (_adHand && !garden && _pestCue == 0) return false;
            if (garden) return true;
            if (_coachFade > 0.02f) return true;
            if (!string.IsNullOrEmpty(_cueLine)
                && _cueLine != AdHandLine
                && _cueLine != SparrowIntroLine
                && _cueLine != HawkIntroLine
                && _cueLine != BeeIntroLine
                && _cueLine != OstrichIntroLine
                && _cueLine != FireIntroLine)
                return true;
            if (_gloveAct == TutorGloveAct.FadeOutOnTap || _gloveAct == TutorGloveAct.Reappear)
                return true;
            if (_gloveVis && _gloveAlpha > 0.03f) return true;
            return false;
        }

        // A lesson that is not up yet but would arm if the parade were not in the way.
        bool CoachArmDue()
        {
            if (_hiveLevelCue && !_hiveLevelLive && !_coach && !_leafIntro && !_cueGift && _pestCue == 0)
                return true;
            if (_pestCue == 0 && !_coach && !_leafIntro && !_cueGift && !_hiveLevelLive && !_adHand
                && PlayClock.Now >= _coachGiftUntil
                && (SparrowDue() || HawkDue() || BeeDue() || FireDue()))
                return true;
            return false;
        }

        CoachFadePhase CoachFadeNow()
        {
            if (_gloveAct == TutorGloveAct.FadeOutOnTap) return CoachFadePhase.Out;
            if (_cueGift && _coachFade > 0.02f && _coachFade < 0.98f
                && PlayClock.Now >= _coachGiftUntil - 0.5f)
                return CoachFadePhase.Out;
            if (_gloveAct == TutorGloveAct.Reappear) return CoachFadePhase.In;
            if (_coachFade <= 0.02f) return CoachFadePhase.None;
            if (_coachFade >= 0.98f) return CoachFadePhase.Held;
            return CoachFadePhase.In;
        }

        // resetEdge on the frame a reset starts (and on a second tap during the first).
        // landedEdge once the formation has finished landing.
        void TickCoachReset(bool resetEdge, bool landedEdge)
        {
            bool showing = ResumableCoachStep();
            var fade = showing ? CoachFadeNow() : CoachFadePhase.None;
            bool want = _coachResetWant || (!showing && CoachArmDue());
            _coachResetWant = false;
            _coachResetVerb = _coachReset.Tick(resetEdge, _restarting, landedEdge, showing, want, fade);
            if (resetEdge || CoachResetGuard.BlocksDraw(_coachResetVerb))
                CutCoachDraw();
            if ((_coachResetVerb & CoachResetVerb.Resume) != 0)
                FreshCoachResume();
        }

        // Alpha 0 this frame. No fade-out, no stale plate. Lesson flags that resume stay.
        void CutCoachDraw()
        {
            bool garden = _coach || _cueGift || _leafIntro || _hiveLevelLive;
            if (_pestCue != 0 && !garden) PestIntroHide();
            if (_adHand && !garden && _pestCue == 0)
            {
                // A reset cut is not a tap. DismissAdHand would arm the guard
                // and the next Restart press would be swallowed.
                DropAdHand(false);
                if (_cueLine == AdHandLine)
                {
                    _cueLine = null;
                    _cueSpoken = null;
                    _cueHand = false;
                }
            }
            _coachFade = 0f;
            _gloveVis = false;
            DropGlovePress();
            _restVis = false;
            GloveVeilReset();
            _tutorSeatOn = false;
            _tutorPlateOn = false;
            _tutorPlateFrame = -1;
            _coachLineHeld = false;
            _coachHoldXOn = false;
            _leafKeepOn = false;
            _leafSeatOn = false;
            CoachHideGlow();
            CoachHideRipples();
        }

        // Landing: the interrupted step's caption is set once and fades in from 0.
        // The bonus hint restarts its whole window so the fade-out tail cannot flash.
        // Restart dropped the tip. The first-garden lesson comes back as step 1.
        // A Crowns or Nice line that was up, or still due, does not return.
        void SettleRestartLesson()
        {
            _ruleTip = RuleTip.None;
            _ruleHeld = 0f;
            _ruleEatGesture = false;
            _ruleTurned = false;
            _cueLine = null;
            _cueSpoken = null;
            bool level1 = LevelData.DisplayNumber == 1;
            if (PlayerPrefs.GetInt(CoachKey, 0) != 0 && !level1) return;
            if (!level1) return;
            // Crowns or Nice may still be up, or already gone a few seconds
            // after the fifth red. Either way it does not come back over step 1.
            _holdRuleForLesson = true;
            _coach = true;
            _coachMoves = 0;
            _coachFrom = -1;
            _coachTo = -1;
            _coachReset = default;
            _coachResetVerb = CoachResetVerb.None;
            _coachResetWant = false;
            _cueHand = true;
            _cueForce = true;
            _cueLine = "Tap a branch to pick up its top birds.";
            _cueSpoken = _cueLine;
            _gloveVis = true;
            _gloveReady = true;
            _coachFade = 1f;
            if (!CoachPick(out int from, out int to) && !Level1First(_board, Locked, GiftLocked, out from, out to))
                return;
            _coachFrom = from;
            _coachTo = to;
            _cueBranch = from;
        }

        LessonRestart.Marks LessonMarksNow()
        {
            return new LessonRestart.Marks
            {
                Rule = _ruleTip,
                Coach = _coach,
                Pest = _pestCue,
                Leaf = _leafIntro,
                HiveGarden = _hiveLevelLive,
                HiveHome = _hiveIntroLive,
                Gift = _cueGift,
                BadgerLesson = _bgLessonLive,
                BadgerGuide = _bgCoachFight,
                BadgerPower = _bgPowerGuideOn,
                BreakFree = _bgBreakFreeOn,
                Album = _albumTutorOn,
                Upgrade = _upgradeTutorOn,
                Daily = _dailyIntroLive,
                Adopt = _adoptLive,
                PokerIntro = _pokerIntroLive,
                PokerTable = _pokerPageOn,
                PokerDeal = _pokerDealHint,
                PokerBack = _pokerBackGloveHeld,
                AdHand = _adHand,
                Vip = _welcomeOpen || _welcomeGlove,
                RestartAsk = (int)_restartAsk,
            };
        }

        // Read before the caption is cleared. A second Restart during the parade keeps the first read.
        void NoteRestartLesson()
        {
            if (_restarting) return;
            var stage = LessonRestart.Identify(LessonMarksNow());
            _restartFrom = stage == LessonRestart.Stage.None ? -1 : (int)stage;
        }

        // Drop the plate and the pause without marking the lesson seen.
        // DismissRuleTip would finish Crowns or Nice, and the fresh board would
        // then raise whichever other tip was still due.
        void SuspendCaptionForRestart()
        {
            _ruleTip = RuleTip.None;
            _ruleHeld = 0f;
            _ruleEatGesture = false;
            _ruleTurned = false;
            _cueLine = null;
            _cueSpoken = null;
            _cueHand = false;
            _cueForce = false;
            _gloveVis = false;
            DropGlovePress();
            // The parade yields inside one editor frame. Drop the hop stamp here,
            // not in DropGlovePress: that runs before the same-frame hop check,
            // and clearing it there lets a second hop through on a HUD release.
            _gloveTookFrame = -1;
            _tutorSeatOn = false;
            _tutorPlateOn = false;
            _coachLineHeld = false;
            _coachHoldXOn = false;
            ReleaseTutorPause();
        }

        void ClearRestartLessons()
        {
            _ruleTip = RuleTip.None;
            _ruleHeld = 0f;
            _ruleEatGesture = false;
            _ruleTurned = false;
            _holdRuleForLesson = false;
            _pestCue = 0;
            _leafIntro = false;
            _hiveLevelLive = false;
            _hiveIntroLive = false;
            _cueGift = false;
            _bgLessonLive = false;
            _bgLessonStep = 0;
            _bgCoachFight = false;
            _bgPowerGuideOn = false;
            _bgBreakFreeOn = false;
            _albumTutorOn = false;
            _albumTutorStep = 0;
            _upgradeTutorOn = false;
            _dailyIntroLive = false;
            _dailyOpen = false;
            _adoptLive = false;
            _adoptStep = AdoptStep.Off;
            _pokerIntroLive = false;
            _pokerPageOn = false;
            _pokerDealHint = false;
            _pokerBackGloveHeld = false;
            _adHand = false;
            _welcomeOpen = false;
            _welcomeGlove = false;
            _coach = false;
            _coachMoves = 0;
            _sel = -1;
            _restartAsk = RestartAsk.None;
            _cueLine = null;
            _cueSpoken = null;
            _cueHand = false;
            _cueForce = false;
            _gloveVis = false;
            _gloveReady = false;
            DropGlovePress();
            _tutorSeatOn = false;
            _coachLineHeld = false;
        }

        // Flags only. The caption may still be the previous lesson's line.
        void SeatRestartStage(LessonRestart.Stage stage)
        {
            ClearRestartLessons();
            switch (stage)
            {
                case LessonRestart.Stage.Garden: _coach = true; break;
                case LessonRestart.Stage.Crowns: _ruleTip = RuleTip.Kit; break;
                case LessonRestart.Stage.Nice: _ruleTip = RuleTip.Feeder; break;
                case LessonRestart.Stage.Sleep: _ruleTip = RuleTip.Sleep; break;
                case LessonRestart.Stage.Sparrow: _pestCue = PestCueSparrow; break;
                case LessonRestart.Stage.Hawk: _pestCue = PestCueHawk; break;
                case LessonRestart.Stage.Bee: _pestCue = PestCueBee; break;
                case LessonRestart.Stage.Ostrich: _pestCue = PestCueOstrich; break;
                case LessonRestart.Stage.Fire: _pestCue = PestCueFire; break;
                case LessonRestart.Stage.Leaf: _leafIntro = true; break;
                case LessonRestart.Stage.HiveGarden: _hiveLevelLive = true; break;
                case LessonRestart.Stage.HiveHome: _hiveIntroLive = true; break;
                case LessonRestart.Stage.Gift: _cueGift = stage == LessonRestart.Stage.Gift; break;
                case LessonRestart.Stage.BadgerLesson: _bgLessonLive = true; break;
                case LessonRestart.Stage.BadgerGuide: _bgCoachFight = true; break;
                case LessonRestart.Stage.BadgerPower: _bgPowerGuideOn = true; break;
                case LessonRestart.Stage.BreakFree: _bgBreakFreeOn = true; break;
                case LessonRestart.Stage.Album: _albumTutorOn = true; break;
                case LessonRestart.Stage.Upgrade: _upgradeTutorOn = true; break;
                case LessonRestart.Stage.Daily: _dailyIntroLive = true; break;
                case LessonRestart.Stage.Adopt: _adoptLive = true; break;
                case LessonRestart.Stage.PokerIntro: _pokerIntroLive = true; break;
                case LessonRestart.Stage.PokerTable: _pokerPageOn = true; break;
                case LessonRestart.Stage.PokerDeal: _pokerDealHint = true; break;
                case LessonRestart.Stage.PokerBack: _pokerBackGloveHeld = true; break;
                case LessonRestart.Stage.AdHand: _adHand = true; break;
                case LessonRestart.Stage.Vip: _welcomeGlove = true; break;
                case LessonRestart.Stage.RestartAsk: _restartAsk = RestartAsk.Sure; break;
            }
        }

        void ArmRestartStep1(LessonRestart.Stage stage)
        {
            if (stage == LessonRestart.Stage.None)
            {
                _cueLine = null;
                _cueSpoken = null;
                _gloveVis = false;
                _cueHand = false;
                return;
            }
            _coachReset = default;
            _coachResetVerb = CoachResetVerb.None;
            _coachResetWant = false;
            var first = LessonRestart.Step1(stage);
            SeatRestartStage(stage);
            if (stage == LessonRestart.Stage.Garden)
            {
                _coachMoves = 0;
                _coachFrom = -1;
                _coachTo = -1;
                _sel = -1;
            }
            else if (stage == LessonRestart.Stage.BadgerLesson)
                _bgLessonStep = 0;
            else if (stage == LessonRestart.Stage.Album)
                _albumTutorStep = 0;
            else if (stage == LessonRestart.Stage.Daily)
                _dailyOpen = false;
            else if (stage == LessonRestart.Stage.Adopt)
                _adoptStep = AdoptStep.Fly;
            else if (stage == LessonRestart.Stage.Crowns)
            {
                ShowRuleTip(RuleTip.Kit);
                return;
            }
            else if (stage == LessonRestart.Stage.Nice)
            {
                ShowRuleTip(RuleTip.Feeder);
                return;
            }
            else if (stage == LessonRestart.Stage.Sleep)
            {
                ShowRuleTip(RuleTip.Sleep);
                return;
            }
            bool glove = LessonRestart.ArmsGlove(first);
            _cueLine = CoachTap.Caption(first);
            _cueSpoken = _cueLine;
            _coachFade = 1f;
            _cueHand = glove;
            _cueForce = glove;
            _gloveVis = glove;
            _gloveReady = glove;
        }

        // Step 1 is only Level 1 while the coach is still owed. Nice and Crowns
        // are dropped off the screen and armed again, not marked seen.
        public static bool RestartDropsQueuedCaption(bool level1CoachOwed) => level1CoachOwed;

        // Unfinished level-1 coach still comes back as its own step 1.
        // Every other live lesson comes back as that lesson's step 1, and the
        // previous lesson's caption does not stay on the new board.
        void ApplyRestartRecue()
        {
            bool onLevel1 = LevelData.DisplayNumber == 1;
            var stage = _restartFrom < 0 ? LessonRestart.Stage.None : (LessonRestart.Stage)_restartFrom;
            // Nice and Crowns are cancelled. Level 1, including a second Restart
            // after the tip is already gone, comes back as step 1.
            bool drop = onLevel1 && (stage == LessonRestart.Stage.None
                || stage == LessonRestart.Stage.Garden
                || stage == LessonRestart.Stage.Nice
                || stage == LessonRestart.Stage.Crowns);
            if (drop)
            {
                SettleRestartLesson();
                return;
            }
            ArmRestartStep1(stage);
        }

#if UNITY_EDITOR
        // Edit-mode gate. Seats the lesson, leaves a foreign caption, then runs the restart re-cue.
        internal void EditorRestartLesson(CoachStep step, string stale)
        {
            ReleaseTutorPause();
            SeatRestartStage(LessonRestart.Of(step));
            _cueLine = stale;
            _restarting = false;
            NoteRestartLesson();
            SuspendCaptionForRestart();
            ApplyRestartRecue();
        }
#endif

        void FreshCoachResume()
        {
            _coachFade = 0f;
            _tutorSeatOn = false;
            _tutorPlateOn = false;
            _tutorPlateFrame = -1;
            _coachLineHeld = false;
            _coachHoldXOn = false;
            _leafKeepOn = false;
            _leafSeatOn = false;
            _gloveVis = false;
            DropGlovePress();
            _restVis = false;
            _gloveLockOn = false;
            _gloveSettled = false;
            _gloveAct = TutorGloveAct.None;
            _lessonWoodGui = default;
            GloveVeilReset();
            CoachHideGlow();
            CoachHideRipples();
            ResetLiveCoachStep();
            if (_cueGift || _cueLine == GiftStuckLine)
            {
                _coachGiftUntil = PlayClock.Now + GiftHintSeconds;
                _coachResumeFade = true;
                _cueSpoken = null;
            }
            else if (_coach || _leafIntro)
                _cueSpoken = null;
        }

        void CoachRelease()
        {
            CoachHideNow();
            if (_coachGlow != null)
            {
                Destroy(_coachGlow.gameObject);
                _coachGlow = null;
            }
            CoachDestroyRipples();
        }

        void CoachHideGlow()
        {
            if (_coachGlow != null) _coachGlow.enabled = false;
        }

        void CoachNudge()
        {
            _gloveWiggle = 1f;
        }

        // A lesson caption is up, or a reset is about to show one again. The season
        // banner waits on this so the two lines never share the screen.
        void NoteSeasonTutor()
        {
            bool up = _coach || _leafIntro || _pestCue != 0 || _hiveLevelLive || _cueGift || _adHand || _cueHand;
            if (!up && !string.IsNullOrEmpty(_cueLine)) up = true;
            if (!up && CoachResetHolds() && ResumableCoachStep()) up = true;
            SeasonReveal.TutorUp = up;
            // Global tutorial gate for the season scene: no scene starts, and a live one is cut,
            // while any lesson or glove is up.
            SeasonScene.TutorialLive = up || TutorialStepActive();
        }

        static GUIContent _seasonLine;

        // Welcome line for a new painting. Not PaintCoachCaption: that path bails
        // while a reset parade is up and would drop the line. The plate still hugs
        // the sentence the way the standard caption does, so a tall phone does not
        // cover the top branches with an empty wood box.
        void DrawSeasonBanner(float s, float top)
        {
            if (!SeasonReveal.BannerLive) return;
            float a = SeasonReveal.BannerAlpha;
            if (a < 0.02f) return;
            if (!SeasonReveal.HoldsPlay && CoachResetHolds()) return;
            string line = SeasonReveal.BannerLine;
            if (string.IsNullOrEmpty(line)) return;
            if (SeasonReveal.BannerSmall)
            {
                DrawSeasonLabel(s, top, a, line);
                return;
            }
            StandardCaptionBox(s, out float w, out float h, out int lo, out int hi);
            lo = CaptionPx(lo);
            hi = CaptionPx(hi);
            var st = CoachLineStyle();
            bool wrap = st.wordWrap;
            st.wordWrap = false;
            st.fontSize = FitFont(st, line, w * 0.88f, h * 0.72f, lo, hi);
            var box = new Rect((PhoneArea.W - w) * 0.5f, top + TutorCaptionGap * s, w, h);
            float padX = Mathf.Clamp(w * 0.055f, 10f * s, 18f * s);
            float padY = Mathf.Clamp(h * 0.10f, 6f * s, 14f * s);
            var textR = new Rect(
                box.x + padX,
                box.y + padY,
                Mathf.Max(48f, box.width - padX * 2f),
                Mathf.Max(24f, box.height - padY * 2f));
            if (_seasonLine == null) _seasonLine = new GUIContent();
            _seasonLine.text = line;
            float textH = st.CalcSize(_seasonLine).y;
            var plate = CaptionPlateBox(box, default, textH, textR.height, StandardCaptionSlack);
            DrawCoachPanel(plate, a);
            StampBannerText(textR, line, st, a, true);
            st.wordWrap = wrap;
        }

        // Small season label for the season scene (Spring / Summer / Fall / Winter). Plain text,
        // no plate, no big banner: it fades in and out over the last second of the scene.
        void DrawSeasonLabel(float s, float top, float a, string line)
        {
            var st = CoachLineStyle();
            int keepSize = st.fontSize;
            bool keepWrap = st.wordWrap;
            st.wordWrap = false;
            st.fontSize = Mathf.RoundToInt(Mathf.Clamp(19f * s, 14f, 28f));
            float w = PhoneArea.W * 0.5f;
            float h = st.fontSize * 1.7f;
            var box = new Rect((PhoneArea.W - w) * 0.5f, top + TutorCaptionGap * s, w, h);
            StampBannerText(box, line, st, a * 0.92f, true);
            st.fontSize = keepSize;
            st.wordWrap = keepWrap;
        }

        // Which branch this frame's hint is about. Does not move _coachFrom while a hop
        // is in flight — CoachMoved still has to recognize the move that just landed.
        void CoachAdvance()
        {
            // Before any early return. A paused garden uses TickPausedTutorial instead.
            if (FirePlateTimedOut()) DismissPestIntro();
            NoteSeasonTutor();
            TickCoachReset(false, false);
            if (_gloveWiggle > 0f)
                _gloveWiggle = Mathf.Max(0f, _gloveWiggle - PlayClock.Delta / 0.28f);
            // Parade owns the screen. Lesson flags stay; the draw is already cut.
            if (CoachResetHolds()) return;
            TickAdopt();
            TickHivePop();
            TickHiveIntro();
            TickPokerIntro();
            TickDailyIntro();
            TickLevelBee();
            if (_pestCue == PestCueSparrow)
            {
                if (_splash || _won || !PestCueAlive())
                    PestIntroHide();
                else if (!_restarting && !Ads.IsShowing)
                    HoldTutorPause(true);
            }
            else if (_pestCue == PestCueFire)
            {
                if (_splash || _won || !PestCueAlive())
                    PestIntroHide();
                else if (!_restarting && !Ads.IsShowing)
                    HoldTutorPause(true);
            }
            else if (!PestStageFree())
                PestIntroHide();

            if (_splash || _board == null || _garden.Cam == null)
            {
                // Home lessons keep the tap cycle. A full release would restart it every frame.
                if ((_hiveIntro || _pokerIntro || _dailyIntro || _welcomeGlove || _adoptLive || _pokerPageOn || _pokerDealHint || PokerBackHintOn() || _albumTutorOn || _upgradeTutorOn || _bgLessonLive || BadgerGuideLive()) && _splash) return;
                CoachRelease();
                return;
            }
            if (_won || _gift != GiftFace.None)
            {
                // The glove stays on the card, through the ad, and until its reward lands.
                // Wait and Thanks are not the card, so they do not rebuild the card cue.
                if (_adHand && !_won && (_gift == GiftFace.Card || _watchGiftLive || RewardedGrant.ProtectsTutorial))
                {
                    if (_gift != GiftFace.Card) return;
                    _cueHand = false;
                    _cueForce = false;
                    _cueFreeze = false;
                    _cueGift = false;
                    _cueLine = AdHandLine;
                    _cueBranch = -1;
                    CoachHideGlow();
                    CoachHideRipples();
                    return;
                }
                _adHand = false;
                CoachHideNow();
                return;
            }
            if (!_coach && PlayClock.Now >= _coachGiftUntil)
            {
                _coachResumeFade = false;
                if (_leafIntro)
                {
                    LeafIntroAdvance();
                    return;
                }
                // Garden hive callout stays up. CoachRelease was wiping it every frame
                // once the level-1 coach had finished.
                if (_hiveLevelLive) return;
                if (RuleTipAdvance())
                    return;
                if (PestStageFree() && PestIntroAdvance())
                    return;
                CoachRelease();
                return;
            }

            // Sleep (and any rule tip) can open on level 1, while the coach still owns this branch.
            if (_ruleTip != RuleTip.None) return;
            int heldCue = _cueBranch;
            CoachClearCue();
            // b115 (Brandon): the "Stuck? Tap the gift branch" cue is gone. The only gift glove left is the one on the
            // ad offer popup (ArmAdHand, first card only, flag persisted), so it never returns after the first use.
            _coachGiftUntil = 0f;

            if (_locked.Count > 0)
            {
                // The second guided hop finishes the lesson. Keep the stage clear while it plays.
                if (_coachMoves >= 1)
                {
                    // A finger already down on the destination stays. Dropping it
                    // here would cancel the hop the moment _coachMoves ticks to 1.
                    if (_glovePressLatched)
                    {
                        _cueBranch = heldCue;
                        _gloveVis = true;
                        return;
                    }
                    _gloveVis = false;
                    CoachHideGlow();
                    _gloveReady = false;
                    return;
                }
                if (CoachPick(out int next, out _))
                {
                    _cueHand = true;
                    _cueFreeze = true;
                    _cueBranch = next;
                    _gloveVis = true;
                }
                else CoachHideGlow();
                return;
            }

            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
            if (_sel < 0)
            {
                if (!CoachPick(out _coachFrom, out _coachTo))
                {
                    CoachHideGlow();
                    _gloveReady = false;
                    return;
                }
                _cueHand = true;
                _cueForce = true;
                _cueBranch = _coachFrom;
                _gloveVis = true;
                CueLine("Tap a branch to pick up its top birds.");
                return;
            }

            int dest = -1;
            if (_sel == _coachFrom && _coachTo >= 0 && _board.CanMove(_sel, _coachTo, out _))
                dest = _coachTo;
            else
                for (int b = 0; b < _board.Branches.Count && dest < 0; b++)
                    if (b != _sel && !Locked(b) && !GiftLocked(b) && _board.CanMove(_sel, b, out _)) dest = b;
            if (dest < 0)
            {
                CueLine(CaptionLayout.CoachNowhereLine);
                CoachHideGlow();
                _gloveReady = false;
                return;
            }
            _coachFrom = _sel;
            _coachTo = dest;
            _cueHand = true;
            _cueForce = true;
            _cueBranch = dest;
            _gloveVis = true;
            CueLine(LevelData.Index == 0 ? CaptionLayout.FirstClearLine : CaptionLayout.CoachPlaceLine);
        }

        bool CoachReject(Vector2 world)
        {
            // Freeze and the gift lesson still own the tap. The glove is drawn on a
            // frozen lock, so a glove route must not skip the nudge.
            if (_cueFreeze)
            {
                _gloveRouted = false;
                CoachNudge();
                return true;
            }
            if (_cueGift)
            {
                _gloveRouted = false;
                int other = OtherGiftBranch(_cueBranch);
                int hit = HitGiftSign(world);
                bool sign = hit == _cueBranch || (other >= 0 && hit == other);
                int nearBranch = -1;
                if (!sign && NearGift(_cueBranch, world)) nearBranch = _cueBranch;
                else if (!sign && other >= 0 && NearGift(other, world)) nearBranch = other;
                if (!sign && nearBranch < 0)
                {
                    CoachNudge();
                    return true;
                }
                int open = nearBranch >= 0 ? nearBranch : hit;
                if (!CanOfferBonus(open)) return true;
                if (nearBranch >= 0) OpenBonus(nearBranch);
                CoachHideNow();
                // b103 (Brandon): the honoured gift tap ends the hint for good. CoachHideNow re-arms the hint
                // window (for a reset), so clear it AFTER, or the glove comes back once the offer closes.
                ClearGiftHint(ref _coachGiftUntil, ref _coachResumeFade, ref _deadEndNudged);
                return nearBranch >= 0;
            }
            if (_gloveRouted)
            {
                _gloveRouted = false;
                return false;
            }
            if (!_cueForce || _cueBranch < 0) return false;
            if (HitBranch(world) == _cueBranch) return false;
            CoachNudge();
            return true;
        }

        // The gift tap was honoured: no hint window, no resume fade, and no stuck-nudge re-arm for this spell.
        public static void ClearGiftHint(ref float giftUntil, ref bool resumeFade, ref bool nudged)
        {
            giftUntil = -1f;
            resumeFade = false;
            nudged = true;
        }

        bool NearGift(int i, Vector2 world)
        {
            if (_garden.Branches == null || (uint)i >= (uint)_garden.Branches.Length) return false;
            var v = _garden.Branches[i];
            if (v == null) return false;
            float d = v.NearestPadSqr(world);
            if (v.Sign != null && v.Sign.gameObject.activeInHierarchy)
            {
                float ds = ((Vector2)v.Sign.position - world).sqrMagnitude;
                if (ds < d) d = ds;
            }
            if (d > 2.1f * 2.1f) return false;
            for (int b = 0; b < _garden.Branches.Length; b++)
            {
                if (b == i || _garden.Branches[b] == null) continue;
                if (_garden.Branches[b].NearestPadSqr(world) < d) return false;
            }
            return true;
        }

        bool CoachView(out BranchView view)
        {
            view = null;
            if (_garden.Branches == null || _board == null) return false;
            if ((uint)_cueBranch >= (uint)_garden.Branches.Length) return false;
            if ((uint)_cueBranch >= (uint)_board.Branches.Count) return false;
            view = _garden.Branches[_cueBranch];
            return view != null;
        }

        // Body center of the top bird. The seat transform sits under the sprite.
        static bool TipBody(BranchView view, int seat, out Vector3 world)
        {
            world = default;
            if (view == null || view.Birds == null) return false;
            if ((uint)seat >= (uint)view.Birds.Length) return false;
            var sr = view.Birds[seat];
            if (sr == null || !sr.enabled || sr.sprite == null) return false;
            world = sr.bounds.center;
            return true;
        }

        static Vector3 SeatOrWood(BranchView view, int seat, Vector3 wood)
        {
            if (view.Seats != null && (uint)seat < (uint)view.Seats.Length && view.Seats[seat] != null)
                return view.SeatWorld(seat);
            return wood + Vector3.up * 0.4f;
        }

        void CoachFocus(BranchView view, out Vector3 aim, out Vector3 glow, out float dx, out float dy)
        {
            Vector3 wood = view.transform.position;
            Vector3 focus = wood + Vector3.up * 0.4f;
            var st = _board.Branches[_cueBranch];
            int run = st.TipRun();
            if (_leafIntro && st.TipLocked && st.Count > 0)
            {
                int tip = st.Count - 1;
                if (!TipBody(view, tip, out focus))
                    focus = SeatOrWood(view, tip, wood);
            }
            else if (!_cueGift && st.Count > 0 && run > 0)
            {
                int tip = st.Count - 1;
                if (!TipBody(view, tip, out focus))
                    focus = SeatOrWood(view, tip, wood);
            }
            else if (_cueGift && view.Sign != null && view.Sign.gameObject.activeInHierarchy)
            {
                focus = view.Sign.position;
                var sign = view.Sign.GetComponent<SpriteRenderer>();
                if (sign != null && sign.sprite != null) focus = sign.bounds.center;
            }

            float minX = Mathf.Min(wood.x, focus.x);
            float maxX = Mathf.Max(wood.x, focus.x);
            float minY = Mathf.Min(wood.y, focus.y);
            float maxY = Mathf.Max(wood.y, focus.y);
            if (_cueGift && view.Sign != null && view.Sign.gameObject.activeInHierarchy)
            {
                var sp = view.Sign.position;
                minX = Mathf.Min(minX, sp.x);
                maxX = Mathf.Max(maxX, sp.x);
                minY = Mathf.Min(minY, sp.y);
                maxY = Mathf.Max(maxY, sp.y);
            }
            dx = Mathf.Max(2.8f, (maxX - minX) + 2.2f);
            dy = Mathf.Max(2.3f, (maxY - minY) + 2.0f);
            aim = focus;
            glow = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
        }

        void CoachEnsureGlow()
        {
            if (_coachGlow != null) return;
            var go = new GameObject("CoachGlow");
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(transform, false);
            _coachGlow = go.AddComponent<SpriteRenderer>();
            _coachGlow.sprite = CoachGlowSprite();
            _coachGlow.sortingOrder = 0;
            _coachGlow.enabled = false;
        }

        // A new sentence fades back in. The same sentence, repeated each frame, does not.
        // CoachAdvance clears _cueLine and then calls this again with the same text.
        void CueLine(string text)
        {
            if (CoachResetHolds())
            {
                _coachResetWant = true;
                return;
            }
            _cueLine = text;
            if (_cueSpoken == text) return;
            // A live plate swaps the words in place. Zeroing the fade here was a
            // one-frame cut, visible on the 820 step-1 to step-2 hand-off.
            bool swap = _coachFade > 0.2f && !string.IsNullOrEmpty(_cueSpoken);
            _cueSpoken = text;
            if (!swap) _coachFade = 0f;
            _coachLineHeld = false;
            _tutorSeatOn = false;
        }

        // Every lesson that owns the glove names its sentence before it poses. GloveStepReady
        // refuses a pose when a previous step's line is still latched but the cue is empty,
        // which is how a lesson without a CueLine call lost its hand. A lesson with no
        // sentence (null) clears the latch instead.
        void LessonLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                _cueLine = null;
                _gloveStepLine = null;
                return;
            }
            CueLine(text);
        }

        // Shared bottom-entry option: the hand rises from the bottom of the screen at
        // GloveBelowDeg (45 degrees) and lands its fingertip on the target.
        bool CoachGloveBelow(Vector2 aimGui, float dt, float s, Rect tapRect)
        {
            return CoachGloveAt(aimGui, dt, s, float.NaN, false, GloveBelowDeg, tapRect);
        }

        // b94 (Brandon QA build 93): every in-garden lesson glove (pick up, place, second
        // hop, leaves, sparrow, hawk, bees) enters from the lower right at GloveBelowDeg,
        // beneath the banner, and the fingertip is held low enough that the hand stays off
        // the banner. A banner under the target keeps the old arc.
        // b95 (Level 1 review): the fingertip must stay on the branch it points at. Build 94 dropped
        // the tip below the banner by the hand's full rotated box, which slid it a whole row down
        // (the top row's red birds became the second row's purple ones). The hand now straightens
        // toward upright (its tip is then the top of the sprite, so little reaches over the tip)
        // and the tip is only lowered by what is still needed, never a row.
        static readonly float[] GardenApproachDegs = { -45f, -30f, -15f, 0f };
        // True when the level, sideways hand (points left in the left half, right in the right half)
        // sits clear of the banner at the target, dip up or down.
        public static bool GardenHorizontalClear(Vector2 aim, Rect plate, float s, float screenW)
        {
            bool mirror = aim.x >= screenW * 0.5f;
            float ang = ClampUpright(mirror);
            float dh = GloveDh(s);
            for (int dip = 0; dip <= 1; dip++)
            {
                GloveSpan(aim, ang, dh, dip, mirror, out float x0, out float y0, out float x1, out float y1);
                if (!CaptionLayout.GloveClearsBanner(new Rect(x0, y0, x1 - x0, y1 - y0), plate)) return false;
            }
            return true;
        }

        // b98 (Brandon): garden lesson gloves ALWAYS come in sideways: from the right, hand pointing
        // left, level with the target, never from below. If the sideways hand would sit on the
        // banner, the target is nudged lower on the same horizontal path (x never changes), by just
        // enough to clear the banner, dip up or down.
        public static bool GardenFromRight(float aimX, float screenW) => aimX < screenW * 0.5f;

        // The branch the fingertip must land in. Wide enough for a column, tall
        // enough for one row, centered on the target bird.
        public static Rect LessonBranchRect(Vector2 aim, float s)
        {
            float w = Mathf.Max(72f, 96f * Mathf.Max(0.5f, s));
            float h = Mathf.Max(88f, 120f * Mathf.Max(0.5f, s));
            return new Rect(aim.x - w * 0.5f, aim.y - h * 0.45f, w, h);
        }

        public static Vector2 KeepTipOnBranch(Vector2 nudged, Rect branch)
        {
            if (branch.width < 4f || branch.height < 4f) return nudged;
            return new Vector2(
                Mathf.Clamp(nudged.x, branch.xMin + 2f, branch.xMax - 2f),
                Mathf.Clamp(nudged.y, branch.yMin + 2f, branch.yMax - 2f));
        }

        public static bool GloveTapCountsAsBranch(Vector2 gui, Rect glove, bool lessonGlove)
        {
            return lessonGlove && glove.width > 2f && glove.height > 2f && glove.Contains(gui);
        }

        // UpdateBody's screen point is bottom-up. GloveBody is GUI y-down.
        // Same flip as GloveTapHits.
        public static bool ScreenGloveCountsAsBranch(Vector2 screen, float screenH, Rect gloveBody, bool lessonGlove)
        {
            return GloveTapCountsAsBranch(new Vector2(screen.x, screenH - screen.y), gloveBody, lessonGlove);
        }

        public static Vector2 GardenSidewaysAim(Vector2 aim, Rect plate, float s, float screenW, out float deg)
        {
            deg = -90f;
            if (plate.width < 1f || plate.height < 1f) return aim;
            float gap = CaptionLayout.GloveBannerGap * s;
            float dh = GloveDh(s);
            float need = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                GloveSpan(aim, deg, dh, dip, false, out float x0, out float y0, out float x1, out float y1);
                if (x1 < plate.xMin || x0 > plate.xMax) continue;
                float push = plate.yMax + gap - y0;
                if (y0 < plate.yMax + gap && y1 > plate.yMin && push > need) need = push;
            }
            if (aim.y < plate.yMin)
            {
                // Banner below the target: only a hand reaching down into it needs the tip lifted.
                need = 0f;
                for (int dip = 0; dip <= 1; dip++)
                {
                    GloveSpan(aim, deg, dh, dip, false, out float x0, out float y0, out float x1, out float y1);
                    if (x1 < plate.xMin || x0 > plate.xMax) continue;
                    float up = y1 - (plate.yMin - gap);
                    if (up > 0f && up > need) need = up;
                }
                return new Vector2(aim.x, aim.y - need);
            }
            return new Vector2(aim.x, aim.y + need);
        }

        public static Vector2 GardenAim(Vector2 aimGui, Rect plate, float s, out float approach)
        {
            float gap = CaptionLayout.GloveBannerGap * s;
            approach = GloveBelowDeg;
            var best = aimGui;
            float bestDrop = float.MaxValue;
            for (int i = 0; i < GardenApproachDegs.Length; i++)
            {
                float deg = GardenApproachDegs[i];
                float above = Mathf.Max(GloveAbove(deg, s, false, 0f), GloveAbove(deg, s, false, 1f));
                var a = CaptionLayout.AimBelowBanner(aimGui, plate, above, gap, float.MaxValue);
                float drop = a.y - aimGui.y;
                if (drop < bestDrop - 0.01f) { bestDrop = drop; best = a; approach = deg; }
                if (drop <= 0.01f) break;
            }
            return best;
        }

        bool TryLiveBranch(out Rect gui, out Vector2 world)
        {
            gui = default;
            world = default;
            if (!CoachView(out var view) || _garden.Cam == null) return false;
            var t = view.transform;
            var ls = t.lossyScale;
            var wood = BranchHit.WoodRect((Vector2)t.position, view.FromRight, view.IsGift, Mathf.Abs(ls.x), Mathf.Abs(ls.y));
            // The branch root is a pad the board hit-test accepts (NearestPadSqr is 0 there).
            world = t.position;
            var cam = _garden.Cam;
            var a = cam.WorldToScreenPoint(new Vector3(wood.xMin, wood.yMax, 0f));
            var b = cam.WorldToScreenPoint(new Vector3(wood.xMax, wood.yMin, 0f));
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x);
            float y0 = PhoneArea.H - Mathf.Max(a.y, b.y);
            float y1 = PhoneArea.H - Mathf.Min(a.y, b.y);
            gui = Rect.MinMaxRect(x0, y0, x1, y1);
            return gui.width > 8f && gui.height > 8f;
        }

        // L1 pose the glove test walks. The fingertip is the branch center, and the
        // drawn box stays inside that same rect so a body tap and a tip tap agree.
        public static Rect L1BranchRect(int step, float screenW, float screenH)
        {
            int col = ((step % 4) + 4) % 4;
            float bw = Mathf.Max(120f, screenW * 0.22f);
            float span = bw * 4f;
            float x0 = (screenW - span) * 0.5f;
            if (x0 < 8f) { bw = (screenW - 16f) / 4f; x0 = 8f; }
            float bh = Mathf.Max(110f, screenH * 0.12f);
            float y = screenH * 0.46f;
            return new Rect(x0 + col * bw, y, bw, bh);
        }

        public static Rect GloveOnBranch(Rect branch)
        {
            float dw = Mathf.Min(branch.width * 0.62f, 78f);
            float dh = Mathf.Min(branch.height * 0.62f, 86f);
            var tip = branch.center;
            return new Rect(tip.x - dw * 0.5f, tip.y - dh * 0.35f, dw, dh);
        }

        // Chest on the beak side, in world units from the seat. The beak tip is
        // about 0.70; the thick body ends near 0.30 (1024px ruby at 220 ppu,
        // BirdScale 0.42). Aiming at the beak leaves the finger in the air, and
        // that gap grows with the board. The chest keeps every size within a
        // few pixels of the bird.
        const float PerchHalfW = 0.30f;
        // At the lowered hand the belly is narrower than this outline, so the
        // fingertip has to travel further in to overlap the red. Same distance
        // on every board: about 12px on 820, about 7px on a phone. Phones still
        // stop short of the red, so they take another fixed push below.
        public const float ChestOverlap = 0.22f;
        // Phones only. 820 already overlaps the chest and stays on ChestOverlap.
        public const float PhoneChestPx = 9f;
        // Every phone. 412 was 4 and still met the beak, so it takes 2 more.
        // 402 and 360 were 5, one pixel tight at the thumb corner, so they take 1 more.
        public const float PhoneGloveDropPx = 6f;
        // 820 only. One more pixel under the low look. The fingertip stays on the chest.
        public const float IpadGloveDropPx = 8f;
        public const float IpadChestPx = 2f;
        const float PerchAbove = 0.58f;
        const float PerchBelow = 0.84f;

        // World rect of the tip run. Seat 0 is the trunk. Y is up.
        public static Rect TipBirdsWorld(Vector2 center, bool fromRight, bool gift, int count, int run)
        {
            if (count < 1 || run < 1) return default;
            if (count > BranchState.Cap) count = BranchState.Cap;
            if (run > count) run = count;
            int tip = count - 1;
            int first = tip - run + 1;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int s = first; s <= tip; s++)
            {
                var seat = WorldBuilder.SeatLocal(s, gift, fromRight);
                float cx = center.x + seat.x;
                float cy = center.y + seat.y + BranchView.RestLift;
                float left = cx - PerchHalfW, right = cx + PerchHalfW;
                float bot = cy - PerchBelow, top = cy + PerchAbove;
                if (left < x0) x0 = left;
                if (right > x1) x1 = right;
                if (bot < y0) y0 = bot;
                if (top > y1) y1 = top;
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // Top-left limb of Dawn Garden, at the resting camera. Play pixels in, world out.
        public static Vector2 FirstGardenBranch(float playW, float playH)
        {
            float window = playW / Mathf.Max(1f, playH);
            float aspect = DeviceFit.PlayAspect(window);
            float tall = Mathf.Max(1f, WorldBuilder.PortraitAspect / Mathf.Max(0.05f, window));
            float limbX = WorldBuilder.CamOrtho * aspect - WorldBuilder.WoodHalf + 0.18f;
            float safeTop = 0f;
            if (PhoneArea.H > 2f && Mathf.Abs(PhoneArea.H - playH) < 1.5f && Mathf.Abs(PhoneArea.W - playW) < 1.5f)
            {
                var sa = PhoneArea.Safe;
                safeTop = sa.height < 2f ? 0f : Mathf.Max(0f, playH - sa.yMax) / Mathf.Max(1f, playH);
                if (safeTop > 0.40f) safeTop = 0f;
            }
            return new Vector2(-limbX, WorldBuilder.RowY0For(tall, playW, playH, safeTop));
        }

        // iPad's play column is 9:16. A phone window is taller, so its canvas is
        // narrower than that. 820 does not take the phone nudge.
        public static bool GardenPhoneBoard(float playW, float playH)
        {
            return playW / Mathf.Max(1f, playH) < DeviceFit.PhoneAspect - 0.02f;
        }

        // How far the garden glove sits below the beak. Phones share one drop.
        // 820 takes the iPad drop.
        public static float GardenGloveDrop(float playW, float playH)
        {
            // Points; a native-pixel board drops by the same distance on the glass.
            return (GardenPhoneBoard(playW, playH) ? PhoneGloveDropPx : IpadGloveDropPx) * TipPill.PointScale(playW, playH);
        }

        // Play-canvas pixels per world unit at the resting camera. Grows with the board.
        public static float PlayPixelsPerWorld(float playW, float playH)
        {
            float window = playW / Mathf.Max(1f, playH);
            float halfW = WorldBuilder.CamOrtho * DeviceFit.PlayAspect(window);
            return playW / Mathf.Max(0.001f, halfW * 2f);
        }

        // Resting play camera to GUI pixels (y down), including the tall-phone letterbox.
        public static Vector2 WorldToPlay(Vector2 world, float playW, float playH)
        {
            float window = playW / Mathf.Max(1f, playH);
            float want = DeviceFit.PlayAspect(window);
            float halfH = WorldBuilder.CamOrtho;
            float halfW = halfH * want;
            float vh = 1f, vy = 0f, vw = 1f, vx = 0f;
            if (window < want - 0.03f)
            {
                vh = window / want;
                vy = (1f - vh) * 0.5f;
            }
            else if (window > want + 0.03f)
            {
                vw = want / window;
                vx = (1f - vw) * 0.5f;
            }
            float nx = world.x / Mathf.Max(0.001f, halfW) * 0.5f + 0.5f;
            float ny = (world.y - WorldBuilder.CamRestY) / halfH * 0.5f + 0.5f;
            return new Vector2((vx + nx * vw) * playW, playH - (vy + ny * vh) * playH);
        }

        public static Rect PlayGui(Rect world, float playW, float playH)
        {
            if (world.width < 0.001f || world.height < 0.001f) return default;
            var a = WorldToPlay(new Vector2(world.xMin, world.yMin), playW, playH);
            var b = WorldToPlay(new Vector2(world.xMax, world.yMax), playW, playH);
            return Rect.MinMaxRect(
                Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // Head and beak of the rightmost bird in the run. World y is up.
        // The beak points away from the trunk. The rect is the crown through
        // the underside of the beak, so a hand on the chest can sit beneath it.
        public static Rect TipBirdFaceWorld(Vector2 center, bool fromRight, bool gift, int count, int run)
        {
            if (count < 1 || run < 1) return default;
            if (count > BranchState.Cap) count = BranchState.Cap;
            if (run > count) run = count;
            int tip = count - 1;
            var seat = WorldBuilder.SeatLocal(tip, gift, fromRight);
            float cx = center.x + seat.x;
            float cy = center.y + seat.y + BranchView.RestLift;
            const float crown = 0.58f;
            const float beakBottom = 0.40f;
            const float headBack = 0.08f;
            const float beakTip = 0.72f;
            float x0 = fromRight ? cx - beakTip : cx - headBack;
            float x1 = fromRight ? cx + headBack : cx + beakTip;
            return Rect.MinMaxRect(x0, cy + beakBottom, x1, cy + crown);
        }

        // The three reds on the top-left branch, in GUI pixels.
        public static Rect FirstGardenTipBirds(float playW, float playH)
        {
            var center = FirstGardenBranch(playW, playH);
            return PlayGui(TipBirdsWorld(center, false, false, 3, 3), playW, playH);
        }

        public static Rect FirstGardenTipFace(float playW, float playH)
        {
            var center = FirstGardenBranch(playW, playH);
            return PlayGui(TipBirdFaceWorld(center, false, false, 3, 3), playW, playH);
        }

        // Place step (one bird): the side poke seats the glove's box on the bird target's near
        // edge, and the painted fingertip is a whole box reach back from it, so the pressed tip
        // stopped at the bird's near edge (about 31 px short of its middle on 1206x2622) and
        // read as pointing at the gap under it. Slide the hand along its own axis until the
        // fingertip is on the bird's middle. Y, the rest-to-press stroke and the box's place
        // under the beak do not change.
        public const float GardenPlaceTipInset = 0.06f;

        public static CoachTapPose GardenPlaceOnBird(CoachTapPose pose, Rect target, float playW, float playH)
        {
            if (target.width < 2f || target.width > 16f) return pose;
            if (Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) > 1.5f) return pose;
            float ppu = PlayPixelsPerWorld(playW, playH);
            float inset = GardenPlaceTipInset * ppu;
            float want = pose.FromLeft ? target.center.x - inset : target.center.x + inset;
            float dx = want - pose.End.x;
            if (pose.FromLeft ? dx <= 0f : dx >= 0f) return pose;
            pose.End.x += dx;
            pose.Rest.x += dx;
            pose.Glove = PokeBounds(pose.Rest, pose.End, pose.FromLeft, DeviceFit.Ui(playW, playH));
            return pose;
        }

        // Garden bird pokes (pick up and place) draw the hand palm-down: the side
        // hand is flipped across its finger, so the thumb rides over the index and
        // the curled fingers hang under it. Upright, the curled fingers stood over
        // the fingertip (0.61 of the glove width), and keeping them under the beak
        // left the fingertip on the branch below the bird. The thumb side is 0.39.
        public static bool GardenPalmDownMirror(bool fromLeft) => !fromLeft;

        // How far the palm-down hand reaches above its fingertip, rest or pressed.
        public static float GardenPalmDownRise(float s)
        {
            float dh = GloveDh(s);
            float rise = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var right = GlovePaintedBox(Vector2.zero, ClampUpright(false), dh, dip, GardenPalmDownMirror(false));
                var left = GlovePaintedBox(Vector2.zero, ClampUpright(true), dh, dip, GardenPalmDownMirror(true));
                if (-right.yMin > rise) rise = -right.yMin;
                if (-left.yMin > rise) rise = -left.yMin;
            }
            return rise;
        }

        // Fingertip on the chest edge, and the full-poke glove below the head.
        // The hang scales with the hand, so a bigger board does not bury the face.
        public static Rect GardenPokeTarget(Rect birds, Rect face, float playW, float playH)
        {
            if (birds.width < 8f || birds.height < 4f) return birds;
            float s = DeviceFit.Ui(playW, playH);
            MeasureTap(false, s, 1f, out float pastRight, out _, out _, out _);
            MeasureTap(true, s, 1f, out float pastLeft, out _, out _, out _);
            bool phone = GardenPhoneBoard(playW, playH);
            float tuck = Mathf.Max(pastRight, pastLeft) + 1f + ChestOverlap * PlayPixelsPerWorld(playW, playH);
            // The chest tuck was tuned in points (402 / 820). Native-pixel boards
            // (live iPhone 1206x2622) tuck by the same distance on the glass.
            int ptK = TipPill.PointScale(playW, playH);
            if (phone) tuck += PhoneChestPx * ptK;
            else tuck += IpadChestPx * ptK;
            float maxTuck = (birds.width - 8f) * 0.5f;
            if (maxTuck < 1f) return birds;
            if (tuck > maxTuck) tuck = maxTuck;
            // b125 (Brandon t444/t446, live 124): the hand is drawn palm-down (see
            // GardenPalmDownRise), so only its short thumb side rides above the fingertip.
            // The glove box keeps the same place under the beak and the fingertip sits
            // that much higher: on the bird's feet and belly, not on the branch below.
            float rise = GardenPalmDownRise(s);
            float pivotY = birds.center.y;
            if (face.height > 2f)
            {
                // GUI y grows downward. The pivot sits just below the beak,
                // by the full height of the glove above the fingertip.
                // Each board drops a few pixels more so the thumb clears the beak.
                pivotY = face.yMax + rise + 1f;
                float yLo = birds.yMin + 1f;
                float yHi = birds.yMax - 1f;
                float drop = GardenGloveDrop(playW, playH);
                pivotY += drop;
                yHi += drop;
                if (yHi < yLo) pivotY = birds.center.y;
                else if (pivotY < yLo) pivotY = yLo;
                else if (pivotY > yHi) pivotY = yHi;
            }
            return new Rect(birds.x + tuck, pivotY - 4f, Mathf.Max(8f, birds.width - tuck * 2f), 8f);
        }

        // Bottom of the hand that points at the first-garden chest, GUI y down.
        // The tip plate sits under this. The fingertip does not move to clear it.
        public static float FirstGardenHandBottom(float playW, float playH)
        {
            var birds = FirstGardenTipBirds(playW, playH);
            var face = FirstGardenTipFace(playW, playH);
            var target = GardenPokeTarget(birds, face, playW, playH);
            if (target.width < 4f) return 0f;
            float s = DeviceFit.Ui(playW, playH);
            float dh = GloveDh(s);
            var pivot = new Vector2(target.xMax, target.center.y);
            float bottom = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(pivot, -90f, dh, dip, GardenPalmDownMirror(false));
                if (box.yMax > bottom) bottom = box.yMax;
            }
            return bottom;
        }

        // How far a ruby beak sits below the rest face bottom, in play pixels.
        // Bob, lean, and look. The first bob is the mild pose. The low look
        // that meets the thumb shows up a few seconds later.
        public const float IdleBeakWindow = 4.6f;

        public static float IdleBeakBelowFace(float playW, float playH, float time)
        {
            var mood = BirdMood.Of(BirdColor.Ruby);
            // Underside of the beak over the thumb, world units from the sprite center.
            const float beakX = 0.48f;
            const float beakY = 0.46f;
            const float faceBottom = 0.40f;
            float bob = Mathf.Sin(time * mood.BobHz) * mood.BobAmp;
            float look = Mathf.Sin(time * 5.1f) * mood.Tilt;
            float rad = (look + mood.Lean) * Mathf.Deg2Rad;
            float ry = beakX * Mathf.Sin(rad) + beakY * Mathf.Cos(rad) + bob;
            float below = faceBottom - ry;
            if (below < 0f) below = 0f;
            return below * PlayPixelsPerWorld(playW, playH);
        }

        public static float RubyBobPeriod
        {
            get
            {
                float hz = BirdMood.Of(BirdColor.Ruby).BobHz;
                return hz < 0.01f ? 1f : Mathf.PI * 2f / hz;
            }
        }

        bool GardenGlove(Vector2 aimGui, float dt, float s, System.Func<Vector2, bool> tapHit)
        {
            var aim = aimGui;
            // b95: the banner that was actually painted last frames wins over the seat estimate
            // (build 94 used the snug-seat plate, which is not where the banner lands).
            Rect plate;
            bool known;
            if (_tutorPlateOn && _tutorPlateFrame >= 0 && Time.frameCount - _tutorPlateFrame <= 3)
            {
                plate = PadPlate(_tutorPlate, s);
                known = plate.width > 2f && plate.height > 2f;
            }
            else
                known = TutorCaptionPlate(out plate);
            // b98: always the sideways approach (right to left, hand pointing left), never from below.
            var branch = LessonBranchRect(aimGui, s);
            if (known) aim = GardenSidewaysAim(aimGui, plate, s, PhoneArea.W, out _);
            aim = KeepTipOnBranch(aim, branch);
            // The sideways nudge can park the hand in the column gap or the next row.
            // The settle point is the live wood, in the same space the board hit-tests.
            if (TryLiveBranch(out var live, out var woodWorld))
            {
                var cam = _garden.Cam;
                var sp = cam.WorldToScreenPoint(woodWorld);
                aim = new Vector2(sp.x, PhoneArea.H - sp.y);
                aim.x = Mathf.Clamp(aim.x, live.xMin + 1f, live.xMax - 1f);
                aim.y = Mathf.Clamp(aim.y, live.yMin + 1f, live.yMax - 1f);
                _lessonWoodGui = live;
                _cueAimWorld = woodWorld;
            }
            // Left-half target: in from the right, hand pointing left. A target at the right edge (Level 1
            // step 2, branch 5) has no room on its right for the hand, so it is met from the left, pointing
            // right (the mirrored default side approach), still level with the target. Never from below.
            var avoid = known ? plate : default(Rect);
            // The wood's near edge is the far end of the stick, out in the
            // gap. Every garden hop (pickup, place, later hops) aims at the
            // cued limb's tip birds when they are there. The first-garden
            // authored seats are only a fallback for the opening pickup.
            if (TryCueBirdTarget(out var liveBirds))
            {
                _gardenPalmDown = true;
                return CoachTapAt(liveBirds, avoid, dt, tapHit);
            }
            bool firstBirds = _pestCue == 0 && !_leafIntro && _coachMoves == 0;
            if (firstBirds)
            {
                _gardenPalmDown = true;
                return CoachTapAt(GardenPokeTarget(FirstGardenTipBirds(PhoneArea.W, PhoneArea.H), FirstGardenTipFace(PhoneArea.W, PhoneArea.H), PhoneArea.W, PhoneArea.H), avoid, dt, tapHit);
            }
            var finger = _lessonWoodGui.width > 8f ? _lessonWoodGui : branch;
            return CoachTapAt(finger, avoid, dt, tapHit);
        }

        // Tip-run birds of the cued limb, inset so the fingertip lands on them.
        bool TryCueBirdTarget(out Rect target)
        {
            target = default;
            if (!CoachView(out var view) || _board == null || _garden.Cam == null) return false;
            if ((uint)_cueBranch >= (uint)_board.Branches.Count) return false;
            var st = _board.Branches[_cueBranch];
            int run = st.TipRun();
            if (run < 1 || st.Count < 1) return false;
            var world = TipBirdsWorld(view.transform.position, view.FromRight, view.IsGift, st.Count, run);
            var face = TipBirdFaceWorld(view.transform.position, view.FromRight, view.IsGift, st.Count, run);
            var gui = CameraBirdGui(world, _garden.Cam);
            var faceGui = CameraBirdGui(face, _garden.Cam);
            if (gui.width < 4f || gui.height < 4f) return false;
            target = GardenPokeTarget(gui, faceGui, PhoneArea.W, PhoneArea.H);
            return target.width > 2f && target.height > 2f;
        }

        static Rect CameraBirdGui(Rect world, Camera cam)
        {
            var a = cam.WorldToScreenPoint(new Vector3(world.xMin, world.yMax, 0f));
            var b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.yMin, 0f));
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x);
            float y0 = PhoneArea.H - Mathf.Max(a.y, b.y);
            float y1 = PhoneArea.H - Mathf.Min(a.y, b.y);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        void CoachPlace()
        {
            if (CoachResetHolds())
            {
                _gloveVis = false;
                _restVis = false;
                return;
            }
            _gloveKeepOff = default;
            _gloveInward = false;
            _glovePoseFrame = Time.frameCount;
            // The finger is only up while a cue seats it this frame. A direct
            // CoachTapAt loop never takes this clear, so the tests moved and
            // the live hand did not. Wiping the phase here left the glove on
            // the rest pose, about 20px short of the birds, for every frame.
            // Keep the phase when the cue sat last frame. Zero it only after
            // a frame that did not seat the finger again.
            if (_coachTapFrame >= 0 && _coachTapFrame != Time.frameCount)
            {
                if (_coachTapOn)
                {
                    _coachTapOn = false;
                    _gloveVis = false;
                    _gloveHoldPose = false;
                }
                else
                {
                    _glovePhase = 0f;
                    _gloveDip = 0f;
                    _gloveHoldDip = 0f;
                    _tapSent = false;
                    _coachTapFrame = -1;
                }
            }
            float dt = PlayClock.Delta;
            NoteGloveTap();
            TickGloveAct(dt);
            if (_coachGlowKick > 0f)
                _coachGlowKick = Mathf.Max(0f, _coachGlowKick - dt / 0.24f);
            CoachTickRipples(dt);
            if (TickAlbumTutor(dt)) return;
            if (TickUpgradeTutor(dt)) return;
            if (_adoptLive && _splash)
            {
                float adoptS = DeviceFit.Ui();
                AdoptPlaceGlove(dt, adoptS);
                return;
            }
            // The welcome flag can no longer be raised (the VIP button glove was removed in
            // build 51). Drop it if a stale value is somehow set so no gate waits on it.
            _welcomeGlove = false;
            if (_adHand)
            {
                if (_gift != GiftFace.Card)
                {
                    // The ad, or a reward that has not landed, is still this step.
                    if (_watchGiftLive || RewardedGrant.ProtectsTutorial) return;
                    _adHand = false;
                    _gloveVis = false;
                    CoachHideGlow();
                    return;
                }
                CoachHideGlow();
                CoachHideRipples();
                float handS = DeviceFit.Ui();
                _cueLine = AdHandLine;
                _coachFade = Mathf.Min(1f, _coachFade + dt / TipPill.FadeIn);
                GiftCardLayout(handS, out _, out var watchFlower);
                var watchDisc = FlowerDisc(watchFlower, 0f);
                var watchFace = watchDisc.width > 2f ? watchDisc : watchFlower;
                _gloveKeepOff = watchFace;
                CoachTapAt(watchFace, CoachTapLabel(watchFace), dt, null);
                return;
            }
            if ((_bgLessonLive || BadgerGuideLive() || BadgerResultLive()) && _splash && _home == HomeFace.Badger)
            {
                float handS = DeviceFit.Ui();
                PlaceBadgerLessonGlove(dt, handS);
                return;
            }
            if (_hiveIntroLive || _hiveLevelLive)
            {
                float handS = DeviceFit.Ui();
                if (_hiveIntroLive && _splash)
                {
                    // Rail is still sliding or the skep is still popping. Sampling
                    // now locks the previous perch or a moving top. A visible hand
                    // fades out where it is. A hidden one stays hidden.
                    var box = SplashHiveRect();
                    if (!RailGloveSettled(RailHive, box, !_hivePopping)) return;
                    if ((_gloveAct == TutorGloveAct.None || _gloveAct == TutorGloveAct.Hidden)
                        && (!string.Equals(_gloveStepLine, HiveHomeLine) || !_gloveLockOn))
                    {
                        GloveVeilReset();
                        _tutorSeatOn = false;
                    }
                    _cueLine = HiveHomeLine;
                    _gloveInward = true;
                    CoachGloveAt(GloveTarget(box), dt, handS, float.NaN, false, float.NaN, box);
                    return;
                }
                HudLayout(out _, out _, out _, out _, out var hiveTap);
                CoachGloveAt(LevelHiveAim(), dt, handS, float.NaN, false, float.NaN, hiveTap);
                return;
            }
            if (_pokerIntroLive)
            {
                float handS = DeviceFit.Ui();
                // The button grows in under the pig when this step starts. Aiming at the
                // growing rect locked the fingertip in the gap above it, so the hand waits
                // for the shared rail gate (as hive and daily do), then aims at the settled
                // hit rect (the same SplashPokerRect the tap tests).
                var box = SplashPokerRect();
                LessonLine(PokerIntroNow);
                _coachFade = Mathf.Min(1f, _coachFade + dt / TipPill.FadeIn);
                // Unlock moment: the medal grows in, the chime plays, and the line
                // shows before the glove comes in with the nudge.
                if (PokerUnlock.Fresh && _pokerMomentT0 >= 0f
                    && AdPause.Unscaled - _pokerMomentT0 < PokerUnlock.MomentSeconds) return;
                if (!RailGloveSettled(RailPoker, box)) return;
                // Note the painted banner, not the snug text box. The glove locks to this
                // plate, and the coins line is the full-width band under the path.
                var pokerText = PokerIntroBox(handS);
                NoteTutorPlate(PokerIntroTipBand(handS, pokerText));
                _gloveInward = true;
                // From the left, pointing right (facing stays in the shared helper). Tap rect is
                // the padded rail hit the button uses, so a press on the icon fades the hand
                // and opens poker together.
                if (PokerUnlock.Fresh)
                    box.x += UnlockGloveNudgeX(PhoneArea.W, PhoneArea.H);
                CoachTapAt(box, pokerText, dt, null);
                return;
            }
            if (_dailyIntroLive)
            {
                // The claim plate flips to Claimed in the same frame the spin
                // starts. The tip and the glove leave with that word.
                if (_dailyOpen && DailyBonus.ClaimedToday)
                {
                    _gloveVis = false;
                    DropGlovePress();
                    if (string.Equals(_cueLine, DailyClaimLine))
                        _cueLine = null;
                    return;
                }
                float handS = DeviceFit.Ui();
                bool onClaim = _dailyOpen;
                // First frame the card is up. The gift tap just faded the hand on the
                // rail; Claim is the target now, so that fade must not finish there.
                bool enteredClaim = onClaim && !_dailyGloveOnClaim;
                if (onClaim != _dailyGloveOnClaim)
                {
                    _dailyGloveOnClaim = onClaim;
                    _glovePhase = 0f;
                    _gloveDip = 0f;
                    _tapSent = false;
                }
                if (enteredClaim)
                    DropRailFadeForClaim();
                LessonLine(onClaim ? DailyClaimLine : DailyIntroLine);
                _gloveInward = !onClaim;
                if (onClaim)
                {
                    DailyLayout(handS, out _, out var claimFlower, out _, out _);
                    var claimDisc = FlowerDisc(claimFlower, 0f);
                    var claimFace = claimDisc.width > 2f ? claimDisc : claimFlower;
                    CoachTapAt(claimFace, CoachTapLabel(claimFace), dt, null);
                }
                else
                {
                    // Same rect DrawDailyRail paints and HitPad tests. The fingertip
                    // is the pivot, so the center is the contact. The tap still arcs
                    // over the top and arrives straight down.
                    // Wait for the rail to finish growing in (same gate as hive): the rect
                    // moves and scales while it slides, so a tap there could miss the
                    // spot the glove showed. The glove's tap check is the real tap rect.
                    var box = SplashDailyRect();
                    if (!RailGloveSettled(RailDaily, box)) return;
                    // The coin ink sits beside this icon. Both painted frames
                    // have to miss it, and on 820+safe the logo too.
                    _dailyTapKeep = HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
                    var logo = HomeLogoRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
                    CoachTapAt(box, logo, dt, null);
                }
                return;
            }
            if (TickPokerPageTutor(dt)) return;
            if (TickPokerDealHint(dt)) return;
            if (TickPokerBackHint(dt)) return;
            if (_pestCue != 0)
            {
                PlacePestGlove(dt);
                return;
            }
            // Caption only. The soft glow marks the leafy branch. No glove, no tap cue.
            if (_leafIntro)
            {
                PlaceLeafGlow();
                return;
            }
            if (_levelHive || !_cueHand || !CoachView(out var view) || _garden.Cam == null)
            {
                _gloveVis = false;
                CoachHideGlow();
                return;
            }

            CoachFocus(view, out var aim, out var glow, out float dx, out float dy);
            var cam = _garden.Cam;
            float span = cam.orthographicSize * 2f;
            float ppu = span > 0.01f ? PhoneArea.H / span : 60f;
            _cueHolePx = 0.5f * Mathf.Sqrt(dx * dx + dy * dy) * ppu * 1.06f;
            _cueAimWorld = aim;
            var screen = cam.WorldToScreenPoint(aim);
            _cueAimGui = new Vector2(screen.x, PhoneArea.H - screen.y);
            var holeScreen = cam.WorldToScreenPoint(glow);
            _cueHoleGui = new Vector2(holeScreen.x, PhoneArea.H - holeScreen.y);

            ShowCoachGlow(glow, dx, dy);

            float s = DeviceFit.Ui();
            if (GardenGlove(_cueAimGui, dt, s, FnCueTap()))
            {
                _coachGlowKick = 1f;
                CoachSpawnRipple(_cueAimWorld);
                float pulse = 0.5f + 0.5f * Mathf.Sin(AdPause.Unscaled * (Mathf.PI * 2f / 1.35f));
                float breathe = 0.94f + 0.08f * pulse;
                const float spread = 1.75f;
                float flash = (0.40f + 0.28f * pulse + 0.62f) * EaseOutCubic(_coachFade);
                if (flash > 1f) flash = 1f;
                _coachGlow.transform.localScale = new Vector3(dx * breathe * spread * 1.12f, dy * breathe * spread * 1.12f, 1f);
                _coachGlow.color = new Color(1f, 0.91f, 0.46f, flash);
            }
        }

        // Soft gold falloff under a branch. Not a pointer. The leaf lesson and the
        // garden coach share it. A glove tap may flash the same sprite afterward.
        void ShowCoachGlow(Vector3 glow, float dx, float dy)
        {
            CoachEnsureGlow();
            float pulse = 0.5f + 0.5f * Mathf.Sin(AdPause.Unscaled * (Mathf.PI * 2f / 1.35f));
            float breathe = 0.94f + 0.08f * pulse;
            // Quad is larger than the limb so the soft falloff, not the hard edge, covers it.
            const float spread = 1.75f;
            float kick = _coachGlowKick;
            float pop = 1f + 0.12f * kick;
            _coachGlow.enabled = true;
            _coachGlow.transform.position = glow;
            _coachGlow.transform.localScale = new Vector3(dx * breathe * spread * pop, dy * breathe * spread * pop, 1f);
            float a = (0.40f + 0.28f * pulse + 0.62f * kick) * EaseOutCubic(_coachFade);
            if (a > 1f) a = 1f;
            _coachGlow.color = new Color(1f, 0.91f, 0.46f, a);
        }

        // Shared rail-lesson gate (hive, daily, poker): true once the rail button has stopped sliding.
        // Until then a visible hand fades out where it is and a hidden one stays hidden.
        bool RailGloveSettled(int rail, Rect box, bool extra = true)
        {
            bool settled = _railInit && RailSettled(rail) && extra
                && box.width > 12f && box.height > 12f;
            if (settled) return true;
            if ((_gloveAct == TutorGloveAct.Live || _gloveAct == TutorGloveAct.Reappear)
                && _gloveVis && _gloveAlpha > 0.03f)
                GloveStartFadeOut();
            else if (_gloveAct != TutorGloveAct.FadeOutOnTap)
            {
                GloveVeilReset();
                _gloveVis = false;
            }
            _glovePoseFrame = -1;
            return false;
        }

        // First bonus-branch ad card only. The flag sticks even if they close without watching.
        void ArmAdHand()
        {
            if (PlayerPrefs.GetInt(CoachAdHandKey, 0) != 0) return;
            PlayerPrefs.SetInt(CoachAdHandKey, 1);
            PlayerPrefs.Save();
            _adHand = true;
            _tutorialWatchReopen = false;
            if (_gift == GiftFace.Card)
                _tutorialOfferSeen = true;
            _coachFade = 0f;
            _gloveReady = false;
            _gloveWiggle = 0f;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _coachGlowKick = 0f;
            _coachLineHeld = false;
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueLine = null;
            _cueBranch = -1;
            _gloveVis = false;
            DropGlovePress();
            CoachHideGlow();
            CoachHideRipples();
        }

        void DismissAdHand() => DropAdHand(true);

        // armGuard is the player dismiss. A restart teardown passes false.
        void DropAdHand(bool armGuard)
        {
            if (!_adHand) return;
            _adHand = false;
            _tutorialOfferSeen = false;
            _tutorialWatchReopen = false;
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            if (armGuard) NoteLessonDismiss(CoachStep.AdHand);
        }

        // Hard hide. A fade that was still running does not keep a frozen hand.
        void GloveVeilReset()
        {
            _gloveAct = TutorGloveAct.None;
            _gloveAlpha = 0f;
            _gloveFadeFrom = 0f;
            _gloveActT = 0f;
            _gloveLockOn = false;
            _gloveFaceOn = false;
            _gloveHoldPose = false;
            _gloveHoldDip = 0f;
            _gloveClaimFrame = -1;
            _gloveStepLine = null;
            _gloveStepBranch = -1;
            _gloveStepFromLeft = false;
            _gloveStepApproach = float.NaN;
            _gloveLockAim = Vector2.zero;
            _gloveStepAim = Vector2.zero;
            _gloveTapFrame = -1;
            _gloveTapRectOn = false;
            _gloveTapHit = null;
            _gloveTapRect = default;
            _glovePestKind = 0;
        }

        // Local pose (tip pixel at pivot) then the caller's GUI matrix outside it.
        // GuiBase is a horizontal pillar shift on iPad. Multiplying it inside the
        // rotation turns that shift into a vertical miss. Phones pass identity.
        public static Matrix4x4 GloveDrawMatrix(Vector2 pivot, float angDeg, float sx, float sy, Matrix4x4 guiBase)
        {
            var fro = Matrix4x4.TRS(new Vector3(-pivot.x, -pivot.y, 0f), Quaternion.identity, Vector3.one);
            var scale = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(sx, sy, 1f));
            var rot = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, angDeg), Vector3.one);
            var to = Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0f), Quaternion.identity, Vector3.one);
            return guiBase * to * rot * scale * fro;
        }

        // How far the Claim approach starts from the seat, in hand-heights.
        // The shared near-start can sit almost on the button, so stills match.
        public const float ClaimGloveMinHands = 1.15f;

        // Perch set along its approach at ClaimGloveMinHands, then kept inside
        // the safe rect. A longer perch is pulled in so the hop stays one hand.
        public static Vector2 ClaimGloveStart(Vector2 perch, Vector2 aim, float dh, Rect safe)
        {
            float want = ClaimGloveMinHands * Mathf.Max(8f, dh);
            var d = perch - aim;
            float len = d.magnitude;
            Vector2 p = len < 0.001f
                ? aim + new Vector2(-want * 0.72f, want * 0.70f)
                : aim + d * (want / len);
            float pad = Mathf.Max(8f, dh) * 0.42f;
            float x0 = safe.xMin + pad, x1 = safe.xMax - pad;
            float y0 = safe.yMin + pad, y1 = safe.yMax - pad;
            if (x1 < x0) { x0 = safe.center.x; x1 = x0; }
            if (y1 < y0) { y0 = safe.center.y; y1 = y0; }
            p.x = Mathf.Clamp(p.x, x0, x1);
            p.y = Mathf.Clamp(p.y, y0, y1);
            return p;
        }

        // Claim travel in GUI space. t = 0 is the start pose, t = 1 is exactly the
        // seat beside the word. The bow sits above the higher end (y down) so a
        // mid frame is off the straight chord. archPx is the control height, not
        // the mid-frame height.
        public static Vector2 ClaimGloveArc(Vector2 start, Vector2 aim, float t, float archPx)
        {
            t = Mathf.Clamp01(t);
            float high = Mathf.Min(start.y, aim.y);
            float bow = archPx > 1f ? archPx : 28f;
            var ctrl = new Vector2((start.x + aim.x) * 0.5f, high - bow);
            float u = 1f - t;
            return start * (u * u) + ctrl * (2f * u * t) + aim * (t * t);
        }

        // True from the press until this poke wraps. The lift and the pause are
        // still this poke. The next hover is not, and nothing here holds the hand.
        public static bool ClaimGloveTravelDone(float phase)
        {
            return phase >= TapHover + TapPress - 0.0001f && phase < TapCycle;
        }

        // Shared poke clock (hover, press, lift, pause). Garden gloves wrap this
        // while their cue is up. The Claim hand uses the same clock.
        public static float ClaimGloveCycle => TapCycle;

        // phase 0 is the start pose. Values past one poke fold back into it.
        public static float ClaimGloveWrap(float phase)
        {
            float cycle = TapCycle;
            if (cycle <= 0.0001f || phase <= 0f) return 0f;
            float w = phase % cycle;
            return w < 0f ? w + cycle : w;
        }

        // 0 at the start pose, 1 at the seat, then back to 0 on the lift. Wrapping
        // phase repeats that poke instead of holding the press.
        public static float ClaimGloveTravelAt(float phase) => TapTravel(ClaimGloveWrap(phase));

        // Fingertip on the Claim poke. start is the wind-up, seat is the offset
        // aim, phase is the shared clock. GuiBase is applied later, outside this.
        public static Vector2 ClaimGlovePose(Vector2 start, Vector2 seat, float phase, float archPx)
            => ClaimGloveArc(start, seat, ClaimGloveTravelAt(phase), archPx);

        // The gift tap fades the hand on the rail medal. The card is open on this
        // frame and Claim is the target, so that fade (or a still-live rail pose)
        // must not finish off the button. Hidden lets CoachGloveAt start the Claim
        // arc this frame. Only the frame the card opens calls this.
        void DropRailFadeForClaim()
        {
            if (_gloveFadeDismissed) return;
            if (_gloveAct != TutorGloveAct.FadeOutOnTap
                && _gloveAct != TutorGloveAct.Live
                && _gloveAct != TutorGloveAct.Reappear)
                return;
            _gloveAct = TutorGloveAct.Hidden;
            _gloveAlpha = 0f;
            _gloveHoldPose = false;
            _gloveReady = false;
            _gloveVis = false;
            _gloveHidStep = -1;
            DropGlovePress();
        }

        // Freeze the drawn pose and drop alpha. A second tap does not restart it.
        // None still fades if a draw is up, so a veil miss cannot leave a stuck hand.
        void GloveStartFadeOut()
        {
            if (_gloveFadeDismissed) return;
            if (_gloveAct == TutorGloveAct.FadeOutOnTap || _gloveAct == TutorGloveAct.Hidden)
                return;
            if (_gloveAlpha <= 0.03f)
            {
                _gloveAlpha = 0f;
                _gloveAct = TutorGloveAct.Hidden;
                _gloveVis = false;
                _gloveHoldPose = false;
                _gloveReady = false;
                DropGlovePress();
                return;
            }
            _gloveFadeFrom = _gloveAlpha;
            _gloveActT = 0f;
            _gloveFadeStep = LiveCoachStep();
            _gloveAct = TutorGloveAct.FadeOutOnTap;
            _gloveHoldPose = true;
            _gloveHoldDip = _gloveDip;
            _gloveVis = true;
            _gloveReady = false;
        }

        // Fade starts on the valid tap frame. Hop land, board settle, and pest cues
        // must not be the first time the hand hides. A miss does not count.
        // Pressed drops the pointer delivered on resume, so backgrounding is not a tap.
        void NoteGloveTap()
        {
            // Dismiss already won this tap. Starting a fade now would bring the hand back.
            if (_gloveFadeDismissed) return;
            if (!Pressed(out var screen)) return;
            if (_gloveAct != TutorGloveAct.Live && _gloveAct != TutorGloveAct.Reappear
                && _gloveAlpha <= 0.03f && !_gloveVis)
                return;
            if (!GloveTapHits(screen)) return;
            GloveStartFadeOut();
        }

        // One check for every lesson. The posing step armed either a GUI rect or a hit.
        // A target from the previous pose frame still counts: this runs before the step
        // re-arms, and that is the control the player was shown.
        bool GloveTapHits(Vector2 screen)
        {
            if (_gloveTapFrame < 0) return false;
            int age = Time.frameCount - _gloveTapFrame;
            if (age < 0 || age > 1) return false;
            if (_gloveTapHit != null) return _gloveTapHit(screen);
            if (!_gloveTapRectOn) return false;
            return _gloveTapRect.Contains(new Vector2(screen.x, PhoneArea.H - screen.y));
        }

        // Called from the live pose only. An early hide does not refresh it, so the
        // stamp expires and a later miss cannot fade a hand that is no longer up.
        void GloveArmTap(Rect guiRect, System.Func<Vector2, bool> hit)
        {
            if (hit != null)
            {
                _gloveTapHit = hit;
                _gloveTapRectOn = false;
                _gloveTapFrame = Time.frameCount;
                return;
            }
            _gloveTapHit = null;
            _gloveTapRect = guiRect;
            _gloveTapRectOn = guiRect.width > 1.5f && guiRect.height > 1.5f;
            _gloveTapFrame = _gloveTapRectOn ? Time.frameCount : -1;
        }

        System.Func<Vector2, bool> FnVipTap()
        {
            if (_fnVipTap == null) _fnVipTap = VipGloveTap;
            return _fnVipTap;
        }

        System.Func<Vector2, bool> FnCueTap()
        {
            if (_fnCueTap == null) _fnCueTap = CueGloveTap;
            return _fnCueTap;
        }

        System.Func<Vector2, bool> FnPestTap()
        {
            if (_fnPestTap == null) _fnPestTap = PestGloveTap;
            return _fnPestTap;
        }

        System.Func<Vector2, bool> FnAdoptTap()
        {
            if (_fnAdoptTap == null) _fnAdoptTap = AdoptGloveTap;
            return _fnAdoptTap;
        }

        // Disc plus the ribbon. The square corners outside the rim are not the button.
        bool VipGloveTap(Vector2 screen)
        {
            var box = SplashNoAdsRect();
            if (box.width < 12f) box = SplashRailSeat(RailVip);
            if (box.width < 2f) return false;
            return VipContains(box, new Vector2(screen.x, PhoneArea.H - screen.y));
        }

        // Branch or gift limb. Reads the cue still showing this frame.
        // The hop has not advanced it yet. The leaf lesson has no glove target.
        bool CueGloveTap(Vector2 screen)
        {
            var cam = _garden.Cam != null ? _garden.Cam : Camera.main;
            if (cam == null || _board == null) return false;
            var world = (Vector2)cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            if (_cueGift)
            {
                int branch = _cueBranch;
                if (branch < 0) return false;
                int other = OtherGiftBranch(branch);
                int hit = HitGiftSign(world);
                if (hit == branch || (other >= 0 && hit == other)) return true;
                if (NearGift(branch, world)) return true;
                return other >= 0 && NearGift(other, world);
            }
            if (_cueBranch < 0) return false;
            return HitBranch(world) == _cueBranch;
        }

        // Kind is the pest the hand was pointing at. Dismiss clears _pestCue in
        // Update, before this check, and must not make the real tap miss.
        bool PestGloveTap(Vector2 screen)
        {
            int kind = _glovePestKind;
            if (kind == 0) return false;
            var cam = _garden.Cam != null ? _garden.Cam : Camera.main;
            if (cam == null) return false;
            var world = (Vector2)cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            if (kind == PestCueSparrow && SparrowView.Live != null)
                return PestHit(SparrowView.Live.transform, world);
            if (kind == PestCueHawk && HawkView.Live != null)
                return PestHit(HawkView.Live.transform, world);
            if (kind == PestCueOstrich && _garden.Ostrich != null)
                return PestHit(_garden.Ostrich.Aim, world);
            return false;
        }

        void TickGloveAct(float dt)
        {
            if (dt < 0f) dt = 0f;
            // The lesson moved. Drop the hand now, and do not arm the return timer.
            if (_gloveFadeDismissed && _gloveAct != TutorGloveAct.None && _gloveAct != TutorGloveAct.Hidden)
            {
                _gloveAlpha = 0f;
                _gloveAct = TutorGloveAct.Hidden;
                _gloveVis = false;
                DropGlovePress();
                _gloveHoldPose = false;
                _gloveReady = false;
                _gloveHidStep = -1;
                return;
            }
            if (_gloveAct == TutorGloveAct.FadeOutOnTap)
            {
                _gloveActT += dt;
                float u = GloveFadeOutDur > 0f ? _gloveActT / GloveFadeOutDur : 1f;
                if (u >= 1f)
                {
                    _gloveAlpha = 0f;
                    _gloveAct = TutorGloveAct.Hidden;
                    _gloveVis = false;
                    _gloveHoldPose = false;
                    _gloveReady = false;
                    DropGlovePress();
                    // Claim tap: the hand stayed on the button for this fade. The spin
                    // starts now, and the lesson ends. Do not arm a return on the rail.
                    if (_dailyGloveThroughTap)
                    {
                        FinishClaimGloveTap();
                        return;
                    }
                    _gloveHidStep = CoachPress.ReturnStep(_gloveFadeStep, LiveCoachStep(), _gloveFadeDismissed);
                    _gloveHidAt = AdPause.Unscaled;
                    return;
                }
                _gloveAlpha = _gloveFadeFrom * (1f - u);
                _gloveVis = true;
                return;
            }
            if (_gloveAct == TutorGloveAct.Hidden)
            {
                // Build 85: a faded glove whose tap did not move the lesson on (the press was
                // blocked or missed the control) comes back, so a forced step can never be
                // left with its caption up and no hand. A step that advanced re-poses anyway.
                if (!_gloveFadeDismissed && _gloveHidStep >= 0 && LiveCoachStep() == _gloveHidStep && !Pressed(out _)
                    && AdPause.Unscaled - _gloveHidAt > GloveReturnSec)
                {
                    _gloveHidStep = -1;
                    GloveVeilReset();
                    _gloveVis = false;
                    DropGlovePress();
                    GloveReturns++;
                }
                return;
            }
            if (_gloveAct != TutorGloveAct.Reappear) return;
            _gloveActT += dt;
            float dur = GloveFadeInDur > 0f ? GloveFadeInDur : 0.18f;
            _gloveAlpha = Mathf.Clamp01(_gloveActT / dur);
            if (_gloveAlpha >= 1f)
            {
                _gloveAlpha = 1f;
                _gloveAct = TutorGloveAct.Live;
            }
        }

        // True when this aim is a real step start, not a default, a cleared cue,
        // or the leftover branch while a hop or pest is still settling.
        bool GloveStepReady(Vector2 aim)
        {
            if (float.IsNaN(aim.x) || float.IsNaN(aim.y)) return false;
            if (aim.sqrMagnitude < 1f) return false;
            if (aim.x < -80f || aim.x > PhoneArea.W + 80f) return false;
            if (aim.y < -80f || aim.y > PhoneArea.H + 80f) return false;
            if (!string.IsNullOrEmpty(_gloveStepLine) && string.IsNullOrEmpty(_cueLine))
                return false;
            return true;
        }

        // Same lesson target. A bobbing bird is not a new step.
        bool GloveSameStep(Vector2 aim, float s, bool fromLeft, float approachDeg)
        {
            if (!_gloveLockOn || _gloveAct == TutorGloveAct.None) return false;
            if (!string.Equals(_cueLine, _gloveStepLine)) return false;
            if (_cueBranch != _gloveStepBranch) return false;
            if (fromLeft != _gloveStepFromLeft) return false;
            bool angled = !float.IsNaN(approachDeg);
            bool was = !float.IsNaN(_gloveStepApproach);
            if (angled != was) return false;
            if (angled && Mathf.Abs(Mathf.DeltaAngle(approachDeg, _gloveStepApproach)) > 2f) return false;
            float lim = 64f * s;
            return (aim - _gloveStepAim).sqrMagnitude <= lim * lim;
        }

        // Wind-up stays within a bit over one hand of the fingertip. Farther than
        // that, a narrow phone parks the hand on the screen edge or the caption.
        static void KeepPerchNear(ref Vector2 rest, Vector2 aim, float s)
        {
            float max = 1.15f * GloveDh(s);
            var d = rest - aim;
            float len = d.magnitude;
            if (len <= max || len < 0.01f) return;
            rest = aim + d * (max / len);
        }

        // Arc start for this aim. Drawn once, then left alone while the hand is visible.
        void GloveLockPose(Vector2 aimGui, float s, float perchLift, bool fromLeft, float approachDeg)
        {
            _cueAimGui = aimGui;
            _gloveApproach = approachDeg;
            _glovePerchLift = perchLift;
            _gloveFromLeft = fromLeft;
            NaturalGlovePose(s, out var rest, out var away, out bool mirror, out float ang);
            _gloveMirror = mirror;
            _glovePosing = true;
            ClearGloveOfCaption(_cueAimGui, s, ref rest, ref away, ref _gloveMirror, ref ang, approachDeg);
            _glovePosing = false;
            bool angled = !float.IsNaN(approachDeg);
            // The avoidance perch can sit on the screen edge, the caption, or the
            // next control. The fingertip still lands on the aim; the wind-up has
            // to start beside that same control or the poke never rests there.
            KeepPerchNear(ref rest, aimGui, s);
            _gloveRest = rest;
            _gloveRestAng = ang;
            _gloveAway = away;
            _gloveAng = ang;
            _gloveAngVel = 0f;
            _gloveVel = Vector2.zero;
            if (angled)
            {
                float dh = GloveDh(s);
                var safe = CoachSafeGui(8f * s);
                var start = GloveEntryPoint(rest, aimGui, away, dh);
                float pad = dh * 0.42f;
                float x0 = safe.xMin + pad;
                float x1 = safe.xMax - pad;
                float y0 = safe.yMin + pad;
                float y1 = safe.yMax - pad;
                if (x1 < x0) { x0 = safe.center.x; x1 = x0; }
                if (y1 < y0) { y0 = safe.center.y; y1 = y0; }
                if (_gloveEntryOverrideOn) start = _gloveEntryOverride;
                else
                {
                    start.x = Mathf.Clamp(start.x, x0, x1);
                    start.y = Mathf.Clamp(start.y, y0, y1);
                }
                if (_gloveEntryOverrideOn)
                {
                    // Keep the medal's x. The shared pad would shove this hop right, into the tip.
                    // The below-shove and near-start scale would also walk it off the hitbox.
                    if (PhoneArea.W > 4f) start.x = Mathf.Clamp(start.x, 0f, PhoneArea.W);
                    float yLim = PhoneArea.H > 4f ? PhoneArea.H : y1;
                    start.y = Mathf.Clamp(start.y, 0f, yLim);
                    _gloveTip = start;
                }
                else
                {
                    float below = _cueAimGui.y + 28f * s;
                    if (start.y < below) start.y = Mathf.Min(y1, below);
                    // b120: angled starts stay snug to the target. A whole-screen entry
                    // used to cross the phone.
                    _gloveTip = AngledStartSnug(start, aimGui, s, safe);
                }
            }
            else
                _gloveTip = GloveNearStart(rest, aimGui, s, ang, _gloveMirror);
            // Facing is the perch-to-aim line, locked before fade-in draws a pixel.
            float faceDh = GloveDh(s);
            float faceDw = GloveDrawW(faceDh);
            Vector2 facePerch = _gloveTip;
            CommitApproachFace(ref facePerch, aimGui, faceDh, faceDw, PhoneArea.W, PhoneArea.H, _gloveMirror,
                out float faceAng, out bool faceMirror);
            _gloveTip = facePerch;
            // Claim and Upgrade: keep a start the player can see leave, then bow
            // onto the seat. Claim's poke clock loops that path. Other lessons
            // keep the shared near-start.
            if (string.Equals(_cueLine, DailyClaimLine) || string.Equals(_cueLine, AlbumUpgradeLine))
                _gloveTip = ClaimGloveStart(_gloveTip, aimGui, faceDh, CoachSafeGui(8f * s));
            _gloveShown = _gloveTip;
            _gloveFaceOn = true;
            _gloveFaceAng = faceAng;
            _gloveFaceMirror = faceMirror;
            _gloveMirror = faceMirror;
            _gloveRestAng = faceAng;
            _gloveAng = faceAng;
            _gloveShownAng = faceAng;
            var faceAway = _gloveTip - aimGui;
            if (faceAway.sqrMagnitude > 1f) _gloveAway = faceAway.normalized;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _gloveSettled = false;
            _gloveReady = true;
            _gloveBranch = _cueBranch;
            _gloveLockOn = true;
            _gloveHoldPose = false;
            _gloveLockAim = aimGui;
            _gloveStepAim = aimGui;
            _gloveStepLine = _cueLine;
            _gloveStepBranch = _cueBranch;
            _gloveStepFromLeft = fromLeft;
            _gloveStepApproach = approachDeg;
            // A new pose owns the hand. The previous lesson's dismiss no longer holds it.
            _gloveFadeDismissed = false;
            _pokerBackGloveHeld = false;
        }

        // Middle of the right edge, fully inside the safe rect (the clamp in GloveLockPose keeps the whole hand on screen).
        public static Vector2 GloveMiddleRightEntry(Rect safe) => new Vector2(safe.xMax, safe.center.y);

        // Poker Back hop, in hand-heights, straight up onto the medal. Shorter than the
        // old middle-right run. The hand hangs below the fingertip, in the left column.
        public const float PokerBackGloveHopHands = 0.50f;

        // Layout clearance for the upright hand, not the settle. The pivot used
        // to sit a full nudge left of center; the medal is still seated for that.
        public const float PokerBackPhoneTipNudgeX = -18f;
        public const float PokerBackPhoneTipNudgeY = -19f;

        // Phones: fingertip this far up-left of the medal center. More than the
        // 8px glove-snug gap, and still ~10px inside a 44px hit (not on the rim).
        // The upright hand hangs below the tip, so the palm sits under the word.
        public const float PokerBackInsideNudge = 16f;

        // Fingertip just outside the medal. The painted hand, rest and pressed,
        // stays off the medal on every window, including the 820 pillar.
        public static Vector2 PokerBackSettleAim(Vector2 medalCenter, Rect medal, float windowW, float windowH)
        {
            if (medal.width < 4f || medal.height < 4f) return medalCenter;
            float s = DeviceFit.Ui(windowW, windowH);
            if (TryPointOutside(medal, false, null, windowW, windowH, s, 0f, 0f, out var right))
                return right;
            if (TryPointOutside(medal, true, null, windowW, windowH, s, 0f, 0f, out var left))
                return left;
            return right;
        }

        // Where the hop begins: directly under the medal. The settle (after the hop) is
        // the medal itself, so this point is only the approach.
        public static Vector2 PokerBackGloveStart(Vector2 aim, float s, Rect safe, float screenW, float screenH)
        {
            float dh = Mathf.Max(8f, GloveDh(s));
            float dw = GloveDrawW(dh);
            float hop = PokerBackGloveHopHands * dh;
            float pad = dh * 0.42f;
            GlovePadRange(safe, pad, out _, out _, out float y0, out float y1);
            // Stay on the medal's x. The safe pad would shove a top-left aim right, into the tip.
            var start = new Vector2(aim.x, aim.y + hop);
            if (screenW > 4f)
                start.x = Mathf.Clamp(start.x, 0f, screenW);
            start.y = Mathf.Clamp(start.y, Mathf.Min(y0, aim.y), y1);
            // A downward shove does not pull a hand back in from the left edge,
            // and it makes this hop longer than the old middle-right run.
            // Only keep a step that actually reduces overflow.
            if (screenW > 4f && screenH > 4f && dw > 1f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float ang = GloveApproachDeg(start, aim);
                    float over = GloveQuadOverflow(start, ang, false, dw, dh, screenW, screenH);
                    if (over <= 0.5f) break;
                    float next = start.y + dh * 0.04f;
                    if (next > y1) break;
                    var trial = start;
                    trial.y = next;
                    float trialOver = GloveQuadOverflow(trial, GloveApproachDeg(trial, aim), false, dw, dh, screenW, screenH);
                    if (trialOver >= over - 0.05f) break;
                    start.y = next;
                }
            }
            start.x = aim.x;
            start.y = Mathf.Clamp(start.y, Mathf.Min(y0, aim.y), y1);
            return start;
        }

        // Union of the settle pose and the short rise under it. The tip plate stays out of this lane.
        public static Rect PokerBackGloveLane(Vector2 aim, float s)
        {
            float dh = Mathf.Max(8f, GloveDh(s));
            float hop = PokerBackGloveHopHands * dh;
            var start = new Vector2(aim.x, aim.y + hop);
            Rect box = GloveAuditBox(aim, 0f, dh, 0f);
            box = UnionRect(box, GloveAuditBox(aim, 0f, dh, 1f));
            box = UnionRect(box, GloveAuditBox(start, 0f, dh, 0f));
            box = UnionRect(box, GloveAuditBox(start, 0f, dh, 1f));
            return box;
        }

        // Back tip plate. Starts above the settled hand and sits to the right of the
        // medal and the glove lane, so the two never share a pixel. A screen-bottom
        // band sits under the hand (tip_above_glove fails). iPhone and iPad share this
        // Back-adjacent seat; the plate may still be tall.
        public static Rect PokerBackTipBand(float w, float h, Rect safe, float s, float bandH, Rect back, Vector2 aim)
        {
            if (s < 0.01f) s = 1f;
            if (bandH < 8f) bandH = 8f;
            var lane = aim.sqrMagnitude > 1f ? PokerBackGloveLane(aim, s) : back;
            float gap = 12f * s;
            float top = 8f;
            if (safe.height > 2f)
            {
                float guiTop = h - safe.yMax;
                if (guiTop > top) top = guiTop;
            }
            float left = Mathf.Max(back.xMax, lane.xMax) + gap;
            float textW = Mathf.Min(w * 0.72f, Mathf.Max(180f, w - left));
            if (w - left < textW * 0.85f)
                left = Mathf.Max(8f, w - textW);
            float laneRight = Mathf.Max(back.xMax, lane.xMax) + gap;
            if (left < laneRight) left = laneRight;
            float width = Mathf.Max(48f, w - left);
            if (left + width > w) width = Mathf.Max(48f, w - left);
            float y = top;
            // When the hand starts lower, keep the whole plate above it.
            float room = lane.yMin - gap - y;
            if (room > 48f * s)
                bandH = Mathf.Min(bandH, room);
            return new Rect(left, y, width, bandH);
        }

        static void GlovePadRange(Rect safe, float pad, out float x0, out float x1, out float y0, out float y1)
        {
            x0 = safe.xMin + pad;
            x1 = safe.xMax - pad;
            y0 = safe.yMin + pad;
            y1 = safe.yMax - pad;
            if (x1 < x0) { x0 = safe.center.x; x1 = x0; }
            if (y1 < y0) { y0 = safe.center.y; y1 = y0; }
        }

        // True when the locked approach (one angle for the whole hop) misses `banner`
        // at the rest, along the straight poke, and on the medal, dip up or down.
        public static bool PokerBackFlightClears(Vector2 start, Vector2 aim, float s, Rect banner)
        {
            if (banner.width < 1f || banner.height < 1f) return true;
            float dh = Mathf.Max(8f, GloveDh(s));
            float ang = GloveApproachDeg(start, aim);
            float gap = CaptionLayout.GloveBannerGap * s;
            var grown = new Rect(banner.x - gap, banner.y - gap, banner.width + gap * 2f, banner.height + gap * 2f);
            for (int i = 0; i <= 4; i++)
            {
                var p = Vector2.Lerp(start, aim, i / 4f);
                if (GloveAuditBox(p, ang, dh, 0f).Overlaps(grown)) return false;
                if (GloveAuditBox(p, ang, dh, 1f).Overlaps(grown)) return false;
            }
            return true;
        }

        // b120: angled starts obey the same near-start cap as plain gloves (GloveNearStartHands, 0.5x travel).
        public static Vector2 AngledStartSnug(Vector2 start, Vector2 aim, float s, Rect safe)
            => GloveNearStartPoint(start, aim, s, safe);

        // Longest start-to-target run for a non-angled glove, in hand-heights. ClearGloveOfCaption's shove loop can push the
        // perch outward without limit; this keeps the hand close to what it points at.
        const float GloveNearStartHands = 1.6f;

        // Pure: rest pulled in along the aim line to at most GloveNearStartHands * GloveDh, then clamped to the safe rect
        // (same pad the angled start uses). Testable without a live app.
        public static Vector2 GloveNearStartPoint(Vector2 rest, Vector2 aim, float s, Rect safe)
        {
            float dh = GloveDh(s);
            float cap = GloveNearStartHands * dh;
            var d = rest - aim;
            float len = d.magnitude;
            var p = rest;
            if (len > cap && len > 0.0001f) p = aim + d * (cap / len);
            p = GloveScaleTravel(p, aim, dh);
            float pad = dh * 0.42f;
            float x0 = safe.xMin + pad, x1 = safe.xMax - pad, y0 = safe.yMin + pad, y1 = safe.yMax - pad;
            if (x1 < x0) { x0 = safe.center.x; x1 = x0; }
            if (y1 < y0) { y0 = safe.center.y; y1 = y0; }
            p.x = Mathf.Clamp(p.x, x0, x1);
            p.y = Mathf.Clamp(p.y, y0, y1);
            return p;
        }

        // The non-angled glove's start: capped near the target, but never onto the adopt bird (GloveHitsAdoptBird stays the gate).
        Vector2 GloveNearStart(Vector2 rest, Vector2 aim, float s, float ang, bool mirror)
        {
            var near = GloveNearStartPoint(rest, aim, s, CoachSafeGui(8f * s));
            if (GloveHitsAdoptBird(near, ang, s, mirror) && !GloveHitsAdoptBird(rest, ang, s, mirror))
            {
                // Step back out along the same line only as far as needed to clear the bird (not all the way to rest).
                for (int i = 1; i <= 6; i++)
                {
                    var q = Vector2.Lerp(near, rest, i / 6f);
                    if (!GloveHitsAdoptBird(q, ang, s, mirror)) return SeatGloveInside(q, ang, mirror, GloveDh(s), GloveAuditDw(GloveDh(s)), PhoneArea.W, PhoneArea.H);
                }
                return SeatGloveInside(rest, ang, mirror, GloveDh(s), GloveAuditDw(GloveDh(s)), PhoneArea.W, PhoneArea.H);
            }
            return SeatGloveInside(near, ang, mirror, GloveDh(s), GloveAuditDw(GloveDh(s)), PhoneArea.W, PhoneArea.H);
        }

        // Pull a glove pivot toward the screen until its quad clears the edges.
        // The settle aim is not passed through here, so the fingertip can still land on the button.
        public static Vector2 SeatGloveInside(Vector2 pivot, float ang, bool mirror, float dh, float dw, float screenW, float screenH)
        {
            if (screenW < 8f || screenH < 8f || dh < 2f || dw < 2f) return pivot;
            var p = pivot;
            var center = new Vector2(screenW * 0.5f, screenH * 0.5f);
            for (int i = 0; i < 16; i++)
            {
                if (GloveQuadOverflow(p, ang, mirror, dw, dh, screenW, screenH) <= 0.5f) return p;
                p = Vector2.Lerp(p, center, 0.18f);
            }
            return p;
        }

        void GloveBeginReappear(Vector2 aimGui, float s, float perchLift, bool fromLeft, float approachDeg)
        {
            GloveLockPose(aimGui, s, perchLift, fromLeft, approachDeg);
            _gloveAct = TutorGloveAct.Reappear;
            _gloveActT = 0f;
            _gloveAlpha = 0f;
            _gloveFadeFrom = 0f;
            _gloveVis = false;
        }

        // Shared pose for every glove: tap, hive, daily, gift, hawk, sparrow,
        // and the home avatar. aimGui is GUI space, y down. True on the frame the
        // fingertip lands. A tap on tapRect, or tapHit when set, fades the hand out
        // where it is. The next step fades in at the start of that step's arc.
        // perchLift replaces the shared rise. fromLeft keeps the hand on the left
        // when a nudge would flip it.
        // b123: the shared LOOK-AT pointer (the glove stays reserved for taps). Brandon (b114): a SOLID marker, flat top and
        // pointed bottom (map-pin / inverted-house), gold with a thin dark outline, gently hovering up and down on the
        // point of interest. It always points down at the target (the callers pass the spot to look at); other angles
        // would rotate the same shape via GUI.matrix. Painted immediately (OnGUI), so it never takes taps: the global
        // tutorial gate still lets only the focus target accept them.
        public const float CoachArrowWidth = 26f;     // flat top, px at UI scale 1
        public const float CoachArrowHeight = 34f;    // flat top to tip
        public const float CoachArrowShoulder = 16f;  // vertical run of the straight sides before the point starts
        public const float CoachArrowBobPeriod = 1.2f; // seconds per full up-and-down hover
        public const float CoachArrowBobAmp = 5f;     // +/- px at UI scale 1 (was ~3)

        // Eased hover offset in px (positive = down). A sine hover: slows at both ends of the bob, ~1.2 s per cycle.
        public static float CoachArrowBobOffset(float t, float k)
        {
            return Mathf.Sin(t * (2f * Mathf.PI / CoachArrowBobPeriod)) * CoachArrowBobAmp * k;
        }

        // Half width of the solid shape at 'down' px below the flat top (0 = top edge). Straight sides to the shoulder,
        // then a straight taper to a point at CoachArrowHeight. 0 outside the shape.
        public static float CoachArrowHalfWidth(float down, float k)
            => CoachArrowHalfWidth(down, k, CoachArrowHeight * k);

        public static float CoachArrowHalfWidth(float down, float k, float h)
        {
            float scale = h / Mathf.Max(0.0001f, CoachArrowHeight);
            float sh = CoachArrowShoulder * scale, hw = CoachArrowWidth * scale * 0.5f;
            if (down < 0f || down > h) return 0f;
            if (down <= sh) return hw;
            return hw * (h - down) / Mathf.Max(0.0001f, h - sh);
        }

        // The five corners (flat top left, top right, shoulder right, tip, shoulder left) for a given tip position.
        public static Vector2[] CoachArrowPolygon(Vector2 tip, float k)
        {
            float h = CoachArrowHeight * k, sh = CoachArrowShoulder * k, hw = CoachArrowWidth * k * 0.5f;
            return new[]
            {
                new Vector2(tip.x - hw, tip.y - h), new Vector2(tip.x + hw, tip.y - h),
                new Vector2(tip.x + hw, tip.y - h + sh), tip, new Vector2(tip.x - hw, tip.y - h + sh),
            };
        }

        void CoachArrowAt(Rect target, float s)
        {
            if (!GuiPaint() || target.width < 2f || target.height < 2f) return;
            float k = Mathf.Clamp(s, 1f, 2f);
            float bob = CoachArrowBobOffset(AdPause.Unscaled, k);
            var tip = new Vector2(target.center.x, target.y + Mathf.Min(target.height * 0.35f, 60f * k) + bob);
            float h = CoachArrowHeight * k;
            if (_pestCue == PestCueFire && _fireArrowH > 1f)
            {
                tip = _fireArrowTip;
                tip.y += bob;
                h = _fireArrowH;
                float fieldW = PhoneArea.W > 2f ? PhoneArea.W : 402f;
                float fieldH = PhoneArea.H > 2f ? PhoneArea.H : 874f;
                var plate = FireLessonPlate(fieldW, fieldH, PhoneArea.Safe);
                var scorch = BurnMark.GuiRect(fieldW, fieldH, _fireAim);
                float scorchTop = scorch.height > 2f ? scorch.yMin : tip.y + 8f;
                if (tip.y > scorchTop - 4f) tip.y = scorchTop - 4f;
                if (tip.y - h < plate.yMax + 2f) tip.y = plate.yMax + 2f + h;
            }
            var prevC = GUI.color;
            float rim = 2.5f * k;
            GUI.color = new Color(0.10f, 0.06f, 0.02f, 0.92f);
            CoachArrowFill(tip, k, rim, h);
            GUI.color = new Color(1f, 0.86f, 0.30f, 1f);
            CoachArrowFill(tip, k, 0f, h);
            GUI.color = prevC;
        }

        // Solid fill as stacked 1 px strips (OnGUI has no triangles); grow pads the outline pass on every side.
        static void CoachArrowFill(Vector2 tip, float k, float grow)
            => CoachArrowFill(tip, k, grow, CoachArrowHeight * k);

        static void CoachArrowFill(Vector2 tip, float k, float grow, float h)
        {
            float top = tip.y - h;
            int rows = Mathf.CeilToInt(h + grow * 2f);
            for (int i = 0; i < rows; i++)
            {
                float down = i - grow;
                float hw = CoachArrowHalfWidth(Mathf.Clamp(down + 0.5f, 0f, h), k, h) + grow;
                if (hw <= 0f) continue;
                GUI.DrawTexture(new Rect(tip.x - hw, top + down, hw * 2f, 1.25f), Texture2D.whiteTexture);
            }
        }

        void HideCoachTap()
        {
            _coachTapOn = false;
            _coachTapFrame = -1;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _gloveHoldDip = 0f;
            _tapSent = false;
            _gloveVis = false;
            _gloveTapRect = default;
            _gloveTapRectOn = false;
            _gloveTapHit = null;
            _gloveTapFrame = -1;
            _gloveHoldPose = false;
        }

        // Horizontal pointing finger. It sits beside the control and pokes
        // straight in until the fingertip meets the near edge, then draws back.
        // No perch, no wind-up, no GloveTravelScale. An empty rect hides it.
        // Coin ink for the next CoachTapAt only. Reflection calls the four-argument
        // method, so the Daily row is not a fifth parameter.
        Rect _dailyTapKeep;
        // Garden bird poke for the next CoachTapAt only (same one-shot as the Daily row).
        bool _gardenPalmDown;
        // Back medal press for the next CoachTapAt only: the fingertip lands on the button's middle.
        bool _pressCenter;

        // b126 (Brandon t490): the glove never travels on screen. A new seat
        // hides the hand (or fades it out), relocates it while alpha is near 0,
        // then shows it and pokes in place. The only visible motion is the poke
        // offset from that seat. Nearby seats use the same hide-then-show path.
        public const float GloveAnchorEps = 4f;

        public static bool VisibleGloveJumped(Vector2 prevAnchor, Vector2 nextAnchor, float alphaPrev, float alphaNext, float s)
        {
            if (alphaPrev < 0.03f || alphaNext < 0.03f) return false;
            return Vector2.Distance(prevAnchor, nextAnchor) > GloveAnchorEps * Mathf.Max(0.5f, s);
        }

        static bool GloveShouldFadeMove(Vector2 shown, Vector2 dest, bool vis, float alpha, float s)
        {
            if (!vis || alpha < 0.03f) return false;
            return Vector2.Distance(shown, dest) > GloveAnchorEps * Mathf.Max(0.5f, s);
        }

        bool CoachTapAt(Rect target, Rect avoid, float dt, System.Func<Vector2, bool> tapHit = null)
        {
            var keep = _dailyTapKeep;
            _dailyTapKeep = default;
            bool palmDown = _gardenPalmDown;
            _gardenPalmDown = false;
            bool pressCenter = _pressCenter;
            _pressCenter = false;
            if (target.width < 2f || target.height < 2f)
            {
                HideCoachTap();
                return false;
            }
            HudShaken(out var restartNow, out _);
            var homeNow = CornerAnchor.TopBarHome(restartNow, PhoneArea.W, PhoneArea.Safe);
            var giftNow = _gift == GiftFace.Card ? GiftCloseHit() : default;
            // Side poke: flat hand, the old travel and dip, fingertip on the
            // target's outer edge. GloveOutside is the below-or-beside seat for
            // the other coaches. This path is the one the garden and rail tests
            // measure.
            var pose = CoachTapSide(target, avoid, PhoneArea.W, PhoneArea.H, PhoneArea.Safe, homeNow, restartNow, giftNow, keep);
            if (palmDown && Mathf.Abs(Mathf.Abs(pose.Angle) - 90f) < 1.5f)
                pose.Mirror = GardenPalmDownMirror(pose.FromLeft);
            if (palmDown) pose = GardenPlaceOnBird(pose, target, PhoneArea.W, PhoneArea.H);
            if (keep.width > 2f)
            {
                var centered = pose;
                if (PressAtCenterNear(ref centered, target, avoid, keep, PhoneArea.W, PhoneArea.H, PhoneArea.Safe))
                {
                    // Flush 820: the hand still ends above the home plate.
                    var sf = PhoneArea.Safe;
                    float guiTop = sf.height > 2f ? Mathf.Min(PhoneArea.H - sf.yMax, PhoneArea.H - sf.yMin) : 0f;
                    pose = LiftDailyOffHomePlate(centered, PhoneArea.W, PhoneArea.H, sf, guiTop, DeviceFit.Ui(PhoneArea.W, PhoneArea.H));
                }
                else
                    pose = DailyPressOnMedal(pose, target, avoid, keep, PhoneArea.W, PhoneArea.H);
            }
            else if (pressCenter)
            {
                // The Back medal: its arrow label is the button, so the label is not a keep-out.
                var centered = pose;
                if (PressAtCenter(ref centered, target, default, default, PhoneArea.W, PhoneArea.H, PhoneArea.Safe))
                    pose = centered;
            }
            if (keep.width > 2f)
                pose = NudgeDailyPressToMedal(pose, target, avoid, keep, PhoneArea.W, PhoneArea.H);
            // Phase survives the frame-start clear above. A real HideCoachTap
            // zeros it, so a new cue still starts at the rest pose.
            float prev = _glovePhase;
            if (!_coachTapOn) _tapSent = false;
            float next = prev + Mathf.Max(0f, dt);
            float pressAt = TapHover + TapPress;
            bool fire = _coachFade > 0.25f && !_tapSent && prev < pressAt && next >= pressAt;
            if (next >= TapCycle)
            {
                next -= TapCycle;
                if (next < 0f) next = 0f;
                _tapSent = false;
            }
            _glovePhase = next;
            if (fire) _tapSent = true;
            float dip = TapDip(fire ? pressAt : _glovePhase);
            var point = Vector2.Lerp(pose.Rest, pose.End, dip);
            float ui = DeviceFit.Ui();
            // A long hop fades out where the hand is, then fades in on the new seat.
            // A fresh poke cycle (phase already back at rest, as the dip-frame
            // harness resets it) hides first and reseats; TickGloveAct does not
            // run on a direct CoachTapAt call, so FadeOutOnTap must not stick.
            bool freshPoke = prev <= 0.001f;
            if (_gloveAct == TutorGloveAct.FadeOutOnTap && !freshPoke)
            {
                _coachTapOn = true;
                _coachTapFrame = Time.frameCount;
                return false;
            }
            if (_gloveAct == TutorGloveAct.FadeOutOnTap && freshPoke)
            {
                _gloveAct = TutorGloveAct.Hidden;
                _gloveVis = false;
                _gloveAlpha = 0f;
            }
            // Compare seats, not the poke travel from rest to the landed tip.
            if (_gloveLockOn && GloveShouldFadeMove(_gloveLockAim, pose.End, _gloveVis, _gloveAlpha, ui))
            {
                if (freshPoke)
                {
                    _gloveAct = TutorGloveAct.Hidden;
                    _gloveVis = false;
                    _gloveAlpha = 0f;
                }
                else
                {
                    GloveStartFadeOut();
                    _coachTapOn = true;
                    _coachTapFrame = Time.frameCount;
                    return false;
                }
            }
            bool fadingIn = _gloveAct == TutorGloveAct.Hidden
                || (_gloveAct == TutorGloveAct.Reappear && _gloveAlpha < 0.99f);
            _coachTapOn = true;
            _coachTapFrame = Time.frameCount;
            _coachTapSeat = pose.End;
            _coachTapPoint = point;
            _cueAimGui = pose.End;
            _gloveShown = point;
            _gloveTip = point;
            _gloveRest = pose.Rest;
            _gloveLockAim = pose.End;
            _gloveStepAim = pose.End;
            _gloveHoldPose = true;
            _gloveHoldDip = dip;
            _gloveDip = dip;
            _gloveLockOn = true;
            _gloveSettled = true;
            _gloveFaceOn = true;
            _gloveMirror = pose.Mirror;
            _gloveFaceMirror = pose.Mirror;
            _gloveShownAng = pose.Angle;
            _gloveFaceAng = pose.Angle;
            _gloveApproach = float.NaN;
            _gloveStepLine = _cueLine;
            // A new pose owns the hand. The previous lesson's dismiss no longer holds it
            // (matches GloveLockPose; otherwise TickGloveAct drops Reappear back to Hidden
            // every frame and leaves Daily/Poker/Claim gloves invisible).
            _gloveFadeDismissed = false;
            if (fadingIn)
            {
                if (_gloveAct != TutorGloveAct.Reappear)
                {
                    _gloveAct = TutorGloveAct.Reappear;
                    _gloveActT = 0f;
                    _gloveAlpha = 0f;
                }
                _gloveVis = _gloveAlpha > 0.03f;
            }
            else
            {
                _gloveAlpha = 1f;
                _gloveAct = TutorGloveAct.Live;
                _gloveVis = true;
            }
            GloveArmTap(target, tapHit);
            return fadingIn ? false : fire;
        }

        bool CoachGloveAt(Vector2 aimGui, float dt, float s, float perchLift = float.NaN, bool fromLeft = false, float approachDeg = float.NaN, Rect tapRect = default, System.Func<Vector2, bool> tapHit = null)
        {
            if (CoachResetHolds())
            {
                _coachResetWant = true;
                _gloveVis = false;
                return false;
            }
            _gloveClaimFrame = Time.frameCount;
            bool same = GloveSameStep(aimGui, s, fromLeft, approachDeg);
            bool ready = GloveStepReady(aimGui);
            if (_gloveAct == TutorGloveAct.FadeOutOnTap)
            {
                // Caption may sit on a resolved next aim. The drawn hand stays put.
                if (ready && !same)
                {
                    _cueAimGui = aimGui;
                    _gloveApproach = approachDeg;
                    _glovePerchLift = perchLift;
                    _gloveFromLeft = fromLeft;
                }
                _gloveVis = _gloveAlpha > 0.03f;
                return false;
            }
            if (_gloveAct == TutorGloveAct.Hidden && (same || !ready))
            {
                _gloveVis = false;
                return false;
            }
            if (!same || !_gloveLockOn || _gloveAct == TutorGloveAct.None)
            {
                bool showing = (_gloveAct == TutorGloveAct.Live || _gloveAct == TutorGloveAct.Reappear)
                    && _gloveAlpha > 0.03f && _gloveVis;
                if (showing)
                {
                    if (ready)
                    {
                        _cueAimGui = aimGui;
                        _gloveApproach = approachDeg;
                        _glovePerchLift = perchLift;
                        _gloveFromLeft = fromLeft;
                    }
                    GloveStartFadeOut();
                    return false;
                }
                if (!ready)
                {
                    _gloveVis = false;
                    return false;
                }
                GloveBeginReappear(aimGui, s, perchLift, fromLeft, approachDeg);
            }
            _cueAimGui = aimGui;
            if (same && _gloveLockOn)
                _gloveLockAim = aimGui;
            // Landed poker Back tip stays on the medal. The hop already played.
            // Dip stays down so the medal does not look held in.
            if (_pokerBackGloveHeld && _gloveAct == TutorGloveAct.Live
                && string.Equals(_gloveStepLine, PokerBackLine))
            {
                _gloveShown = _gloveLockOn ? _gloveLockAim : aimGui;
                _gloveDip = 0f;
                if (_gloveFaceOn)
                {
                    _gloveShownAng = _gloveFaceAng;
                    _gloveMirror = _gloveFaceMirror;
                }
                GloveArmTap(tapRect, tapHit);
                _gloveVis = _gloveAlpha > 0.03f;
                return false;
            }
            bool hold = _gloveAct == TutorGloveAct.Reappear;
            float pressAt = TapHover + TapPress;
            bool fire = false;
            float posePhase = 0f;
            float travel = 0f;
            if (hold)
            {
                _glovePhase = 0f;
                _gloveDip = 0f;
                _tapSent = false;
            }
            else
            {
                float prevPhase = _glovePhase;
                float nextPhase = prevPhase + dt;
                fire = _coachFade > 0.25f && !_tapSent && prevPhase < pressAt && nextPhase >= pressAt;
                if (nextPhase >= TapCycle)
                {
                    nextPhase -= TapCycle;
                    if (nextPhase < 0f) nextPhase = 0f;
                    _tapSent = false;
                }
                _glovePhase = nextPhase;
                if (fire) _tapSent = true;
                posePhase = fire ? pressAt : _glovePhase;
                _gloveDip = TapDip(posePhase);
                travel = TapTravel(posePhase);
            }
#if UNITY_EDITOR
            // Stills pin the fingertip on the target so the frame is the landed pose.
            if (_shotGlovePin && _gloveLockOn)
            {
                _gloveAct = TutorGloveAct.Live;
                _gloveAlpha = 1f;
                _glovePhase = TapHover + TapPress;
                _gloveDip = 1f;
                posePhase = _glovePhase;
                travel = 1f;
                fire = false;
            }
#endif
            bool angled = !float.IsNaN(_gloveApproach);
            Vector2 aim = _gloveLockOn ? _gloveLockAim : aimGui;
            // Claim keeps bowing from its start onto the seat for every poke.
            // Upgrade uses the same bow while it is traveling. A locked face
            // otherwise travels on the approach line.
            bool claimCue = string.Equals(_gloveStepLine, DailyClaimLine);
            bool upgradeCue = string.Equals(_gloveStepLine, AlbumUpgradeLine);
            Vector2 arcPos;
            if (claimCue)
            {
                travel = ClaimGloveTravelAt(posePhase);
                arcPos = ClaimGlovePose(_gloveTip, aim, posePhase, GloveDh(s) * 0.55f);
            }
            else if (upgradeCue)
                arcPos = ClaimGloveArc(_gloveTip, aim, travel, GloveDh(s) * 0.55f);
            else if (_gloveFaceOn || angled)
                arcPos = Vector2.Lerp(_gloveTip, aim, Mathf.Clamp01(travel));
            else
                TapArc(_gloveTip, aim, _gloveAway, s, travel, out arcPos, out _, _gloveMirror, _gloveApexMinY);
            // A garden lesson used to loop the whole flight. The hand left the
            // branch for 40-65 px every cycle, so the first tap missed.
            bool gardenLesson = !claimCue && !upgradeCue && !_pokerBackGloveHeld;
            if ((gardenLesson || upgradeCue) && travel >= 0.98f) _gloveSettled = true;
            if ((gardenLesson || upgradeCue) && _gloveSettled)
            {
                var shown = aim;
                if (gardenLesson && _lessonWoodGui.width > 4f)
                {
                    shown.x = Mathf.Clamp(shown.x, _lessonWoodGui.xMin + 1f, _lessonWoodGui.xMax - 1f);
                    shown.y = Mathf.Clamp(shown.y, _lessonWoodGui.yMin + 1f, _lessonWoodGui.yMax - 1f);
                }
                _gloveShown = shown;
                _gloveDip = 0f;
                // The hop faces the approach. Once it lands, the hand points at
                // the button from outside so the palm is not on the words.
                if (upgradeCue && _upgradeBtnR.width > 2f)
                {
                    bool handLeft = shown.x < _upgradeBtnR.center.x;
                    _gloveMirror = handLeft;
                    _gloveFaceMirror = handLeft;
                    _gloveShownAng = ClampUpright(handLeft);
                    _gloveFaceAng = _gloveShownAng;
                    _gloveFaceOn = true;
                }
            }
            else
            {
            float wig = hold ? 0f : Mathf.Sin(AdPause.Unscaled * 46f) * 7f * _gloveWiggle;
            var axis = _gloveAway.sqrMagnitude > 0.0001f ? _gloveAway : Vector2.right;
            var shove = axis.normalized * wig * (1f - travel);
            shove.x = Mathf.Clamp(shove.x, -8f, 8f);
            _gloveShown = arcPos - shove;
            if (_gloveFaceOn)
            {
                _gloveShownAng = _gloveFaceAng;
                _gloveMirror = _gloveFaceMirror;
            }
            else
            {
                _gloveShownAng = _gloveRestAng;
                bool hand = _gloveMirror;
                SeatGlove(ref _gloveShown, ref _gloveShownAng, aim, s, ref hand, _gloveDip, _gloveApproach);
                // Seat may slide the cuff. At the tap the pivot is the aim, so the
                // drawn fingertip (bob is zero while dipped) is the target.
                if (travel > 0.84f)
                {
                    float pin = Mathf.SmoothStep(0f, 1f, (travel - 0.84f) / 0.16f);
                    _gloveShown = Vector2.Lerp(_gloveShown, arcPos, pin);
                }
                _gloveShownAng = angled ? _gloveApproach : ClampUpright(_gloveMirror);
            }
            }
            // First frame the Back hop reaches the medal. Later frames keep the fingertip
            // there (the early-out above) so the rest pose is inside the Back hitbox.
            if (!_pokerBackGloveHeld && string.Equals(_gloveStepLine, PokerBackLine)
                && _gloveAct == TutorGloveAct.Live && travel >= 0.98f)
            {
                _pokerBackGloveHeld = true;
                _gloveShown = aim;
                _gloveDip = 0f;
            }
            GloveArmTap(tapRect, tapHit);
            _gloveVis = _gloveAlpha > 0.03f;
            return fire;
        }

        // The perch CoachGloveAt uses before ClearGloveOfCaption. Same aim, lift,
        // and approach the draw will keep when the plate already misses this pose.
        void NaturalGlovePose(float s, out Vector2 rest, out Vector2 away, out bool mirror, out float ang)
        {
            bool angled = !float.IsNaN(_gloveApproach);
            if (angled)
            {
                float rad = _gloveApproach * Mathf.Deg2Rad;
                var point = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
                away = -point;
                if (away.sqrMagnitude < 0.0001f) away = new Vector2(0.7071f, 0.7071f);
                away.Normalize();
                float dh = GloveDh(s);
                var safe = CoachSafeGui(12f * s);
                float gap = 64f * s;
                for (int i = 0; i < 5; i++)
                {
                    float tryGap = 48f * s + 16f * s * i;
                    var tryRest = _cueAimGui + away * tryGap;
                    if (GloveFits(tryRest, _gloveApproach, dh, 0f, false, safe))
                    {
                        gap = tryGap;
                        break;
                    }
                }
                rest = _cueAimGui + away * gap;
                ang = _gloveApproach;
                mirror = false;
                return;
            }
            CoachAimAway(_cueAimGui, s, out away, out float side, _glovePerchLift, _gloveFromLeft);
            float lift = float.IsNaN(_glovePerchLift) ? GloveRise(s) : _glovePerchLift;
            rest = _cueAimGui + away * side + new Vector2(0f, -lift);
            mirror = _gloveFromLeft || _cueAimGui.x >= PhoneArea.W * 0.5f;
            ang = ClampUpright(mirror);
        }

        // Horizontal approach. Left half is met from the right (right hand, points
        // left). Right half is met from the left (mirrored left hand, points right).
        // The cuff is the far end of that line, toward the screen edge. Gap grows
        // until the glove clears the bird and still fits on screen.
        void CoachAimAway(Vector2 aim, float s, out Vector2 away, out float gap,
            float perchLift = float.NaN, bool fromLeft = false)
        {
            bool fromRight = !fromLeft && aim.x < PhoneArea.W * 0.5f;
            away = new Vector2(fromRight ? 1f : -1f, 0f);
            bool mirror = !fromRight;
            float ang = ClampUpright(mirror);
            float floor = SideGap(s);
            // Keep-off is only while the fingertip is inside the plate. A target
            // below the pill (Deal, Upgrade) is already outside the words, so a
            // sideways shove would park the glove on the copy.
            bool aimInPlate = _gloveKeepOff.width > 8f
                && aim.y >= _gloveKeepOff.yMin && aim.y <= _gloveKeepOff.yMax;
            if (aimInPlate)
            {
                float outside = away.x > 0f
                    ? _gloveKeepOff.xMax - aim.x
                    : aim.x - _gloveKeepOff.x;
                if (outside < 0f) outside = 0f;
                float need = outside + GloveDh(s) * 0.62f;
                if (floor < need) floor = need;
            }
            var safe = CoachSafeGui(12f * s);
            float dh = GloveDh(s);
            float lift = float.IsNaN(perchLift) ? GloveRise(s) : perchLift;
            var rise = new Vector2(0f, -lift);
            gap = floor;
            float clear = -1f;
            for (int i = 0; i < 8; i++)
            {
                float tryGap = floor + 20f * s * i;
                // The wind-up perch only. The tap itself is supposed to touch the target.
                var rest = aim + away * tryGap + rise;
                bool hits = GloveHitsBirds(rest, ang, s, mirror) || GloveHitsPest(rest, ang, s, mirror)
                    || GloveHitsAdoptBird(rest, ang, s, mirror)
                    || StampOnGloveArc(rest, aim, away, s, mirror, ang);
                bool fits = GloveFits(rest, ang, dh, 0f, mirror, safe);
                if (!hits)
                {
                    clear = tryGap;
                    if (fits)
                    {
                        gap = tryGap;
                        return;
                    }
                }
                if (!fits) break;
            }
            // A clear pose whose cuff leaves the screen still beats one that covers the bird.
            if (clear > 0f) gap = clear;
        }

        // Branch and pest aims sit on a body. The fingertip starts outside that body
        // so the palm, which trails the index, does not cover it.
        float SideGap(float s)
        {
            float gap = 48f * s;
            bool atBird = _pestCue != 0
                || (_coach && _cueBranch >= 0 && !_cueGift);
            if (!atBird) return gap;
            var cam = _garden.Cam;
            if (cam == null || !cam.orthographic) return Mathf.Max(gap, 72f * s);
            float span = cam.orthographicSize * 2f;
            if (span < 0.01f) return Mathf.Max(gap, 72f * s);
            return Mathf.Max(gap, LiftHalfW * (PhoneArea.H / span) + 16f * s);
        }

        bool GloveHitsBirds(Vector2 pivot, float ang, float s, bool mirror = false)
        {
            var tex = CoachGloveTex();
            if (tex == null) return false;
            float dh = GloveDh(s);
            var rect = GloveRect(pivot, dh, mirror);
            if (!RotAabb(rect.x, rect.y, rect.width, rect.height, pivot, ang, 8f * s, out var box)) return false;
            return CoachBirdsBlock(box, 0f);
        }

        // True when this glove sprite covers the garden multiplier chip.
        bool GloveCoversStamp(Vector2 pivot, float ang, float s, bool mirror)
        {
            if (!GardenStampLive()) return false;
            var stamp = GardenStampRect(s);
            float m = 8f * s;
            stamp.x -= m;
            stamp.y -= m;
            stamp.width += m * 2f;
            stamp.height += m * 2f;
            float dh = GloveDh(s);
            var rect = GloveRect(pivot, dh, mirror);
            if (!RotAabb(rect.x, rect.y, rect.width, rect.height, pivot, ang, 4f * s, out var box)) return false;
            return box.Overlaps(stamp);
        }

        // Perch, the bow, and the tap. A clear pose is one that misses the chip the whole way.
        bool StampOnGloveArc(Vector2 rest, Vector2 aim, Vector2 away, float s, bool mirror, float ang)
        {
            if (!GardenStampLive()) return false;
            if (GloveCoversStamp(rest, ang, s, mirror)) return true;
            bool angled = !float.IsNaN(_gloveApproach);
            for (int step = 1; step <= 4; step++)
            {
                float u = step / 4f;
                Vector2 pos;
                float poseAng;
                if (angled)
                {
                    pos = Vector2.Lerp(rest, aim, u);
                    poseAng = ang;
                }
                else
                    TapArc(rest, aim, away, s, u, out pos, out poseAng, mirror);
                if (GloveCoversStamp(pos, poseAng, s, mirror)) return true;
            }
            return false;
        }

        // Hawk and sparrow are not lifted birds. The same rect test keeps the palm off the body.
        bool GloveHitsPest(Vector2 pivot, float ang, float s, bool mirror)
        {
            if (_pestCue == 0) return false;
            Transform body = null;
            if (_pestCue == PestCueSparrow && SparrowView.Live != null)
                body = SparrowView.Live.transform;
            else if (_pestCue == PestCueHawk && HawkView.Live != null)
                body = HawkView.Live.transform;
            else if (_pestCue == PestCueOstrich && _garden.Ostrich != null && _garden.Ostrich.OnStage)
                body = _garden.Ostrich.Aim;
            if (body == null) return false;
            var sr = body.GetComponent<SpriteRenderer>();
            if (sr == null || !sr.enabled || sr.sprite == null) return false;
            var cam = _garden.Cam;
            if (cam == null) return false;
            var b = sr.bounds;
            var a = cam.WorldToScreenPoint(new Vector3(b.min.x, b.max.y, 0f));
            var c = cam.WorldToScreenPoint(new Vector3(b.max.x, b.min.y, 0f));
            if (a.z < 0f && c.z < 0f) return false;
            float pad = 4f * s;
            float gx0 = (a.x < c.x ? a.x : c.x) - pad;
            float gx1 = (a.x > c.x ? a.x : c.x) + pad;
            float gy0 = PhoneArea.H - (a.y > c.y ? a.y : c.y) - pad;
            float gy1 = PhoneArea.H - (a.y < c.y ? a.y : c.y) + pad;
            float dh = GloveDh(s);
            var rect = GloveRect(pivot, dh, mirror);
            if (!RotAabb(rect.x, rect.y, rect.width, rect.height, pivot, ang, 6f * s, out var box)) return false;
            return box.xMax >= gx0 && box.xMin <= gx1 && box.yMax >= gy0 && box.yMin <= gy1;
        }

        // 0 through the poke, 1 at full reach. The curl and the return both ease.
        static float TapDip(float phase)
        {
            if (phase < TapHover) return 0f;
            float pressAt = TapHover + TapPress;
            if (phase < pressAt)
            {
                float u = (phase - TapHover) / TapPress;
                return u * u * (3f - 2f * u);
            }
            float holdEnd = pressAt + TapHold;
            if (phase < holdEnd) return 1f;
            float liftEnd = holdEnd + TapLift;
            if (phase < liftEnd)
            {
                float u = (phase - holdEnd) / TapLift;
                float back = u * u * (3f - 2f * u);
                return 1f - back;
            }
            return 0f;
        }

        // 0 at the side hold, 1 through the poke and the hold, then back out.
        static float TapTravel(float phase)
        {
            float pressAt = TapHover + TapPress;
            float holdEnd = pressAt + TapHold;
            float liftEnd = holdEnd + TapLift;
            if (phase < pressAt)
            {
                float u = phase / pressAt;
                return u * u * (3f - 2f * u);
            }
            if (phase < holdEnd) return 1f;
            if (phase < liftEnd)
            {
                float u = (phase - holdEnd) / TapLift;
                float back = u * u * (3f - 2f * u);
                return 1f - back;
            }
            return 0f;
        }

        // Over the top and down. t = 0 is the perch, t = 1 is exactly the aim
        // (the arc offset is zero on the tap). Arrival is straight down in GUI y.
        // apexMinY, when set, stops the bow at the tutorial plate. It never lifts the arc.
        static void TapArc(Vector2 rest, Vector2 aim, Vector2 away, float s, float t,
            out Vector2 pos, out float ang, bool mirror = false, float apexMinY = float.NaN)
        {
            t = Mathf.Clamp01(t);
            float high = Mathf.Min(rest.y, aim.y);
            float apexY = high - GloveArch(s);
            if (!float.IsNaN(apexMinY) && apexY < apexMinY)
                apexY = apexMinY < high ? apexMinY : high;
            var ctrl = new Vector2(aim.x, apexY);
            float u = 1f - t;
            pos = rest * (u * u) + ctrl * (2f * u * t) + aim * (t * t);
            ang = ClampUpright(mirror);
        }

        // How far the sprite reaches above the fingertip, in GUI pixels (y down).
        static float GloveAbove(float ang, float s, bool mirror, float dip)
        {
            GloveSpan(Vector2.zero, ang, GloveDh(s), dip, mirror, out _, out float top, out _, out _);
            float above = -top;
            return above > 0f ? above : 0f;
        }

        static float GloveIntersect(Vector2 pivot, float ang, float dh, float dip, bool mirror, Rect plate)
        {
            GloveSpan(pivot, ang, dh, dip, mirror, out float x0, out float y0, out float x1, out float y1);
            float ix0 = x0 > plate.xMin ? x0 : plate.xMin;
            float iy0 = y0 > plate.yMin ? y0 : plate.yMin;
            float ix1 = x1 < plate.xMax ? x1 : plate.xMax;
            float iy1 = y1 < plate.yMax ? y1 : plate.yMax;
            float w = ix1 - ix0;
            float h = iy1 - iy0;
            if (w <= 0f || h <= 0f) return 0f;
            return w * h;
        }

        // Hover, the glide in, the bow, and the tap. 0 means the whole pose misses the plate.
        float GlovePlateArea(Vector2 perch, Vector2 aim, Vector2 away, float s, bool mirror,
            float ang, bool angled, float approachDeg, Rect plate)
        {
            float dh = GloveDh(s);
            float area = 0f;
            Vector2 from = angled ? GloveEntryPoint(perch, aim, away, dh) : perch;
            for (int step = 0; step <= 4; step++)
            {
                float u = step / 4f;
                var glide = Vector2.Lerp(from, perch, u);
                area += GloveIntersect(glide, ang, dh, 0f, mirror, plate);
                Vector2 pos;
                float poseAng;
                if (angled)
                {
                    pos = Vector2.Lerp(perch, aim, u);
                    poseAng = ang;
                }
                else
                    TapArc(perch, aim, away, s, u, out pos, out poseAng, mirror, _gloveApexMinY);
                float dip = u > 0.8f ? 1f : 0f;
                area += GloveIntersect(pos, poseAng, dh, dip, mirror, plate);
                var seated = pos;
                float seatAng = poseAng;
                bool seatMirror = mirror;
                SeatGlove(ref seated, ref seatAng, aim, s, ref seatMirror, dip, approachDeg);
                area += GloveIntersect(seated, seatAng, dh, dip, seatMirror, plate);
            }
            return area;
        }

        static float ApexFloor(Rect plate, float ang, float s, bool mirror)
        {
            float above = GloveAbove(ang, s, mirror, 0f);
            float dipped = GloveAbove(ang, s, mirror, 1f);
            if (dipped > above) above = dipped;
            return plate.yMax + above + 2f;
        }

        // One avoidance for every lesson glove. Moves the perch (further out, then
        // down) or flips the approach side. A flip starts inboard of SideGap, with
        // the fingertip still inside the safe rect: the old far perch sat off screen,
        // GloveFits threw that pose out, and the inward cuff stayed on the plate.
        // The cuff may hang off the outer edge. SeatGlove leaves that hang. Pulling
        // it back walks the fingertip onto the plate. Does not move the caption.
        // The fingertip still comes down from above, and a flip is only the fallback.
        // GloveTarget puts that fingertip on the center, so the palm stays off it.
        void ClearGloveOfCaption(Vector2 aim, float s, ref Vector2 rest, ref Vector2 away,
            ref bool mirror, ref float ang, float approachDeg)
        {
            _gloveApexMinY = float.NaN;
            if (!TutorCaptionPlate(out var plate)) return;
            bool angled = !float.IsNaN(approachDeg);
            float bestFloor = ApexFloor(plate, ang, s, mirror);
            _gloveApexMinY = bestFloor;
            float bestArea = GlovePlateArea(rest, aim, away, s, mirror, ang, angled, approachDeg, plate);
            bool onStamp = StampOnGloveArc(rest, aim, away, s, mirror, ang);
            if (bestArea <= 0f && !onStamp) return;
            Vector2 bestRest = rest;
            Vector2 bestAway = away;
            bool bestMirror = mirror;
            float bestAng = ang;
            bool birdsClear = !GloveHitsBirds(rest, ang, s, mirror) && !GloveHitsPest(rest, ang, s, mirror)
                && !GloveHitsAdoptBird(rest, ang, s, mirror);
            var safe = CoachSafeGui(12f * s);
            float dh = GloveDh(s);
            // A rail / icon-column target is never approached from its own column's side.
            int passes = (angled || _gloveInward) ? 1 : 2;
            for (int pass = 0; pass < passes; pass++)
            {
                bool flip = pass == 1;
                Vector2 dir = away;
                bool hand = mirror;
                float handAng = ang;
                float gap;
                float rise;
                if (flip)
                {
                    dir = new Vector2(-away.x, 0f);
                    if (dir.sqrMagnitude < 0.25f)
                        dir = new Vector2(aim.x < PhoneArea.W * 0.5f ? -1f : 1f, 0f);
                    dir.Normalize();
                    hand = dir.x < 0f;
                    handAng = ClampUpright(hand);
                    // SideGap puts an edge-branch perch off the glass. Start close
                    // enough that the fingertip stays inside the safe rect, then step out.
                    float room = dir.x < 0f ? aim.x - safe.xMin : safe.xMax - aim.x;
                    if (room < 0f) room = 0f;
                    gap = 16f * s;
                    if (gap < 12f) gap = 12f;
                    if (gap > room) gap = room;
                    rise = GloveRise(s);
                }
                else if (angled)
                {
                    gap = Vector2.Distance(rest, aim);
                    if (gap < 8f * s) gap = 48f * s;
                    rise = 0f;
                }
                else
                {
                    gap = Mathf.Abs(rest.x - aim.x);
                    if (gap < 8f * s) gap = SideGap(s);
                    rise = aim.y - rest.y;
                    if (rise < 0f) rise = 0f;
                }
                float floor = ApexFloor(plate, handAng, s, hand);
                _gloveApexMinY = floor;
                int shoves = flip ? 14 : 8;
                for (int down = 0; down <= 12; down++)
                {
                    float drop = 8f * s * down;
                    if (!angled && rise - drop < 6f * s) break;
                    for (int shove = 0; shove <= shoves; shove++)
                    {
                        float reach = gap + 16f * s * shove;
                        Vector2 cand = angled
                            ? aim + dir * reach + new Vector2(0f, drop)
                            : aim + new Vector2(dir.x, 0f) * reach + new Vector2(0f, -(rise - drop));
                        if (!angled && cand.y > aim.y - 6f * s) continue;
                        bool onScreen = GloveFits(cand, handAng, dh, 0f, hand, safe);
                        if (!onScreen && !GloveHangOk(cand, handAng, dh, 0f, hand, safe, dir)) continue;
                        if (StampOnGloveArc(cand, aim, dir, s, hand, handAng)) continue;
                        if (birdsClear && (GloveHitsBirds(cand, handAng, s, hand) || GloveHitsPest(cand, handAng, s, hand)
                            || GloveHitsAdoptBird(cand, handAng, s, hand)))
                            continue;
                        float area = GlovePlateArea(cand, aim, dir, s, hand, handAng, angled, approachDeg, plate);
                        if (area <= 0f)
                        {
                            rest = cand;
                            away = dir;
                            mirror = hand;
                            ang = handAng;
                            _gloveApexMinY = floor;
                            return;
                        }
                        // A hanging cuff is only a win when it misses the plate.
                        // A partial overlap stays with a pose that fits.
                        if (!onScreen) continue;
                        if (area < bestArea)
                        {
                            bestArea = area;
                            bestRest = cand;
                            bestAway = dir;
                            bestMirror = hand;
                            bestAng = handAng;
                            bestFloor = floor;
                        }
                    }
                }
            }
            rest = bestRest;
            away = bestAway;
            mirror = bestMirror;
            ang = bestAng;
            _gloveApexMinY = bestFloor;
        }

        // Plate the glove must miss. Garden seats are known before the draw.
        // Anything painted through NoteTutorPlate is used on the next pose, and
        // on this pose when the paint already ran (the hive-card hint).
        bool TutorCaptionPlate(out Rect plate)
        {
            float s = DeviceFit.Ui();
            if (_adHand && _gift == GiftFace.Card)
            {
                var pref = AdHandCaptionRect(s);
                var seat = SeatTutorialCaption(AdHandLine, s, pref.y, pref.width, pref.height, pref.y, pref.x);
                plate = PadPlate(CoachPanelRect(seat), s);
                return plate.width > 2f && plate.height > 2f;
            }
            if (_tutorPlateOn && _tutorPlateFrame == Time.frameCount)
            {
                plate = PadPlate(_tutorPlate, s);
                return true;
            }
            if (GardenTutorPlate(s, out plate) || SplashCaptionPlate(s, out plate))
            {
                plate = PadPlate(plate, s);
                return true;
            }
            if (_tutorPlateOn && _tutorPlateFrame >= 0 && Time.frameCount - _tutorPlateFrame <= 1)
            {
                plate = PadPlate(_tutorPlate, s);
                return true;
            }
            plate = default;
            return false;
        }

        static Rect PadPlate(Rect plate, float s)
        {
            float p = 6f * s;
            return new Rect(plate.x - p, plate.y - p, plate.width + p * 2f, plate.height + p * 2f);
        }

        void NoteTutorPlate(Rect plate)
        {
            if (plate.width < 2f || plate.height < 2f) return;
            _tutorPlate = plate;
            _tutorPlateOn = true;
            _tutorPlateFrame = Time.frameCount;
        }

        // THE standard tutorial caption (the garden lesson line): box width, box height and
        // the font range PaintCoachCaption fits into (CaptionFontBoost applies on top).
        // Garden lessons and every poker page lesson size through here.
        // StandardCaptionSlack: share of the empty plate above/below the fitted text that the
        // standard caption keeps (build 61: 0.5, half of build 60's). The text box (w, h), and so
        // the fitted font, is unchanged; only the painted plate hugs the lines, centred on the
        // same box. Plates that must cover something (the opaque LEVEL cover on the home poker
        // step, VIP, splash intro lines) do not use the standard box and keep 1.
        const float StandardCaptionSlack = 0.5f;

        static void StandardCaptionBox(float s, out float w, out float h, out int lo, out int hi)
        {
            w = LessonColumnWidth(PhoneArea.W, PhoneArea.H);
            h = Mathf.Max(128f * s, 108f);
            lo = 18;
            hi = Mathf.RoundToInt(32f * s);
        }

        // Painted plate height (CoachPanelRect pad included) of a line in a w x h caption box with
        // the standard font range and StandardCaptionSlack: the same fit PaintCoachCaption runs.
        // Lets a seat place the plate itself instead of trimming the box (which shrinks the font).
        static string _stdPlateFor;
        static float _stdPlateBoxW, _stdPlateBoxH;
        static float _stdPlateVal;
        static GUIContent _stdPlateContent;

        // The full standard box (standard font).
        static float StandardPlateHeight(string text, float s)
        {
            StandardCaptionBox(s, out float w, out float h, out _, out _);
            return CaptionPlateHeight(text, s, w, h);
        }

        static float CaptionPlateHeight(string text, float s, float w, float h)
        {
            if (_stdPlateFor == text && Mathf.Abs(_stdPlateBoxW - w) < 0.5f && Mathf.Abs(_stdPlateBoxH - h) < 0.5f)
                return _stdPlateVal;
            StandardCaptionBox(s, out _, out _, out int lo, out int hi);
            lo = CaptionPx(lo);
            hi = CaptionPx(hi);
            var st = CoachLineStyle();
            if (_stdPlateContent == null) _stdPlateContent = new GUIContent();
            float padX = Mathf.Clamp(w * 0.055f, 10f * s, 18f * s);
            float padY = Mathf.Clamp(h * 0.10f, 6f * s, 14f * s);
            float tw = Mathf.Max(48f, w - padX * 2f);
            float th = Mathf.Max(24f, h - padY * 2f);
            int keep = st.fontSize;
            int px = FitFontWrapped(st, text, tw, th, lo, hi);
            st.wordWrap = true;
            st.fontSize = px;
            _stdPlateContent.text = BalanceWrap(st, text, tw, px);
            int guard = 0;
            while (px > lo && guard < 24 && st.CalcHeight(_stdPlateContent, tw) > th + 1f)
            {
                px--;
                st.fontSize = px;
                _stdPlateContent.text = BalanceWrap(st, text, tw, px);
                guard++;
            }
            float textH = st.CalcHeight(_stdPlateContent, tw);
            st.fontSize = keep;
            var box = CaptionPlateBox(new Rect(0f, 0f, w, h), default, textH, th, StandardCaptionSlack);
            _stdPlateFor = text;
            _stdPlateBoxW = w;
            _stdPlateBoxH = h;
            _stdPlateVal = CoachPanelRect(box).height;
            return _stdPlateVal;
        }

        // Same box DrawCoach paints. Gift keeps the lower PlaceCaption seat.
        void GardenLineBox(float s, out float w, out float h)
        {
            StandardCaptionBox(s, out w, out float stdH, out _, out _);
            // Pest intros (sparrow, hawk, any later pest) are standard captions: same box.
            if (_pestCue != 0)
                h = stdH;
            else if (_leafIntro)
                h = 176f * s;
            else if (_hiveLevelLive || _hiveIntroLive)
                h = 252f * s;
            else
                h = stdH;
        }

        bool GardenTutorPlate(float s, out Rect plate)
        {
            plate = default;
            if (_adHand || _splash || _levelHive || string.IsNullOrEmpty(_cueLine)) return false;
            if (_hiveLevelLive && _cueLine == HiveIntroLine)
            {
                plate = BeeGardenPlate(s);
                return plate.width > 2f && plate.height > 2f;
            }
            HudLayout(out _, out float top, out _, out _, out _);
            GardenLineBox(s, out float w, out float h);
            var seat = SeatTutorialCaption(_cueLine, s, top, w, h);
            plate = CoachPanelRect(seat);
            return plate.width > 2f && plate.height > 2f;
        }

        // GUI-free splash plates. Measured poker, hive and daily lines arrive through NoteTutorPlate.
        bool SplashCaptionPlate(float s, out Rect plate)
        {
            plate = default;
            Rect seat;
            if (_adoptLive)
                seat = SeatedAdoptCaption(s);
            else
                return false;
            plate = CoachPanelRect(seat);
            return plate.width > 2f && plate.height > 2f;
        }

        // Safe area in GUI space, inset so the outline does not sit on the notch.
        static Rect CoachSafeGui(float margin)
        {
            var a = PhoneArea.Safe;
            Rect safe = (a.width < 8f || a.height < 8f)
                ? new Rect(0f, 0f, PhoneArea.W, PhoneArea.H)
                : new Rect(a.x, PhoneArea.H - a.yMax, a.width, a.height);
            float m = Mathf.Max(0f, margin);
            if (safe.width <= m * 2f + 8f || safe.height <= m * 2f + 8f)
                return safe;
            return new Rect(safe.x + m, safe.y + m, safe.width - m * 2f, safe.height - m * 2f);
        }

        // False is the right hand pointing left. True is the mirrored left hand pointing right.
        // -90 points left, +90 points right. 0 would be finger-up and 180 finger-down;
        // neither is used.
        static float ClampUpright(bool mirror)
        {
            return mirror ? 90f : -90f;
        }

        // Drawn rect after the same scale-then-rotate DrawGloveAt applies. Mirror flips local X.
        static void GloveSpan(Vector2 pivot, float ang, float dh, float dip, bool mirror,
            out float minX, out float minY, out float maxX, out float maxY)
        {
            var tex = CoachGloveTex();
            float dw = tex == null ? dh * (220f / 300f) : dh * (tex.width / (float)Mathf.Max(1, tex.height));
            float left = pivot.x - _gloveTipU * dw;
            float top = pivot.y - (1f - _gloveTipV) * dh;
            float widen = 1f + 0.07f * dip;
            float squash = 1f - 0.12f * dip;
            float sx = mirror ? -widen : widen;
            float rad = ang * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float sn = Mathf.Sin(rad);
            minX = maxX = minY = maxY = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? left : left + dw;
                float y = (i & 2) == 0 ? top : top + dh;
                float dx = (x - pivot.x) * sx;
                float dy = (y - pivot.y) * squash;
                float rx = pivot.x + dx * c - dy * sn;
                float ry = pivot.y + dx * sn + dy * c;
                if (i == 0)
                {
                    minX = maxX = rx;
                    minY = maxY = ry;
                }
                else
                {
                    if (rx < minX) minX = rx;
                    if (rx > maxX) maxX = rx;
                    if (ry < minY) minY = ry;
                    if (ry > maxY) maxY = ry;
                }
            }
        }

        static bool GloveFits(Vector2 pivot, float ang, float dh, float dip, bool mirror, Rect safe)
        {
            GloveSpan(pivot, ang, dh, dip, mirror, out float x0, out float y0, out float x1, out float y1);
            return x0 >= safe.xMin - 0.4f && y0 >= safe.yMin - 0.4f
                && x1 <= safe.xMax + 0.4f && y1 <= safe.yMax + 0.4f;
        }

        // Cuff may leave the screen on the side it approaches from. The fingertip
        // stays in the safe rect, and the sprite may not spill off the other three sides.
        static bool GloveHangOk(Vector2 pivot, float ang, float dh, float dip, bool mirror, Rect safe, Vector2 awayDir)
        {
            if (pivot.x < safe.xMin || pivot.x > safe.xMax || pivot.y < safe.yMin || pivot.y > safe.yMax)
                return false;
            GloveSpan(pivot, ang, dh, dip, mirror, out float minX, out float minY, out float maxX, out float maxY);
            if (minY < safe.yMin - 0.4f || maxY > safe.yMax + 0.4f) return false;
            if (minX < safe.xMin - 0.4f && awayDir.x >= -0.01f) return false;
            if (maxX > safe.xMax + 0.4f && awayDir.x <= 0.01f) return false;
            return true;
        }

        static bool GlovePush(float minX, float minY, float maxX, float maxY, Rect safe, out Vector2 push)
        {
            float dx = 0f;
            float dy = 0f;
            float bw = maxX - minX;
            float bh = maxY - minY;
            if (bw >= safe.width) dx = safe.center.x - (minX + maxX) * 0.5f;
            else if (minX < safe.xMin) dx = safe.xMin - minX;
            else if (maxX > safe.xMax) dx = safe.xMax - maxX;
            if (bh >= safe.height) dy = safe.center.y - (minY + maxY) * 0.5f;
            else if (minY < safe.yMin) dy = safe.yMin - minY;
            else if (maxY > safe.yMax) dy = safe.yMax - maxY;
            push = new Vector2(dx, dy);
            return dx * dx + dy * dy > 0.25f;
        }

        // A pose that already fits is left alone, so the poke keeps its reach.
        // An overflow may slide perpendicular to the finger (the index stays level
        // with the target). It does not slide toward the target: that lays the palm
        // on the bird. The cuff may leave the screen on the edge side.
        static void SeatGlove(ref Vector2 pivot, ref float ang, Vector2 aim, float s, ref bool mirror, float dip, float approachDeg = float.NaN)
        {
            // The caller picked the hand from the screen half. Sliding to fit
            // must not retarget the finger, or a high branch turns it straight down.
            // A finite approach keeps that angle (top-edge Back comes up from below).
            bool angled = !float.IsNaN(approachDeg);
            if (angled)
            {
                ang = approachDeg;
                mirror = false;
            }
            else
                ang = ClampUpright(mirror);
            float dh = GloveDh(s);
            var safe = CoachSafeGui(12f * s);
            if (GloveFits(pivot, ang, dh, dip, mirror, safe)) return;
            // Outer cuff only. Pulling that edge back on glass walks the fingertip
            // across the caption. GloveHangOk is the same test the perch search uses.
            var cuff = angled
                ? new Vector2(-Mathf.Sin(approachDeg * Mathf.Deg2Rad), Mathf.Cos(approachDeg * Mathf.Deg2Rad))
                : (mirror ? Vector2.left : Vector2.right);
            if (GloveHangOk(pivot, ang, dh, dip, mirror, safe, cuff)) return;
            for (int n = 0; n < 4; n++)
            {
                GloveSpan(pivot, ang, dh, dip, mirror, out float x0, out float y0, out float x1, out float y1);
                if (!GlovePush(x0, y0, x1, y1, safe, out var push)) break;
                var toward = aim - pivot;
                float along = Vector2.Dot(push, toward);
                if (along > 0f && toward.sqrMagnitude > 1f)
                    push -= toward * (along / toward.sqrMagnitude);
                if (push.sqrMagnitude < 0.25f) break;
                pivot += push;
                ang = angled ? approachDeg : ClampUpright(mirror);
            }
        }

        void CoachDim()
        {
            if (CoachResetHolds()) return;
            if (_levelHive || !_cueHand || _coachFade < 0.03f || _cueHolePx < 8f) return;
            var tex = CoachDimTex();
            if (tex == null) return;
            // One radial veil. Clear until 0.28 of the half-extent, solid by 0.62,
            // including the texture corners, so the garden outside the limb falls off
            // without a second rectangle to seam against.
            var c = _cueHoleGui;
            float sw = PhoneArea.W;
            float sh = PhoneArea.H;
            float reach = Mathf.Max(
                Mathf.Max(c.magnitude, Vector2.Distance(c, new Vector2(sw, 0f))),
                Mathf.Max(Vector2.Distance(c, new Vector2(0f, sh)), Vector2.Distance(c, new Vector2(sw, sh))));
            float half = Mathf.Max(_cueHolePx / 0.28f, reach / 0.62f);
            float side = half * 2f;
            GUI.color = new Color(0f, 0f, 0f, 0.34f * EaseOutCubic(_coachFade));
            GUI.DrawTexture(new Rect(c.x - half, c.y - half, side, side), tex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        static GUIStyle _coachLine;
        static GUIContent _coachContent;
        static string _coachSizedFor;
        static string _coachShown;
        static float _coachSizedW;
        static float _coachSizedH;
        static int _coachSizedPx;
        static float _coachSizedTextH;

        static float PanelSdf(float x, float y, float w, float h, float rad)
        {
            float cx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - rad);
            float cy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - rad);
            float ox = Mathf.Max(cx, 0f);
            float oy = Mathf.Max(cy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(cx, cy), 0f) - rad;
        }

        // Lowest Y for a caption text box whose CoachPanelRect plate must clear the Back medal.
        // Used by DrawCoachLine (via TutorCaptionGap), DrawAlbumHeader, and DrawAlbumTutor.
        static float CaptionBelowBack(float s, float top)
        {
            var back = BackMedalRect(s, top);
            float platePadY = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f).y;
            return back.yMax + TutorCaptionGap * s + platePadY;
        }

        // Plate behind a tutorial sentence, including the soft corner pad.
        static Rect CoachPanelRect(Rect r) => CoachPanelRect(r, Vector2.zero);

        // extra grows the plate past the standard pad, per side (x left/right, y top/bottom).
        // The text box r is untouched, so the font a lesson fits stays the same.
        static Rect CoachPanelRect(Rect r, Vector2 extra)
        {
            var hang = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f);
            float padX = hang.x + (extra.x > 0f ? extra.x : 0f);
            float padY = hang.y + (extra.y > 0f ? extra.y : 0f);
            return new Rect(r.x - padX, r.y - padY, r.width + padX * 2f, r.height + padY * 2f);
        }

        // Shared caption plate. One rounded rect, pixel-snapped. A 9-slice of the
        // soft plate doubled alpha on the joins (top hairline, and the end-caps
        // of a short pill). DrawBevelPlate stays on the gold button gradients.
        static void DrawCoachPanel(Rect r, float fade) => DrawCoachPanel(r, fade, Vector2.zero);

        // opaque: full-alpha plate for a step whose plate must hide what is under it (the
        // home poker line over the LEVEL lettering). Every other caption keeps a darker 0.97.
        static void DrawCoachPanel(Rect r, float fade, Vector2 extra, bool opaque = false)
        {
            if (fade < 0.02f) return;
            var box = CoachPanelRect(r, extra);
            float rad = 18f;
            float limit = Mathf.Min(box.width, box.height) * 0.5f - 1f;
            if (rad > limit) rad = Mathf.Max(2f, limit);
            DrawSolidRound(box, rad, 0, (opaque ? 1f : 0.97f) * fade);
        }

        const int SolidSlots = 12;
        static readonly Texture2D[] _solidTex = new Texture2D[SolidSlots];
        static readonly int[] _solidKey = new int[SolidSlots];
        static readonly int[] _solidW = new int[SolidSlots];
        static readonly int[] _solidH = new int[SolidSlots];
        static readonly int[] _solidR = new int[SolidSlots];
        static readonly int[] _solidUse = new int[SolidSlots];
        static int _solidSerial;

        // kind 0 is the dark caption. kind 1 is the cream nameplate.
        // The baked corner is scaled with the texture so StretchToFill puts `rad`
        // on screen. A packed key used to hand back another plate's texture.
        static void DrawSolidRound(Rect r, float rad, int kind, float fade)
        {
            if (fade < 0.02f || r.width < 4f || r.height < 4f) return;
            float x0 = Mathf.Round(r.x);
            float y0 = Mathf.Round(r.y);
            int w = Mathf.Max(4, Mathf.RoundToInt(r.width));
            int h = Mathf.Max(4, Mathf.RoundToInt(r.height));
            int qw = (w + 2) / 4 * 4;
            int qh = (h + 2) / 4 * 4;
            if (qw < 8) qw = 8;
            if (qh < 8) qh = 8;
            if (qw > 1024) qw = 1024;
            if (qh > 768) qh = 768;
            float radTex = rad * (qh / (float)h);
            float radLim = Mathf.Min(qw, qh) * 0.5f - 1f;
            if (radTex > radLim) radTex = radLim;
            if (radTex < 2f) radTex = 2f;
            int radPx = Mathf.RoundToInt(radTex);
            var tex = SolidRoundTex(qw, qh, radPx, kind);
            if (tex == null) return;
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(x0, y0, w, h), tex, ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        static Texture2D SolidRoundTex(int w, int h, int radPx, int kind)
        {
            int oldest = 0;
            int oldestUse = int.MaxValue;
            for (int i = 0; i < SolidSlots; i++)
            {
                if (_solidUse[i] < oldestUse)
                {
                    oldestUse = _solidUse[i];
                    oldest = i;
                }
                if (_solidTex[i] == null || _solidW[i] != w || _solidH[i] != h || _solidR[i] != radPx || _solidKey[i] != kind)
                    continue;
                _solidSerial++;
                _solidUse[i] = _solidSerial;
                return _solidTex[i];
            }
            if (_solidTex[oldest] != null)
                Object.Destroy(_solidTex[oldest]);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = kind == 0 ? "CoachRound" : "NameRound"
            };
            BakeSolidRound(tex, radPx, kind);
            _solidTex[oldest] = tex;
            _solidW[oldest] = w;
            _solidH[oldest] = h;
            _solidR[oldest] = radPx;
            _solidKey[oldest] = kind;
            _solidSerial++;
            _solidUse[oldest] = _solidSerial;
            return tex;
        }

        static void BakeSolidRound(Texture2D tex, int radPx, int kind)
        {
            int w = tex.width;
            int h = tex.height;
            float rad = radPx;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = PanelSdf(x + 0.5f, y + 0.5f, w, h, rad);
                    if (d > 0.85f) continue;
                    float alpha = d <= -0.85f ? 1f : Mathf.Clamp01((0.85f - d) / 1.7f);
                    Color c;
                    if (kind == 0)
                        c = new Color(0.015f, 0.01f, 0.008f, alpha);
                    else
                    {
                        const float border = 2.4f;
                        bool rim = d > -border;
                        c = rim
                            ? new Color(0.28f, 0.14f, 0.06f, alpha)
                            : new Color(0.98f, 0.94f, 0.84f, alpha);
                        // Texture y is up. The inner highlight sits on the visual top.
                        if (!rim && y > h * 0.55f && d < -border && d > -border - 2.6f)
                        {
                            float k = 1f - (-d - border) / 2.6f;
                            if (k < 0f) k = 0f;
                            c = Color.Lerp(c, new Color(1f, 0.99f, 0.94f, alpha), k * 0.55f);
                        }
                    }
                    px[y * w + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
        }

        // Cream fill, thick black edge. Every step sets _cueLine and draws through here.
        // GUI.skin throws outside OnGUI, so a batch suite gets the built-in font.
        static GUIStyle CoachLineStyle()
        {
            if (_coachLine != null) return _coachLine;
            GUIStyle proto = null;
            try
            {
                var skin = GUI.skin;
                if (skin != null) proto = skin.label;
            }
            catch (System.ArgumentException)
            {
                proto = null;
            }
            _coachLine = proto != null ? new GUIStyle(proto) : new GUIStyle();
            if (_coachLine.font == null)
                _coachLine.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _coachLine.fontStyle = FontStyle.Bold;
            _coachLine.alignment = TextAnchor.MiddleCenter;
            _coachLine.wordWrap = true;
            _coachLine.padding = new RectOffset(0, 0, 0, 0);
            return _coachLine;
        }

        // A copy the fit tests can measure with. Does not mutate the shared style.
        public static GUIStyle CoachCaptionStyle()
        {
            var copy = new GUIStyle(CoachLineStyle());
            copy.wordWrap = false;
            return copy;
        }

        // Garden bee callout. Shared banner, high under the title row, no bee icon.
        void DrawBeeGardenLine(string text, float s)
        {
            var seat = BeeGardenPlate(s);
            CapSpot("bee.garden"); PaintCoachCaption(text, seat, s, 12, Mathf.RoundToInt(32f * s), default, false, StandardCaptionSlack);
        }

        Rect BeeGardenPlate(float s)
        {
            string line = string.IsNullOrEmpty(_cueLine) ? HiveIntroLine : _cueLine;
            float w = PhoneArea.W > 2f ? PhoneArea.W : 1179f;
            float h = PhoneArea.H > 2f ? PhoneArea.H : 2556f;
            var safe = PhoneArea.Safe;
            if (safe.width < 2f || safe.height < 2f) safe = new Rect(0f, 0f, w, h);
            return BannerRect("bee.garden", line, w, h, safe, new Rect(0f, 0f, w, 64f), 0f, false, s, out _);
        }

        // Shared garden/tutorial line. SeatTutorialCaption latches the plate.
        // PaintCoachCaption draws. A caller may pin placeY; that pin is the
        // preferred seat, and the same latch still clears the glove.
        void DrawCoachLine(string text, float s, float top, float boxH = 0f, int fontHi = 0, float placeY = -1f, float placeW = 0f, float placeX = -1f)
        {
            StandardCaptionBox(s, out float stdW, out float stdH, out int stdLo, out int stdHi);
            float w = placeW > 1f ? placeW : stdW;
            float h = boxH > 1f ? boxH : stdH;
            int hi = fontHi > 0 ? fontHi : stdHi;
            int lo = fontHi > 0 ? 20 : stdLo;
            if (lo > hi) lo = hi;
            var seat = SeatTutorialCaption(text, s, top, w, h, placeY, placeX);
            _coachLineFor = text;
            _coachLineHold = seat.y;
            _coachLineHoldX = seat.x;
            _coachHoldXOn = true;
            _coachLineHeld = true;
            CapSpot(RuleTips.IsLine(text) ? "coach.rule" : "coach.line"); PaintCoachCaption(text, seat, s, lo, hi, default, false, StandardCaptionSlack);
        }

        // One x,y per tutorial sentence. The first call after this frame's pose
        // runs PlaceTutorCaption, then the latch never moves. placeY pins a
        // preferred seat (ad hand, daily claim, splash lines). A clear seat stays,
        // including one under a button. The gift line is the one that drops.
        Rect SeatTutorialCaption(string text, float s, float top, float w, float h, float placeY = -1f, float placeX = -1f)
        {
            // A parade must not latch a plate against birds that are off the perch.
            if (CoachResetHolds())
            {
                float x = placeX >= 0f ? placeX : (PhoneArea.W - w) * 0.5f;
                float y = placeY >= 0f ? placeY : top;
                return new Rect(x, y, w, h);
            }
            if (_tutorSeatOn && _tutorSeatFor == text)
            {
                var held = ClearCaptionOfStamp(new Rect(_tutorSeatX, _tutorSeatY, w, h), s);
                if (text == LeafIntroLine)
                    held = ClearCaptionOfLeaf(held, s, _leafSeatKeep, _leafSeatOn);
                return held;
            }
            float restX;
            float restY;
            bool gift = false;
            if (placeY >= 0f)
            {
                restX = placeX >= 0f ? placeX : (PhoneArea.W - w) * 0.5f;
                restY = placeY;
            }
            else
            {
                restX = (PhoneArea.W - w) * 0.5f;
                restY = top + TutorCaptionGap * s;
                if (text == GiftStuckLine)
                {
                    gift = true;
                    float underLogo = CaptionFloorY(s);
                    if (underLogo < top) underLogo = top;
                    Rect low = PlaceCaption(s, w, h, underLogo);
                    restX = low.x;
                    restY = low.y + GiftCaptionDrop * s;
                    float limit = PhoneArea.H - h - 8f;
                    if (restY > limit) restY = limit;
                }
            }
            var pref = new Rect(restX, restY, w, h);
            bool poseReady = _glovePosing || _glovePoseFrame == Time.frameCount;
            if (!poseReady)
            {
                var open = text == LeafIntroLine ? ClearCaptionOfLeaf(pref, s, _leafKeep, _leafKeepOn) : pref;
                return ClearCaptionOfStamp(open, s);
            }
            if (text == LeafIntroLine && !_leafKeepOn)
                return ClearCaptionOfStamp(ClearCaptionOfLeaf(pref, s, _leafKeep, false), s);
            var seat = PlaceTutorCaption(pref, s, gift);
            if (text == LeafIntroLine)
            {
                seat = ClearCaptionOfLeaf(seat, s, _leafKeep, _leafKeepOn);
                _leafSeatKeep = _leafKeep;
                _leafSeatOn = _leafKeepOn;
            }
            _tutorSeatFor = text;
            _tutorSeatX = seat.x;
            _tutorSeatY = seat.y;
            _tutorSeatOn = true;
            var shown = ClearCaptionOfStamp(new Rect(seat.x, seat.y, w, h), s);
            if (text == LeafIntroLine)
                shown = ClearCaptionOfLeaf(shown, s, _leafSeatKeep, _leafSeatOn);
            return shown;
        }

        // Leaf lesson only. The plate sits under the leaves when the branch is high,
        // and above them when it is low, inside the garden band (under the top chrome,
        // above the bottom hud). zone is the leafy-branch rect captured for this seat.
        Rect ClearCaptionOfLeaf(Rect seat, float s, Rect leaves, bool on)
        {
            if (!on || leaves.width < 2f || leaves.height < 2f) return seat;
            float gap = TutorCaptionGap * s;
            var zone = new Rect(leaves.x - gap, leaves.y - gap, leaves.width + gap * 2f, leaves.height + gap * 2f);
            var panel = CoachPanelRect(seat);
            if (!panel.Overlaps(zone)) return seat;
            HudLayout(out float hs, out float top, out float bot, out _, out _);
            float floor = top + TutorCaptionGap * hs;
            float limit = PhoneArea.H - bot - 8f * hs;
            float hangTop = seat.y - panel.y;
            float hangBot = panel.yMax - seat.yMax;
            var below = seat;
            below.y = zone.yMax + gap + hangTop;
            var above = seat;
            above.y = zone.yMin - gap - hangBot - seat.height;
            bool BelowOk() => below.y >= floor - 0.5f && below.y + seat.height <= limit + 0.5f;
            bool AboveOk() => above.y >= floor - 0.5f && above.y + seat.height <= zone.yMin - 2f
                && above.y + seat.height <= limit + 0.5f;
            bool high = zone.center.y < PhoneArea.H * 0.55f;
            if (high && BelowOk()) return below;
            if (!high && AboveOk()) return above;
            if (BelowOk()) return below;
            if (AboveOk()) return above;
            float roomBelow = limit - (zone.yMax + gap);
            float roomAbove = (zone.yMin - gap) - floor;
            if (roomBelow >= roomAbove)
            {
                if (below.y + seat.height > limit) below.y = limit - seat.height;
                if (below.y < floor) below.y = floor;
                return below;
            }
            if (above.y + seat.height > zone.yMin - 2f) above.y = zone.yMin - gap - hangBot - seat.height;
            if (above.y < floor) above.y = floor;
            return above;
        }

        // Drops a tutorial plate under the garden multiplier chip. A plate that
        // already misses the chip stays put. Splash has no chip.
        Rect ClearCaptionOfStamp(Rect seat, float s)
        {
            if (!GardenStampLive()) return seat;
            var stamp = GardenStampRect(s);
            float m = 8f * s;
            var zone = new Rect(stamp.x - m, stamp.y - m, stamp.width + m * 2f, stamp.height + m * 2f);
            var panel = CoachPanelRect(seat);
            if (!panel.Overlaps(zone)) return seat;
            float padY = seat.y - panel.y;
            float want = zone.yMax + 4f + padY;
            float cap = PhoneArea.H - seat.height - 8f;
            if (want > cap) want = cap;
            if (want < 8f) want = 8f;
            if (want <= seat.y) return seat;
            var dropped = seat;
            dropped.y = want;
            if (TutorTargetLow() && TutorCaptionBlocked(dropped, s)) return seat;
            seat.y = want;
            return seat;
        }

        // Gift line stays above its branch. Every other line keeps a clear
        // preferred seat, even when the aim is low, so a plate under a button
        // is not lifted onto the title. A blocked seat tries under the control
        // before it tries above. Set once by SeatTutorialCaption.
        Rect PlaceTutorCaption(Rect preferred, float s, bool giftDrop)
        {
            if (giftDrop)
            {
                if (!TutorTargetLow() || CaptionAlreadyAbove(preferred, s))
                    return FitTutorSeat(preferred, s, true);
                return CaptionAboveTarget(preferred, s);
            }
            if (!TutorCaptionBlocked(preferred, s))
                return preferred;
            var below = CaptionBelowTarget(preferred, s);
            if (!TutorCaptionBlocked(below, s))
                return below;
            if (TutorTargetLow())
                return CaptionAboveTarget(preferred, s);
            return FitTutorSeat(preferred, s, false);
        }

        // Just under the aim and the arc. Used when the preferred seat is blocked.
        Rect CaptionBelowTarget(Rect preferred, float s)
        {
            float gap = CaptionGloveMargin * s + 4f;
            float y = _cueAimGui.y + 32f * s + gap;
            if (GloveArcRect(s, false, out var sweep) && sweep.yMax + gap > y)
                y = sweep.yMax + gap;
            float bot = PhoneArea.H - preferred.height - 8f;
            if (y > bot) y = bot;
            if (y < 8f) y = 8f;
            var seat = preferred;
            seat.y = y;
            return seat;
        }

        bool TutorTargetLow()
        {
            float h = PhoneArea.H;
            if (h < 2f) return false;
            if (_gloveAct == TutorGloveAct.None && !_glovePosing && !_gloveLockOn) return false;
            if (_cueAimGui.x < -40f || _cueAimGui.x > PhoneArea.W + 40f) return false;
            if (_cueAimGui.y < 0f || _cueAimGui.y > h + 40f) return false;
            return _cueAimGui.y > h * TutorAimLow;
        }

        // True when the plate already sits above the aim and the arc, and misses
        // the target, the path, the feeders, and the top birds.
        bool CaptionAlreadyAbove(Rect text, float s)
        {
            if (TutorCaptionBlocked(text, s)) return false;
            float gap = CaptionGloveMargin * s;
            float limit = _cueAimGui.y - gap;
            if (GloveArcRect(s, false, out var sweep) && sweep.yMin < limit)
                limit = sweep.yMin - gap;
            return text.yMax <= limit;
        }

        bool TutorCaptionBlocked(Rect text, float s)
        {
            if (text.width < 2f || text.height < 2f) return false;
            var panel = CoachPanelRect(text);
            float margin = CaptionGloveMargin * s;
            if (GloveArcRect(s, false, out var sweep))
            {
                var zone = new Rect(
                    sweep.xMin - margin,
                    sweep.yMin - margin,
                    sweep.width + margin * 2f,
                    sweep.height + margin * 2f);
                if (panel.Overlaps(zone)) return true;
            }
            float pad = 28f * s;
            var target = new Rect(_cueAimGui.x - pad, _cueAimGui.y - pad, pad * 2f, pad * 2f);
            if (panel.Overlaps(target)) return true;
            return TopGardenHits(panel, margin, out _);
        }

        // Just above the path, and under the feeders and the top birds.
        Rect CaptionAboveTarget(Rect preferred, float s)
        {
            float margin = CaptionGloveMargin * s;
            float gap = margin + 4f;
            float h = preferred.height;
            float block = _cueAimGui.y;
            if (GloveArcRect(s, false, out var sweep) && sweep.yMin < block)
                block = sweep.yMin;
            float aimPad = 32f * s;
            float aimTop = _cueAimGui.y - aimPad;
            if (aimTop < block) block = aimTop;

            float minY = CaptionFloorY(s);
            TopGardenHits(new Rect(-10000f, -10000f, 1f, 1f), margin, out float gardenBottom);
            if (gardenBottom > 8f)
            {
                float under = gardenBottom + gap;
                if (under > minY) minY = under;
            }
            float y = block - gap - h;
            if (y < minY) y = minY;
            if (y < 4f) y = 4f;
            float bot = PhoneArea.H - h - 8f;
            if (y > bot) y = bot;

            var seat = preferred;
            seat.y = y;
            if (!TutorCaptionBlocked(seat, s)) return seat;

            float leftX = Mathf.Max(8f, PhoneArea.Safe.xMin + 6f);
            float rightX = PhoneArea.W - preferred.width - Mathf.Max(8f, PhoneArea.W - PhoneArea.Safe.xMax + 6f);
            if (rightX < leftX) rightX = leftX;
            var left = seat;
            left.x = leftX;
            var right = seat;
            right.x = rightX;
            bool aimRight = _cueAimGui.x >= PhoneArea.W * 0.5f;
            if (aimRight && !TutorCaptionBlocked(left, s)) return left;
            if (!aimRight && !TutorCaptionBlocked(right, s)) return right;
            if (!TutorCaptionBlocked(left, s)) return left;
            if (!TutorCaptionBlocked(right, s)) return right;
            return seat;
        }

        // Preferred stays when its plate already misses the glove sweep and the
        // top garden. Otherwise PlaceCaption sits under that band. A side seat
        // keeps the preferred y. ParkOffGlove is the last glove dodge. The gift
        // drop is added only when this sentence is the gift line and the chosen
        // seat is lower than the preferred one.
        Rect FitTutorSeat(Rect preferred, float s, bool giftDrop)
        {
            float margin = CaptionGloveMargin * s;
            bool haveGlove = GloveArcRect(s, false, out var sweep);
            var zone = preferred;
            if (haveGlove)
                zone = new Rect(sweep.xMin - margin, sweep.yMin - margin, sweep.width + margin * 2f, sweep.height + margin * 2f);

            bool HitsGlove(Rect text)
            {
                if (!haveGlove) return false;
                return CoachPanelRect(text).Overlaps(zone);
            }

            bool HitsGarden(Rect text, out float low)
            {
                return TopGardenHits(CoachPanelRect(text), margin, out low);
            }

            // Daily claim lives in the petals, so the bloom is not a block there.
            // Other splash lines stay off the logo and the LEVEL flower.
            bool Blocked(Rect text)
            {
                if (_dailyOpen)
                {
                    float words = FlowerLevelTop() - 4f;
                    return text.yMax > words;
                }
                if (!_splash) return false;
                var panel = CoachPanelRect(text);
                var flower = FlowerPlayRect();
                if (flower.width > 2f && panel.Overlaps(flower)) return true;
                var halo = SplashTitleHalo();
                return halo.height > 2f && panel.Overlaps(halo);
            }

            Rect WithGiftDrop(Rect cand)
            {
                if (!giftDrop || cand.y <= preferred.y + 0.5f) return cand;
                float kept = cand.y;
                cand.y += GiftCaptionDrop * s;
                float cap = PhoneArea.H - cand.height - 8f;
                if (cand.y > cap) cand.y = cap;
                if (cand.y < 8f) cand.y = 8f;
                if (HitsGlove(cand) || HitsGarden(cand, out _) || Blocked(cand))
                    cand.y = kept;
                return cand;
            }

            bool ClearOfBoth(Rect text)
            {
                return !HitsGlove(text) && !HitsGarden(text, out _) && !Blocked(text);
            }

            bool gardenHit = HitsGarden(preferred, out float gardenBottom);
            bool gloveHit = HitsGlove(preferred);
            if (!gloveHit && !gardenHit)
                return preferred;

            float band = -1f;
            if (gloveHit) band = zone.yMax;
            if (gardenHit)
            {
                float g = gardenBottom + margin;
                if (g > band) band = g;
            }
            const float padY = 12f;
            float belowY = band + padY - 8f * s;
            var under = WithGiftDrop(PlaceCaption(s, preferred.width, preferred.height, belowY));
            if (ClearOfBoth(under))
                return under;

            Rect gloveClear = preferred;
            bool foundGloveClear = false;
            if (!HitsGlove(under) && !Blocked(under))
            {
                gloveClear = under;
                foundGloveClear = true;
            }
            if (haveGlove)
            {
                float aboveY = zone.yMin - margin - padY - preferred.height;
                if (aboveY >= 8f)
                {
                    var above = preferred;
                    above.y = aboveY;
                    above = WithGiftDrop(above);
                    if (ClearOfBoth(above))
                        return above;
                    if (!foundGloveClear && !HitsGlove(above) && !Blocked(above))
                    {
                        gloveClear = above;
                        foundGloveClear = true;
                    }
                }
                float leftX = zone.xMin - margin - preferred.width;
                float rightX = zone.xMax + margin;
                var left = new Rect(leftX, preferred.y, preferred.width, preferred.height);
                var right = new Rect(rightX, preferred.y, preferred.width, preferred.height);
                bool leftOk = leftX >= 4f && ClearOfBoth(left);
                bool rightOk = right.xMax <= PhoneArea.W - 4f && ClearOfBoth(right);
                if (leftOk || rightOk)
                {
                    bool wantLeft = _cueAimGui.x >= PhoneArea.W * 0.5f;
                    if (wantLeft && leftOk) return left;
                    if (!wantLeft && rightOk) return right;
                    if (leftOk) return left;
                    return right;
                }
                if (!leftOk && leftX >= 4f && !HitsGlove(left) && !Blocked(left) && !foundGloveClear)
                {
                    gloveClear = left;
                    foundGloveClear = true;
                }
                if (!rightOk && right.xMax <= PhoneArea.W - 4f && !HitsGlove(right) && !Blocked(right) && !foundGloveClear)
                {
                    gloveClear = right;
                    foundGloveClear = true;
                }
                var parked = WithGiftDrop(ParkOffGlove(preferred, s));
                if (ClearOfBoth(parked))
                    return parked;
                if (!foundGloveClear && !HitsGlove(parked) && !Blocked(parked))
                {
                    gloveClear = parked;
                    foundGloveClear = true;
                }
            }
            return foundGloveClear ? gloveClear : preferred;
        }

        // Feeders and the top row only, and only while the garden is the playfield.
        // bottom is the lowest GUI edge of that band. True when the plate touches it.
        bool TopGardenHits(Rect panel, float margin, out float bottom)
        {
            bottom = 0f;
            if (_splash || _home != HomeFace.Splash) return false;
            if (_levelHive || _hiveInspect >= 0 || _gift != GiftFace.None) return false;
            var cam = _garden.Cam;
            if (cam == null) return false;
            bool any = false;
            bool hit = false;
            float lowEdge = 0f;
            void Take(Bounds world)
            {
                if (!ProjectGui(cam, world, 0f, out var box)) return;
                if (!any || box.yMax > lowEdge) lowEdge = box.yMax;
                any = true;
                var grown = new Rect(box.xMin - margin, box.yMin - margin, box.width + margin * 2f, box.height + margin * 2f);
                if (panel.Overlaps(grown)) hit = true;
            }
            var feeders = _garden.Feeders;
            if (feeders != null)
            {
                for (int i = 0; i < feeders.Length; i++)
                {
                    var feeder = feeders[i];
                    if (feeder == null) continue;
                    var parts = feeder.GetComponentsInChildren<SpriteRenderer>();
                    for (int p = 0; p < parts.Length; p++)
                    {
                        var sr = parts[p];
                        if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                        Take(sr.bounds);
                    }
                }
            }
            var branches = _garden.Branches;
            if (branches != null)
            {
                int n = branches.Length < 2 ? branches.Length : 2;
                for (int i = 0; i < n; i++)
                {
                    var view = branches[i];
                    if (view == null) continue;
                    var wood = view.Wood;
                    if (wood != null && wood.enabled && wood.gameObject.activeInHierarchy)
                        Take(wood.bounds);
                    var birds = view.Birds;
                    for (int b = 0; b < birds.Length; b++)
                    {
                        var sr = birds[b];
                        if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                        var idle = sr.GetComponent<BirdIdle>();
                        if (idle != null && idle.Shrouded) continue;
                        Take(sr.bounds);
                    }
                }
            }
            bottom = lowEdge;
            return any && hit;
        }

        // Build 50: every tutorial caption is a little bigger. This one number is the only
        // place that size is chosen. PaintCoachCaption applies it to the size range it
        // fits, and the lessons that measure their plate first (FitCaptionBox, the daily
        // box) apply it through CaptionPx, so the plate and the text agree.
        const float CaptionFontBoost = 1.14f;

        static int CaptionPx(int px) => Mathf.Max(1, Mathf.RoundToInt(px * CaptionFontBoost));

        // Box whose CoachPanelRect plate keeps only `slack` of the empty space above and below
        // the text (the text is drawn MiddleCenter in the unchanged text box, so it stays put).
        static Rect CaptionPlateBox(Rect r, Vector2 platePad, float textH, float textBoxH, float slack)
        {
            if (slack >= 0.999f || textH <= 1f) return r;
            float pad = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f).y + (platePad.y > 0f ? platePad.y : 0f);
            float plateH = r.height + pad * 2f;
            float inkH = textH;  // an overflowing line keeps the full box
            float slackH = Mathf.Max(0f, plateH - inkH) * Mathf.Clamp01(slack);
            float boxH = Mathf.Max(4f, inkH + slackH - pad * 2f);
            if (boxH >= r.height) return r;
            return new Rect(r.x, r.center.y - boxH * 0.5f, r.width, boxH);
        }

        // Text rect inside a caption seat. The plate pad is why a line that fits the
        // outer box can still wrap. LockBreaks measures this inner width.
        static void CaptionTextRect(Rect r, float s, out Rect textR)
        {
            float padX = Mathf.Clamp(r.width * 0.055f, 10f * s, 18f * s);
            float padY = Mathf.Clamp(r.height * 0.10f, 6f * s, 14f * s);
            textR = new Rect(
                r.x + padX,
                r.y + padY,
                Mathf.Max(48f, r.width - padX * 2f),
                Mathf.Max(24f, r.height - padY * 2f));
        }

        // Shared tutorial caption: even inset, balanced wrap, one outline weight.
        // platePad: extra plate per side from a caption anchor (CoachPanelRect). The text box
        // and the fitted font do not change with it.
        // slack: share of the plate's empty space above/below the fitted text to keep (1 = the
        // full box, StandardCaptionSlack for the standard caption). Text box and font unchanged.
        // topAlign: a top-anchored seat (poker hold/back) keeps its plate top where the full
        // plate's top was and lifts the text with it, so the gap above stays the seat's gap.
        public static string CapFontDbg = "";
        public static bool CaptionBanner = true;
        public static int BannerUses, SnugUses;
        public static string BannerSkip = "", BannerLast = "";
        GUIContent _bandContent;
        Rect _captionSubject;
        Rect _bannerLast;
        int _bannerLastFrame = -10;
        int _captionSubjectFrame = -10;
        // A lesson names what its caption is about; the banner keeps off it.
        void NoteCaptionSubject(Rect r) { _captionSubject = r; _captionSubjectFrame = Time.frameCount; }
        string BannerText;

        // Banner unless it cannot apply: a popup owns the screen (the caption belongs to that
        // card), the bee callout (tied to its icon), or the band would cover the glove's
        // target (captions and the glove never cover required UI).
        // Build 86: a caption picks banner or snug ONCE, before its first frame, and keeps it.
        // Before, the Daily line showed as a banner until its glove posed, then snapped to
        // the snug box. The decision now also knows the lesson's target up front.
        string _bandStyleFor;
        bool _bandStyleBanner;
        string _capSpot; bool _capNoGate;
        string _bannerInkSpot;
        void CapSpot(string id) { _capSpot = id; }

        bool CaptionBannerFits(string text, Rect seat, float s, out Rect band, out int px)
        {
            // Build 86 (Brandon): every caption spot has a FIXED hand-assigned style from
            // CaptionStyles. No runtime switching: the style holds through press and fade.
            string spot = _capSpot ?? "";
            _capSpot = null;
            band = default; px = 0;
            if (!CaptionStyles.IsBanner(spot)) { SnugUses++; BannerSkip = "table snug " + spot; return false; }
            _capNoGate = true;
            bool fits = CaptionBannerFitsRaw(text, seat, s, spot, out band, out px);
            if (fits) _bannerInkSpot = spot;
            _capNoGate = false;
            return fits;
        }

        // b92: screen y (GUI, down) of the highest thing on the board: the top branch row, its
        // standing birds, and the birds lifted off the selected branch. False off a garden.
        int _boardTopFrame = -10; float _boardTopY;
        bool BoardTopGui(out float y)
        {
            y = _boardTopY;
            if (_boardTopFrame == Time.frameCount) return _boardTopY > 0f;
            _boardTopFrame = Time.frameCount; _boardTopY = 0f; y = 0f;
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null) return false;
            float worldTop = float.NegativeInfinity;
            for (int i = 0; i < branches.Length; i++)
            {
                var view = branches[i];
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                var rs = view.GetComponentsInChildren<Renderer>();
                for (int k = 0; k < rs.Length; k++)
                    if (rs[k].enabled && rs[k].bounds.max.y > worldTop) worldTop = rs[k].bounds.max.y;
                if (i == _sel) worldTop = Mathf.Max(worldTop, view.transform.position.y + LiftHead);
            }
            if (float.IsNegativeInfinity(worldTop)) return false;
            var sp = cam.WorldToScreenPoint(new Vector3(cam.transform.position.x, worldTop, 0f));
            if (sp.z < 0f) return false;
            _boardTopY = PhoneArea.H - sp.y;
            y = _boardTopY;
            return _boardTopY > 0f;
        }

        // b95: screen y (GUI, down) of the lowest thing on the board: the bottom branch row and
        // its birds. False off a garden.
        int _boardBotFrame = -10; float _boardBotY;
        bool BoardBottomGui(out float y)
        {
            y = _boardBotY;
            if (_boardBotFrame == Time.frameCount) return _boardBotY > 0f;
            _boardBotFrame = Time.frameCount; _boardBotY = 0f; y = 0f;
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null) return false;
            float worldLow = float.PositiveInfinity;
            for (int i = 0; i < branches.Length; i++)
            {
                var view = branches[i];
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                var rs = view.GetComponentsInChildren<Renderer>();
                for (int k = 0; k < rs.Length; k++)
                    if (rs[k].enabled && rs[k].bounds.min.y < worldLow) worldLow = rs[k].bounds.min.y;
            }
            if (float.IsPositiveInfinity(worldLow)) return false;
            var sp = cam.WorldToScreenPoint(new Vector3(cam.transform.position.x, worldLow, 0f));
            if (sp.z < 0f) return false;
            _boardBotY = PhoneArea.H - sp.y;
            y = _boardBotY;
            return _boardBotY > 0f;
        }

        // b95 (Brandon): where a garden banner can ride at the bottom: below the lowest branch row
        // and above the restart and hive controls. Pure geometry, shared with the tests.
        // False when the band does not fit there; the lesson then keeps the top seat.
        // b98 (Brandon): a garden lesson banner sits at the BOTTOM of the screen, under the lowest branch
        // row. It may cover the restart / hive controls (they are not part of any lesson step), but never
        // a bird row. False when even the very bottom would leave it over the lowest branch row.
        // b100 (Brandon): only these three lesson captions ride the lifted bottom seat: the first lesson,
        // "Tap a matching or empty branch.", and the one after them ("Nowhere to go yet."). Every other
        // garden caption (gift "Stuck?", leaves, pests, bees...) keeps its own seat.
        public static readonly string[] GardenBottomLines =
        {
            CoachTap.Caption(CoachStep.CoachPickup), CaptionLayout.CoachPlaceLine, CaptionLayout.FirstClearLine, CaptionLayout.CoachNowhereLine,
            CaptionLayout.BeePestLine, // b103: bees-on-a-branch rides the same bottom seat
        };
        public static bool IsGardenBottomLine(string text)
        {
            for (int i = 0; i < GardenBottomLines.Length; i++)
                if (text == GardenBottomLines[i]) return true;
            return false;
        }

        public static float GardenRefBandH(float w, float h, Rect safe, float s, float own)
        {
            float refH = own;
            // The three garden-lesson banners that share the lifted bottom seat.
            string[] lines = GardenBottomLines;
            for (int i = 0; i < lines.Length; i++)
            {
                var r = BannerRect("coach.line", lines[i], w, h, safe, new Rect(0f, 0f, w, 10f), 0f, false, s, out _, false);
                if (r.height > refH) refH = r.height;
            }
            return refH;
        }

        // b101 (Brandon): the lesson banner seat is FIXED: lifted bottom seat, always. No top fallback and no
        // dependence on the lowest bird (it moves as birds lift and hop) or on the glove aim (it changes per
        // step). It may cover the lower rows or the restart spiral; the glove avoids it by pose.
        // Computed from the tallest of the lesson banners and cached per screen layout.
        static float _gardenSeatKey = float.NaN, _gardenSeatY;
        public static float GardenFixedSeatY(float w, float h, Rect safe, float s, float own)
        {
            float key = w * 31f + h * 17f + safe.yMin * 7f + safe.height * 3f + s * 1009f;
            if (key == _gardenSeatKey) return _gardenSeatY;
            float inset = Mathf.Max(8f, CaptionLayout.BottomInset(w, h, safe) + 4f); // b120 R8
            float refH = GardenRefBandH(w, h, safe, s, 0f);
            CornerAnchor.Garden(w, h, safe, out _, out _, out _, out _, out var hive);
            var restart = CornerAnchor.GardenBottomSeat(w, h, safe); // b102 banner seat, not the moved button
            float y = GardenBannerY(refH, 0f, restart, hive, h, inset, 8f * s, 0f);
            _gardenSeatKey = key; _gardenSeatY = y;
            return y;
        }

        // The rowBottom argument is kept for callers and tests, and ignored on purpose.
        public static bool GardenBottomSeat(float bandH, float rowBottom, float screenH, float safeBottom, float gap, out float y)
        {
            y = screenH - safeBottom - gap - screenH * CaptionLayout.GardenBannerLiftFrac - bandH;
            return true;
        }

        // iPad home indicator. WebGL often reports no inset, and the L5 bee plate then
        // ended near y 1158 while the safe edge was about 1146 (1180 - 34).
        public static void ClampGardenBand(ref Rect band, float screenW, float screenH, Rect safe)
        {
            float inset = safe.height > 2f ? safe.yMin : 0f;
            if (inset < 0f) inset = 0f;
            // Home indicator. The iPad play column is phone-shaped, so aspect does not
            // mark it as a tablet, and WebGL often reports safe.yMin as 0.
            if (inset < 34f) inset = 34f;
            float limit = screenH - inset - 4f;
            if (limit < 4f) return;
            if (band.yMax > limit) band.y = Mathf.Max(0f, limit - band.height);
        }

        public static float GardenBannerY(float bandH, float rowBottom, Rect restart, Rect hive, float screenH, float safeBottom, float gap, float topY)
        {
            // b102 (Brandon): the banner is centred on the garden restart button's own rect, so it covers the
            // button fully with the same air above and below. Without a restart rect the old lift applies.
            if (restart.width > 2f && restart.height > 2f)
            {
                // Centred on the button, but never below the bottom safe edge (tablet buffer is small).
                float yc = restart.center.y - bandH * 0.5f;
                float yMax = screenH - safeBottom - gap - bandH;
                return Mathf.Min(yc, yMax);
            }
            if (!_gardenSeatFallbackLogged)
            {
                _gardenSeatFallbackLogged = true;
                Debug.LogWarning("[banner] garden seat fallback: no restart rect, using " + (CaptionLayout.GardenBannerLiftFrac * 100f).ToString("0.0") + "% lift");
            }
            GardenBottomSeat(bandH, rowBottom, screenH, safeBottom, gap, out float y);
            return y;
        }
        static bool _gardenSeatFallbackLogged;

        public static bool BottomBannerSeat(float bandH, float rowBottom, Rect restart, Rect hive, float screenH, float safeBottom, float gap, out float y)
        {
            y = 0f;
            float ceil = screenH - safeBottom;
            if (restart.width > 2f && restart.yMin < ceil) ceil = restart.yMin;
            if (hive.width > 2f && hive.yMin < ceil) ceil = hive.yMin;
            ceil -= gap;
            float floor = rowBottom + gap;
            if (ceil - floor < bandH) return false;
            y = ceil - bandH;
            return true;
        }

        // The live step's own control, known before its glove poses (home rail lessons).
        bool BandCoversStepTarget(Rect band)
        {
            int rail = HomeStepRail();
            if (rail < 0) return false;
            var r = RailTapRect(rail);
            return r.width > 2f && band.Overlaps(r);
        }

        bool CaptionBannerFitsRaw(string text, Rect seat, float s, string spot, out Rect band, out int px)
        {
            band = default; px = 0;
            if (!CaptionBanner || string.IsNullOrEmpty(text)) return false;
            var om = OpenModal();
            // The adopt scene is a home lesson, not a card: its captions take the banner.
            bool popup = om != ModalBlock.Id.None && om != ModalBlock.Id.Adopt && om != ModalBlock.Id.Streak;
            if (!_capNoGate && (popup || CaptionLayout.WantsBeeIcon(text))) { SnugUses++; BannerSkip = popup ? "popup " + OpenModal() : "bee"; return false; }
            float w = PhoneArea.W;
            float screenH = PhoneArea.H;
            var safe = PhoneArea.Safe;
            // Shared seat first. The glove check uses this band, then a spot with Drop
            // lowers its own bottom over the VIP badge. Other spots never enter that step.
            band = BannerRect(spot, text, w, screenH, safe, seat, _pokerTitleBottom, _adoptLive, s, out px, false);
            // The coins line seats from the poker button and the glove's whole path
            // (perch, arc, landed hand), not from the live frame, so it holds still and
            // keeps the banner style every frame (no flip to the snug box).
            if (spot == "home.poker")
            {
                var stP = CoachLineStyle();
                var fitP = CaptionLayout.FitBanner(stP, text, CaptionLayout.BannerMeasureWidth(w, stP, text, px), px, CaptionLayout.BannerLineCap(w));
                BannerText = string.IsNullOrEmpty(fitP.Shown) ? text : fitP.Shown;
                px = fitP.Font;
                band = PokerCoinsBand(band, w, screenH, safe, s);
                BannerSkip = "";
                BannerUses++;
                return true;
            }
            var st = CoachLineStyle();
            bool ruleLine = RuleTips.IsLine(text);
            float maxW = ruleLine ? CaptionLayout.RuleTextWidth(w) : CaptionLayout.BannerMeasureWidth(w, st, text, px);
            if (ruleLine)
            {
                var kept = CaptionLayout.FitKept(st, text, maxW, px, CaptionLayout.RuleFontFloor(px));
                BannerText = string.IsNullOrEmpty(kept.Shown) ? text : kept.Shown;
                px = kept.Font;
            }
            else
            {
                var fitted = CaptionLayout.FitBanner(st, text, maxW, px, CaptionLayout.BannerLineCap(w));
                BannerText = string.IsNullOrEmpty(fitted.Shown) ? text : fitted.Shown;
                px = fitted.Font;
            }
            float minTop = Mathf.Max(safe.yMin, TopHud() + (56f * 2f + 4f) * s * 0.92f);
            if (spot != "coach.line" && spot != "coach.rule" && spot != "bee.garden") minTop = Mathf.Max(minTop, HomeBannerTop(screenH, safe, s));
            float gap = 8f * s;
            // The bee banner stays high under the title. Sliding it under a subject
            // would drop it onto the hive and the glove.
            bool bee = spot == "bee.garden";
            // b95 (Brandon): a garden lesson banner rides at the BOTTOM, in the clear band under the
            // lowest branch row and over the restart / hive controls, when it fits there and the
            // glove target is not in it. Otherwise it keeps the top seat (rules below).
            bool bottomSeat = false;
            // Rule tips (nap, feeder, crowns) used the top seat and covered the first
            // bird rows. They ride the same bottom safe band as the other garden banners.
            // Lightning used that top band (about y192 on the 820 column). Same seat,
            // without joining GardenBottomLines, so the shared seat height stays put.
            if ((spot == "coach.line" && (IsGardenBottomLine(text) || CaptionLayout.IsFireLine(text))) || spot == "coach.rule" || RuleTips.IsLine(text))
            {
                band.y = GardenFixedSeatY(w, screenH, safe, s, band.height);
                bottomSeat = true;
            }
            // b94 (Brandon): the Watch-ad caption is a full-width banner that rides below the Watch
            // flower and the glove, never above them over the card.
            bool adHand = spot == "ad.hand";
            Rect adAvoid = default;
            if (adHand)
            {
                GiftCardLayout(s, out _, out var adFlower);
                adAvoid = adFlower;
                if (_gloveKeepOff.width > 2f) adAvoid = Rect.MinMaxRect(Mathf.Min(adAvoid.xMin, _gloveKeepOff.xMin), Mathf.Min(adAvoid.yMin, _gloveKeepOff.yMin), Mathf.Max(adAvoid.xMax, _gloveKeepOff.xMax), Mathf.Max(adAvoid.yMax, _gloveKeepOff.yMax));
                var adHandBox = GloveBodyFresh();
                float adFloor = adAvoid.yMax;
                if (adHandBox.width >= 2f && adHandBox.yMax > adFloor) adFloor = adHandBox.yMax;
                if (band.y < adFloor + gap) band.y = adFloor + gap;
            }
            // Brandon: the Back tip starts above the hand, to the right of the medal,
            // so it does not sit in the screen-bottom band under the glove. It may
            // still cover whatever is behind that upper-right plate.
            bool pokerBack = spot == "poker.back";
            if (pokerBack)
            {
                band = PokerBackBand(band, screenH, safe, s);
                bottomSeat = true;
            }
            if (!bee && !adHand && !bottomSeat)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    bool moved = false;
                    for (int k = 0; k < 2; k++)
                    {
                        Rect subj = k == 0 ? (_captionSubjectFrame >= Time.frameCount - 1 ? _captionSubject : default)
                            : (_gloveTapRectOn && GloveTargetFresh() ? _gloveTapRect : default);
                        if (subj.width < 2f || !band.Overlaps(subj)) continue;
                        float up = subj.yMin - band.height - gap;
                        band.y = up >= minTop ? up : subj.yMax + gap;
                        moved = true;
                    }
                    // b89 (Brandon): the hand itself, not just its tap target, stays off
                    // the banner. Lift the band over the glove's drawn box when there
                    // is room above; otherwise the glove is clipped at the band edge.
                    // b92 (Brandon): a garden banner also stays off the top branch row and the
                    // birds lifted above it. Lift the band over that row when there is room above.
                    if ((spot == "coach.line" || spot == "coach.rule") && BoardTopGui(out float rowTop) && band.yMax > rowTop - gap)
                    {
                        float up = rowTop - gap - band.height;
                        if (up >= minTop && band.y - up > 0.5f) { band.y = up; moved = true; }
                        // b94: no room to clear the row. Ride as high as the HUD allows so the
                        // banner hides the fewest birds, and the glove comes in beneath it.
                        else if (up < minTop && band.y - minTop > 0.5f) { band.y = minTop; moved = true; }
                    }
                    var hand = GloveBodyFresh();
                    if (hand.width >= 2f && band.Overlaps(hand))
                    {
                        float up = hand.yMin - band.height - gap;
                        if (up >= minTop && band.y - up > 0.5f) { band.y = up; moved = true; }
                    }
                    if (!moved) break;
                }
                // A rule tip has no glove. A stale tap rect must not drop it onto the snug
                // plate (412 painted dark type with no banner behind it).
                if (!RuleTips.IsLine(text) && _gloveTapRectOn && GloveTargetFresh() && _gloveTapRect.width > 2f && band.Overlaps(_gloveTapRect)) { SnugUses++; BannerSkip = "glove target"; return false; }
            }
            else if (bee && band.y < minTop + screenH * CaptionLayout.BeeGardenDropFrac)
                band.y = minTop + screenH * CaptionLayout.BeeGardenDropFrac;
            float drop = CaptionStyles.Drop(spot);
            if (drop > 0f)
                CoverDown(ref band, AdoptVipBadgeRect(w, screenH, safe), drop * s, SplashWordBottom(screenH, safe, s), MinLogoClear(screenH, safe, s));
            if (band.yMax > screenH) band.y = screenH - band.height;
            if (bottomSeat) ClampGardenBand(ref band, w, screenH, safe);
            if (adHand && band.Overlaps(adAvoid)) { SnugUses++; BannerSkip = "watch button"; return false; }
            BannerSkip = "";
            BannerUses++;
            return true;
        }

        // 'Tap the back button to return home.' Upper seat, right of the medal and
        // the glove lane, top edge above the hand. Not the screen-bottom band.
        Rect PokerBackBand(Rect band, float h, Rect safe, float s)
        {
            var back = _pokerCapGeo.Back;
            float winW = Screen.width > 2 ? Screen.width : PhoneArea.W;
            float winH = Screen.height > 2 ? Screen.height : PhoneArea.H;
            var aim = back.width > 2f ? PokerBackSettleAim(back.center, back, winW, winH) : new Vector2(48f, 48f);
            float width = PhoneArea.W > 2f ? PhoneArea.W : band.width;
            return PokerBackTipBand(width, h, safe, s, band.height, back, aim);
        }

        // Full-width coins tip under the glove's whole path (perch, arc, landed hand).
        // Seating it under the fingertip alone left the approach crossing the words, and
        // lifting the band off the LEVEL disc put it back on the finger. The plate stays
        // under the path. On a short phone it may cover the top of the LEVEL face.
        Rect PokerCoinsBand(Rect band, float w, float h, Rect safe, float s)
        {
            float gap = PokerTipClearGap(s);
            float safeTop = h - safe.yMax, safeBottom = h - safe.yMin; // safeArea is bottom-up
            float minTop = Mathf.Max(safeTop, HomeBannerTop(h, safe, s));
            var button = SplashPokerRect();
            if (button.width > 2f)
            {
                var aim = GloveTargetAt(button, PokerGloveU, PokerGloveV);
                var rail = SettledRailIcon(PhoneArea.W, PhoneArea.H, PhoneArea.Safe, true, 0);
                float rowBottom = rail.height > 2f ? rail.yMax : float.NegativeInfinity;
                float pathBottom = PokerGlovePathBottom(aim.y, rowBottom, s);
                if (button.yMax > pathBottom) pathBottom = button.yMax;
                band.y = PokerTipBandY(pathBottom, band.height, minTop, safeBottom, gap);
                return band;
            }
            band.y = CoinsBannerY(w, h, safe, s, minTop, band.y);
            LiftOffMainButtons(ref band, w, h, safe, s, default, minTop);
            if (band.yMax > safeBottom) band.y = safeBottom - band.height;
            if (band.y < minTop) band.y = minTop;
            return band;
        }

        // b95 (Brandon): the home coins banner seats with its top edge just under "LEVEL N", so the
        // Easy line and the rest of the face are fully covered and the lettering and avatar are not.
        public static float CoinsBannerY(float w, float h, Rect safe, float s, float minTop, float fallback)
        {
            var lvl = SplashPress.LayoutLevel(w, h, safe).Rect;
            if (lvl.width <= 2f) return fallback;
            return Mathf.Max(minTop, LevelLettersBottom(FlowerDisc(lvl, 0f)) + 2f * s);
        }

        // Full-width banner rect for one caption spot. cover false is the shared seat
        // every banner used to take. cover true (the test, and a Drop spot after the
        // glove check) lets that one entry move down over the home VIP badge.
        public static Rect BannerRect(string spot, string text, float w, float h, Rect safe, Rect seat, float titleBottom, bool adoptLive, float s, out int px, bool cover = true)
        {
            px = CaptionLayout.BannerFont(w, h);
            var st = CoachLineStyle();
            int keep = st.fontSize;
            bool wrap = st.wordWrap;
            bool ruleLine = RuleTips.IsLine(text);
            float maxW = ruleLine ? CaptionLayout.RuleTextWidth(w) : CaptionLayout.BannerMeasureWidth(w, st, text ?? "", px);
            float th = px;
            try
            {
                if (ruleLine)
                {
                    var kept = CaptionLayout.FitKept(st, text ?? "", maxW, px, CaptionLayout.RuleFontFloor(px));
                    px = kept.Font;
                    th = kept.TextH;
                }
                else
                {
                    var fit = CaptionLayout.FitBanner(st, text ?? "", maxW, px, CaptionLayout.BannerLineCap(w));
                    px = fit.Font;
                    st.wordWrap = true;
                    st.fontSize = px;
                    var content = new GUIContent(string.IsNullOrEmpty(fit.Shown) ? (text ?? "") : fit.Shown);
                    th = st.CalcHeight(content, maxW) - CaptionLayout.GapCut(st, content.text);
                }
                if (th < 1f) th = 1f;
            }
            finally
            {
                st.fontSize = keep;
                st.wordWrap = wrap;
            }
            float bh = CaptionLayout.BannerBandHeight(th, px);
            if (s < 0.01f) s = 1f;
            float minTop = Mathf.Max(safe.yMin, TopHudBox(h, safe, 0f) + (56f * 2f + 4f) * s * 0.92f);
            // b94/b118: home banners (everything but the garden and the bee callout) clear the DRAWN logo plus a visible gap.
            if (spot != "coach.line" && spot != "coach.rule" && spot != "bee.garden") minTop = Mathf.Max(minTop, HomeBannerTop(h, safe, s));
            float y = seat.y - (bh - seat.height) * 0.85f;
            if (y < minTop) y = minTop;
            // b86: while adopt is up, every banner starts under the title. Only a spot
            // with Drop then moves down; the others keep this seat.
            if (adoptLive)
                y = Mathf.Max(safe.yMin, (titleBottom > 8f ? titleBottom : h * 0.17f) + 4f * s, spot == "bee.garden" ? 0f : HomeBannerTop(h, safe, s));
            // Bee callout: high under the title / coin row, clear of the hive.
            if (spot == "bee.garden")
                y = minTop + h * CaptionLayout.BeeGardenDropFrac;
            var band = new Rect(0f, y, w, bh);
            Rect badge = default;
            if (cover && CaptionStyles.Drop(spot) > 0f)
            {
                badge = AdoptVipBadgeRect(w, h, safe);
                CoverDown(ref band, badge, CaptionStyles.Drop(spot) * s, SplashWordBottom(h, safe, s), MinLogoClear(h, safe, s));
            }
            bool gardenSpot = spot == "coach.line" || spot == "coach.rule" || spot == "bee.garden";
            LiftOffMainButtons(ref band, w, h, safe, s, badge, gardenSpot ? 0f : HomeBannerTop(h, safe, s), !gardenSpot);
            if (spot == "album.coach")
                ParkAlbumBand(ref band, w, h, safe, s);
            return band;
        }

        // The honey sentence sits clear of the inspect card and of the home buttons.
        // A band that still overlaps one ends a gap above it, or moves under the card
        // when that strip is free.
        static void ParkAlbumBand(ref Rect band, float w, float h, Rect safe, float s)
        {
            float gap = 8f * (s > 0.01f ? s : 1f);
            var buttons = new Rect[4];
            int n = FillMainButtons(w, h, safe, buttons);
            ClipBandAbove(ref band, buttons, n, gap);
            float inset = Mathf.Max(34f, safe.yMin);
            var card = SeatedInspectCard(w, h, inset, s);
            if (card.width < 2f || card.height < 2f || !band.Overlaps(card)) return;
            float keepY = band.y;
            float keepH = band.height;
            float below = card.yMax + gap;
            var moved = band;
            moved.y = below;
            bool room = below + band.height <= h - inset + 0.5f && !BandHits(moved, buttons, n);
            if (room)
            {
                band.y = below;
                ClipBandAbove(ref band, buttons, n, gap);
                if (!band.Overlaps(card) && !BandHits(band, buttons, n)) return;
                band.y = keepY;
                band.height = keepH;
            }
            float end = card.yMin - gap;
            if (band.y < end - 4f)
                band.height = end - band.y;
            ClipBandAbove(ref band, buttons, n, gap);
        }

        static void ClipBandAbove(ref Rect band, Rect[] buttons, int n, float gap)
        {
            for (int i = 0; i < n; i++)
            {
                if (buttons[i].width < 2f || buttons[i].height < 2f || !band.Overlaps(buttons[i])) continue;
                float end = buttons[i].yMin - gap;
                if (band.y < end - 4f)
                    band.height = end - band.y;
            }
        }

        static bool BandHits(Rect band, Rect[] buttons, int n)
        {
            for (int i = 0; i < n; i++)
                if (buttons[i].width > 2f && band.Overlaps(buttons[i])) return true;
            return false;
        }

        // Play flower, garden restart, garden hive, settings gear. A banner may cover
        // the adopt VIP badge; it may not cover one of these.
        public static int FillMainButtons(float w, float h, Rect safe, Rect[] dst)
        {
            return FillMainButtons(w, h, safe, dst, true);
        }

        public static int FillMainButtons(float w, float h, Rect safe, Rect[] dst, bool gearShown)
        {
            if (dst == null || dst.Length < 4) return 0;
            dst[0] = SplashPress.LevelRect(w, h, safe);
            CornerAnchor.Garden(w, h, safe, out _, out _, out _, out var restart, out var hive);
            dst[1] = restart;
            dst[2] = hive;
            dst[3] = gearShown ? SettingsGearRect(w, h, safe) : default;
            return 4;
        }

        static bool CoversBadge(Rect band, Rect badge)
        {
            if (badge.width < 2f || badge.height < 2f) return true;
            return band.xMin <= badge.xMin + 0.5f
                && band.yMin <= badge.yMin + 0.5f
                && band.xMax >= badge.xMax - 0.5f
                && band.yMax >= badge.yMax - 0.5f;
        }

        static void LiftOffMainButtons(ref Rect band, float w, float h, Rect safe, float s, Rect mustCover, float floorY = 0f, bool gearShown = true)
        {
            var buttons = new Rect[4];
            int n = FillMainButtons(w, h, safe, buttons, gearShown);
            float gap = 8f * (s > 0.01f ? s : 1f);
            for (int pass = 0; pass < n; pass++)
            {
                int hit = -1;
                for (int i = 0; i < n; i++)
                {
                    if (buttons[i].width > 2f && band.Overlaps(buttons[i])) { hit = i; break; }
                }
                if (hit < 0) return;
                var btn = buttons[hit];
                float above = btn.yMin - gap - band.height;
                float below = btn.yMax + gap;
                if (BannerPlaceClear(band, above, h, mustCover, buttons, n, floorY))
                    band.y = above;
                else if (BannerPlaceClear(band, below, h, mustCover, buttons, n, floorY))
                    band.y = below;
                else
                    return;
            }
        }

        static bool BannerPlaceClear(Rect band, float y, float h, Rect mustCover, Rect[] buttons, int n, float floorY = 0f)
        {
            if (y < 0f || y < floorY - 0.5f) return false;
            if (y + band.height > h + 0.5f) return false;
            var moved = band;
            moved.y = y;
            if (!CoversBadge(moved, mustCover)) return false;
            for (int i = 0; i < n; i++)
                if (buttons[i].width > 2f && moved.Overlaps(buttons[i])) return false;
            return true;
        }

        // VIP medal plus the No Ads ribbon, daily hidden (the greet packs VIP at the top of the left rail).
        public static Rect AdoptVipBadgeRect(float w, float h, Rect safe)
        {
            float size = SplashRailSize(w);
            float gap = Mathf.Max(24f, size * 0.30f);
            float y = h * 0.335f - size - gap;
            float lx = Mathf.Max(20f, safe.xMin + 12f);
            var medal = new Rect(lx, y, size, size);
            var ribbon = SplashNoAdsRibbon(medal);
            float x0 = medal.x < ribbon.x ? medal.x : ribbon.x;
            float y0 = medal.y < ribbon.y ? medal.y : ribbon.y;
            float x1 = medal.xMax > ribbon.xMax ? medal.xMax : ribbon.xMax;
            float y1 = medal.yMax > ribbon.yMax ? medal.yMax : ribbon.yMax;
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        // Slide the band down over `badge`, then a pad past it. Grow only when a pure
        // move would uncover the top of the badge. Clear the wordmark when that still covers.
        static void CoverDown(ref Rect band, Rect badge, float pad, float wordBottom, float minBottom = 0f)
        {
            if (badge.width < 2f || badge.height < 2f) return;
            if (pad < 0f) pad = 0f;
            float top = badge.yMin - pad;
            float bottom = badge.yMax + pad;
            if (band.y > top)
            {
                float lift = band.y - top;
                band.y -= lift;
                band.height += lift;
            }
            if (band.yMax < bottom)
            {
                float need = bottom - band.yMax;
                float room = top - band.y;
                if (room < 0f) room = 0f;
                float move = need < room ? need : room;
                band.y += move;
                band.height += need - move;
            }
            if (wordBottom > band.y && wordBottom <= top)
                band.y = wordBottom;
            // b118: on a short screen the rail badge reaches up beside the logo, so the full gap and the
            // badge top cannot both hold. The banner then keeps at least the minimum visible gap.
            else if (minBottom > band.y && wordBottom > top)
            {
                float shift = minBottom - band.y;
                band.y += shift;
            }
        }

        // b118 (Brandon): the DRAWN bottom of the FLOCK FIVE wordmark: two cap rows plus the letters'
        // 11-layer extrusion that DrawSplashWord paints below the face. b94's estimate left the
        // extrusion out, so banners sat flush against the visible logo. One number for every home banner.
        public static float LogoBottom(float screenH, Rect safe, float s)
        {
            return TopHudBox(screenH, safe, 0f) + ((56f * 2f + 4f) + 11f * 1.25f) * s * SplashLogoScale;
        }

        // Highest y a home-screen banner may start: under the drawn logo plus the shared visible gap.
        public static float HomeBannerTop(float screenH, Rect safe, float s)
        {
            return LogoBottom(screenH, safe, s) + CaptionLayout.LogoGap(screenH);
        }

        // The smallest visible gap a banner may keep under the drawn logo when the rail badge forces a squeeze.
        public static float MinLogoClear(float screenH, Rect safe, float s) => LogoBottom(screenH, safe, s) + Mathf.Max(8f, 8f * s);

        static float SplashWordBottom(float screenH, Rect safe, float s)
        {
            return HomeBannerTop(screenH, safe, s);
        }

        void PaintCoachCaption(string text, Rect r, float s, int lo, int hi, Vector2 platePad = default, bool opaque = false, float slack = 1f, bool topAlign = false)
        {
            // Shared caption paint. Every lesson draws through here, so a reset
            // cuts the plate before a stale rect or a leftover alpha can flash.
            if (CoachResetHolds()) return;
            string tipSpot = _capSpot;
            // b89: the table style decides the plate. A snug spot is never drawn as
            // a seat-filling box (the poker coins line was, after b88 widened its seat).
            if (slack >= 0.999f && CaptionStyles.IsSnug(_capSpot)) slack = 0f;
            var st = CoachLineStyle();
            if (_coachContent == null) _coachContent = new GUIContent();
            CaptionTextRect(r, s, out var textR);
            if (_coachSizedFor != text || Mathf.Abs(_coachSizedW - textR.width) > 1f || Mathf.Abs(_coachSizedH - textR.height) > 1f)
            {
                // Floor is the daily-line size. FitFloor wraps extra lines there
                // instead of shrinking further. Authored newlines stay.
                var fit = FitLessonText(text, textR.width, textR.height, lo, hi, PhoneArea.W, PhoneArea.H);
                _coachSizedPx = fit.Font;
                CapFontDbg = "font " + fit.Font + " hi " + hi + " textR " + textR + " r " + r + " fitH " + fit.TextH + " s " + s;
                _coachSizedTextH = fit.TextH;
                _coachShown = fit.Shown;
                _coachSizedFor = text;
                _coachSizedW = textR.width;
                _coachSizedH = textR.height;
            }
            st.fontSize = _coachSizedPx;
            st.wordWrap = false;
            _coachContent.text = _coachShown ?? text;
            var drawR = r;
            var drawText = textR;
            if (_coachSizedTextH > drawText.height + 1f)
            {
                float grow = _coachSizedTextH - drawText.height;
                drawText.height += grow;
                drawR.height += grow;
            }
            float fade = EaseOutCubic(_coachFade);
            // The old seat still runs the banner/snug gate (glove, counters). The
            // pixels are the shared pill: one height, one radius, one band.
            CaptionBannerFits(text, drawR, s, out _, out _);
            DrawTipFamily(text, fade, tipSpot);
        }

        // One seat per spot. Callers do not pass a rect: this looks up the layout.
        public static readonly string[] TipSpots =
        {
            "coach.line", "coach.rule", "gift.yours", "ad.hand",
            "poker.table", "poker.hold", "poker.back", "album.coach",
            "home.intro", "home.daily", "home.poker", "home.anchored",
            "daily.claim", "adopt.greet", "bee.garden",
            "badger.caption", "badger.lesson", "badger.pick",
            "restart.ask", "vip.welcome", "offer.clearads",
        };

        public static bool GardenTip(string spot)
        {
            return spot == "coach.line" || spot == "coach.rule" || spot == "gift.yours";
        }

        // The point size DrawTipFamily draws. A short plate on iPad home uses
        // the home class. The face stays at this size; a long line adds rows.
        public static int TipCap(float fieldW, float fieldH, Rect safe, string spot)
        {
            // b125: the hold plate can be narrower and shorter than the band (PokerHoldSeat).
            if (spot == "poker.hold") return PokerHoldCap(fieldW, fieldH, safe);
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try { return TipCap(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k), spot) * k; }
                finally { TipPill.Evaluating = was; }
            }
            var pill = TipPill.Snap(TipFrame(fieldW, fieldH, safe, spot));
            int cap = TipPill.Cap(fieldH);
            // Brandon: iPad garden, coach, rule, and gift stay at cap 30.
            if (IpadHomeField(fieldW, fieldH) && GardenTip(spot))
                cap = TipPill.IpadGardenCap;
            else if (IpadHomeField(fieldW, fieldH) && IpadHomeTip(spot))
                cap = TipPill.CapForHome(fieldH, pill.height);
            else if (pill.height + 1f < TipPill.Height(fieldH))
                cap = TipPill.CapForPlate(fieldH, pill.height);
            return cap;
        }

        // b126 (Inspector Dec 4, ff6278ce79): on iPad 820 the painted card backs ran to ~y 612
        // while the bet plate top sat at ~y 568. The painted backs end ~30 px below the
        // PokerTableRow box (582 at 24/20), so the seat clears the row by this overhang too.
        public const float PokerBetPaintedOverhang = 32f;

        // Keep the usual glove clearance when possible. On tablets the two rows
        // can extend into that space, especially with a bottom safe inset.
        static Rect PokerBetSeat(float w, float h, Rect safe, Rect seat, float gap)
        {
            var cards = PokerTableRow(w, h, safe);
            var hand = PokerHandRow(w, h, safe);
            float below = Mathf.Ceil(Mathf.Max(cards.yMax, hand.yMax) + gap + PokerBetPaintedOverhang * h / 1180f);
            float latest = Mathf.Floor(PokerButtonTop(w, h, safe) - gap - seat.height);
            seat.y = below <= latest
                ? Mathf.Clamp(seat.y, below, latest)
                : Mathf.Floor(Mathf.Min(cards.yMin, hand.yMin) - gap - seat.height);
            return seat;
        }

        // The plate a tip paints. Screen size and safe area are the only inputs.
        public static Rect TipFrame(float fieldW, float fieldH, Rect safe, string spot)
        {
            // Native-pixel screens (live iPhone 1206x2622, iPad 2360 tall) lay the tip
            // out in points and scale it back up. See TipPill.PointScale.
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                Rect scaled;
                try { scaled = TipPill.FromPoints(TipFrame(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k), spot), k); }
                finally { TipPill.Evaluating = was; }
                // The poker page lays out in native pixels, and its rows are not an exact k-times
                // copy of the point layout (1206x2622: the row is 332 pt-equivalent, 394 at 402x874).
                // The hold plate is reseated against the cards painted at this size.
                if (spot == "poker.hold")
                    scaled = TipPill.Snap(PokerHoldSeat(fieldW, fieldH, safe, scaled));
                else if (spot == "poker.table" && !TipPill.PhoneField(fieldW / k))
                    scaled = PokerBetSeat(fieldW, fieldH, safe, scaled, 4f * k);
                return scaled;
            }
            if (TipPill.PhoneField(fieldW))
                return PhoneTipBand(fieldW, fieldH, safe, spot);
            float bot = TipPill.SafeBottom(fieldH, safe);
            if (TipPill.BandFor(spot) == TipPill.Band.Raised)
                return TipPill.Place(fieldW, fieldH, bot, TipPill.Band.Raised);
            var floor = TipPill.Place(fieldW, fieldH, bot, TipPill.Band.Floor);
            if (spot == "poker.hold")
                return PokerHoldSeat(fieldW, fieldH, safe, floor);
            if (spot == "poker.table")
                return PokerBetSeat(fieldW, fieldH, safe,
                    TipPill.Above(floor, PokerCoachClear(fieldW, fieldH, safe), fieldH), 4f);
            if (spot == "poker.back")
                return TipPill.Above(floor, PokerCoachClear(fieldW, fieldH, safe), fieldH);
            if (spot == "ad.hand")
                return GiftHandSeat(fieldW, fieldH, safe);
            if (spot == "album.coach")
                return AlbumCoachSeat(fieldW, fieldH, safe, floor);
            if (spot == "restart.ask")
                return RestartAskSeat(fieldW, fieldH, safe, floor, bot);
            if (GardenTip(spot) || string.IsNullOrEmpty(spot))
                return TipPill.PlaceGarden(fieldW, fieldH, bot, safe);
            if (HomePageTip(spot))
            {
                var plate = floor;
                if (IpadHomeField(fieldW, fieldH) && IpadHomeTip(spot))
                    plate.height = spot == "daily.claim"
                        ? HomeMidGapHeight(fieldW, fieldH, safe)
                        : HomeTipHeight(fieldW, fieldH, safe);
                var seat = HomePageSeat(fieldW, fieldH, safe, plate, spot != "daily.claim");
                if (spot == "daily.claim")
                    return IpadDailyClaimPlate(fieldW, fieldH, seat, floor, bot);
                return seat;
            }
            return PageSeat(fieldW, fieldH, safe, floor, bot);
        }

        public static bool HomePageTip(string spot)
        {
            return spot == "home.intro" || spot == "home.daily" || spot == "home.poker"
                || spot == "home.anchored" || spot == "adopt.greet" || spot == "daily.claim";
        }

        // Home and adopt plates on the iPad play field. Phones, and every other
        // iPad tip, keep the standard class.
        public static bool IpadHomeTip(string spot)
        {
            return spot == "home.intro" || spot == "home.daily" || spot == "home.poker"
                || spot == "home.anchored" || spot == "adopt.greet" || spot == "daily.claim";
        }

        // One full-width 3-row band on most phone tips. Brandon, 2026-11-29:
        // garden tips may cover the hive, and the poker-table and album bands may
        // cover the LEVEL words. They stay off the cards, the bet row, Upgrade,
        // the logo, the rails, No Ads, the coins, and Goldie, and off the birds
        // and branches.
        // Brandon 2026-12-05 (TF125): home tips no longer use that LEVEL-words
        // exception. They sit in the bottom band, below the LEVEL 2 / Easy labels,
        // so they never partly cover the play disc.
        static Rect PhoneTipBand(float fieldW, float fieldH, Rect safe, string spot)
        {
            float bot = TipPill.SafeBottom(fieldH, safe);
            var band = TipPill.PhoneBand(fieldW, fieldH, bot);
            float floor = fieldH - bot - 4f;
            float y = floor - band.height;
            if (spot == "poker.hold")
                return TipPill.Snap(PokerHoldSeat(fieldW, fieldH, safe, band));
            if (spot == "poker.table" || spot == "poker.back")
                y = PhonePokerBandY(fieldW, fieldH, safe, band.height, floor);
            else if (spot == "album.coach")
                y = PhoneAlbumBandY(fieldW, fieldH, safe, band.height, floor);
            else if (spot == "daily.claim")
                return TipPill.Snap(PhoneDailyClaimPlate(fieldW, fieldH, safe, band, floor));
            else if (HomePageTip(spot))
                return TipPill.Snap(PhoneHomeFloorPlate(fieldW, fieldH, safe, band, floor, spot));
            else
                y = PhoneGardenBandY(fieldW, fieldH, safe, band.height, floor);
            if (y < 4f) y = 4f;
            if (y + band.height > floor) y = Mathf.Max(4f, floor - band.height);
            return TipPill.Snap(new Rect(band.x, y, band.width, band.height));
        }

        // b125 (Brandon, build 124 live iPhone: "the bird does not perch"): the 3-row band at the
        // DEAL-square seat covered Goldie's perched body and nameplate on every phone (1206x2622:
        // plate top 1587, her body bottom 1674), so she circled through the poker home lesson.
        // "You earned coins! / Tap poker to bet them." is two authored rows at the class cap, so
        // this plate is the 2-row class height, trimmed from the top. Its bottom stays where the
        // band ends (4 px above the DEAL square) and the face stays at the class cap.
        public static Rect PhoneHomePokerPlate(Rect band, float y, float fieldH)
        {
            float cls = TipPill.Height(fieldH);
            if (cls >= band.height) return new Rect(band.x, y, band.width, band.height);
            return new Rect(band.x, y + band.height - cls, band.width, cls);
        }

        // Low, under the gift wood, over the hive. The hive may show through.
        // Birds and branches stay above the band.
        static float PhoneGardenBandY(float fieldW, float fieldH, Rect safe, float height, float floor)
        {
            var art = new Rect[CornerAnchor.GardenArtMax];
            int n = CornerAnchor.CopyGardenArt(fieldW, fieldH, safe, art, true);
            CornerAnchor.AdRowBand(fieldW, fieldH, out var bl, out var br, out _, out _, out _, out _);
            CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out var restart, out var hive);
            float wood = 0f;
            for (int i = 0; i < n; i++)
            {
                if (art[i].width < 2f) continue;
                if (NearSame(art[i], hive) || NearSame(art[i], restart)) continue;
                if (art[i].yMin < fieldH * 0.15f) continue;
                if (art[i].yMax > wood) wood = art[i].yMax;
            }
            if (bl.yMax > wood) wood = bl.yMax;
            if (br.yMax > wood) wood = br.yMax;
            float y = floor - height;
            if (y < wood + 4f) y = wood + 4f;
            return y;
        }

        static bool NearSame(Rect a, Rect b)
        {
            return b.width > 2f && Mathf.Abs(a.x - b.x) < 2f && Mathf.Abs(a.y - b.y) < 2f
                && Mathf.Abs(a.width - b.width) < 2f && Mathf.Abs(a.height - b.height) < 2f;
        }

        // Brandon 2026-12-05 (TF125): home tips sit in the bottom band, never
        // covering the LEVEL words or the difficulty labels. This supersedes the
        // 2026-11-29 exception (d5d6ee30) that seated the 3-row band over those
        // words and then pushed Goldie under the plate (AdoptBirdCenter).
        // The plate is the 2-row class height, trimmed from the top, with its
        // bottom on the floor (4 px above the safe inset). When the gap under
        // the words is shorter than the class height, the plate shrinks to that
        // gap so the words stay clear. The lower rim of the cake may pass
        // behind the plate. Goldie stays on her right-hand perch.
        public static int HomeFloorPlateHeight(float fieldW, float fieldH, Rect safe)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try { return HomeFloorPlateHeight(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k)) * k; }
                finally { TipPill.Evaluating = was; }
            }
            int klass = TipPill.Height(fieldH);
            // iPad: keep the mid-gap plate height (and its cap) so two rows of
            // home copy still fit. The plate itself sits on the floor.
            if (IpadHomeField(fieldW, fieldH))
            {
                int mid = HomeMidGapHeight(fieldW, fieldH, safe);
                if (klass > mid) klass = mid;
            }
            float room = HomeFloorRoom(fieldW, fieldH, safe, out _);
            int h = Mathf.FloorToInt(room + 0.001f);
            if (h > klass) h = klass;
            if (h < 48)
                h = room >= 48f ? 48 : Mathf.Max(8, h);
            return h;
        }

        // Vertical room from just under the LEVEL words (and any keep-out that
        // reaches the floor) down to 4 px above the safe inset.
        public static float HomeFloorRoom(float fieldW, float fieldH, Rect safe, out float floor)
        {
            float botSafe = TipPill.SafeBottom(fieldH, safe);
            floor = fieldH - botSafe - 4f;
            float keep = 4f;
            var words = LevelWordRect(fieldW, fieldH, safe);
            if (words.width > 2f) keep = Mathf.Max(keep, words.yMax + 4f);
            var goldie = HomeGoldieRect(fieldW, fieldH, safe);
            if (goldie.width > 2f) keep = Mathf.Max(keep, goldie.yMax + 4f);
            var logo = HomeLogoRect(fieldW, fieldH, safe);
            if (logo.width > 2f) keep = Mathf.Max(keep, logo.yMax + 4f);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            if (coins.width > 2f) keep = Mathf.Max(keep, coins.yMax + 4f);
            for (int slot = 0; slot < 3; slot++)
            {
                var left = SettledRailIcon(fieldW, fieldH, safe, false, slot);
                var right = SettledRailIcon(fieldW, fieldH, safe, true, slot);
                if (left.width > 2f) keep = Mathf.Max(keep, left.yMax + 4f);
                if (right.width > 2f) keep = Mathf.Max(keep, right.yMax + 4f);
            }
            var vip = SettledRailIcon(fieldW, fieldH, safe, false, 1);
            var ribbon = SplashNoAdsRibbon(vip);
            if (ribbon.width > 2f) keep = Mathf.Max(keep, ribbon.yMax + 4f);
            if (keep > floor) keep = floor;
            return floor - keep;
        }

        static Rect PhoneHomeFloorPlate(float fieldW, float fieldH, Rect safe, Rect band, float floor, string spot)
        {
            float keep = 4f;
            var words = LevelWordRect(fieldW, fieldH, safe);
            if (words.width > 2f) keep = Mathf.Max(keep, words.yMax + 4f);
            var goldie = HomeGoldieRect(fieldW, fieldH, safe);
            if (goldie.width > 2f) keep = Mathf.Max(keep, goldie.yMax + 4f);
            var logo = HomeLogoRect(fieldW, fieldH, safe);
            if (logo.width > 2f) keep = Mathf.Max(keep, logo.yMax + 4f);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            if (coins.width > 2f) keep = Mathf.Max(keep, coins.yMax + 4f);
            for (int slot = 0; slot < 3; slot++)
            {
                var left = SettledRailIcon(fieldW, fieldH, safe, false, slot);
                var right = SettledRailIcon(fieldW, fieldH, safe, true, slot);
                if (left.width > 2f) keep = Mathf.Max(keep, left.yMax + 4f);
                if (right.width > 2f) keep = Mathf.Max(keep, right.yMax + 4f);
            }
            var vip = SettledRailIcon(fieldW, fieldH, safe, false, 1);
            var ribbon = SplashNoAdsRibbon(vip);
            if (ribbon.width > 2f) keep = Mathf.Max(keep, ribbon.yMax + 4f);
            // home.poker is a home-screen tip ("Tap poker to bet them."). DEAL is
            // a poker-page control and must not shrink or lift this floor plate.
            int h = HomeFloorPlateHeight(fieldW, fieldH, safe);
            float avail = floor - keep;
            if (avail >= 8f && h > avail) h = Mathf.Max(8, Mathf.FloorToInt(avail + 0.001f));
            float y = floor - h;
            if (y < keep) y = keep;
            if (y + h > floor)
            {
                y = floor - h;
                if (y < 4f) y = 4f;
            }
            return new Rect(band.x, y, band.width, h);
        }

        // Goldie to the hive. Used only as the Daily-claim fallback seat.
        // Logo, rails, No Ads, coins, and Goldie stay above the band.
        static float PhoneHomeBandY(float fieldW, float fieldH, Rect safe, float height, float floor)
        {
            var goldie = HomeGoldieRect(fieldW, fieldH, safe);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            var logo = HomeLogoRect(fieldW, fieldH, safe);
            float above = goldie.yMax;
            if (coins.yMax > above) above = coins.yMax;
            if (logo.yMax > above) above = logo.yMax;
            for (int slot = 0; slot < 3; slot++)
            {
                var left = SettledRailIcon(fieldW, fieldH, safe, false, slot);
                var right = SettledRailIcon(fieldW, fieldH, safe, true, slot);
                if (left.yMax > above) above = left.yMax;
                if (right.yMax > above) above = right.yMax;
            }
            var vip = SettledRailIcon(fieldW, fieldH, safe, false, 1);
            var ribbon = SplashNoAdsRibbon(vip);
            if (ribbon.yMax > above) above = ribbon.yMax;
            CornerAnchor.Garden(fieldW, fieldH, safe, out _, out _, out _, out _, out var hive);
            float y = hive.yMin - 4f - height;
            if (y < above + 4f) y = above + 4f;
            if (y + height > floor) y = floor - height;
            return y;
        }

        // b125 (Inspector round 2): "Tap to claim!" rode the home band (Goldie to the hive),
        // which on every phone is where the Daily card's Claim flower sits, so the plate
        // covered Claim. The full band seats under the flower when the glass has room, else
        // above the card. On a glass too short for either (360, and 1206 inside the safe
        // area) the one-line plate drops to the 2-row class height, trimmed from the top like
        // the poker home plate, and seats as low as the glass allows without rising over the
        // flower's Claim word (the upper two thirds of its face). A glass too short for all
        // of that keeps the old seat.
        public const float ClaimWordShare = 0.68f;
        static Rect MapToField(Rect r, float sx, float sy) => new Rect(r.x * sx, r.y * sy, r.width * sx, r.height * sy);

        static Rect PhoneDailyClaimPlate(float fieldW, float fieldH, Rect safe, Rect band, float floor)
        {
            float height = band.height;
            float y0 = PhoneHomeBandY(fieldW, fieldH, safe, height, floor);
            if (y0 < 4f) y0 = 4f;
            if (y0 + height > floor) y0 = Mathf.Max(4f, floor - height);
            var old = new Rect(band.x, y0, band.width, height);
            // The Daily card lays out on the live screen in pixels. A native screen evaluates
            // this band in points (TipFrame), so the card is mapped onto the field being laid
            // out (1/3 on 1206x2622, 1 on a point screen). The same field always gets the same
            // plate, so the native plate stays the 3x copy of the point plate.
            DailyLayout(DeviceFit.Ui(), out var card, out var flower, out _, out _);
            if (PhoneArea.W < 2f || PhoneArea.H < 2f) return old;
            card = MapToField(card, fieldW / PhoneArea.W, fieldH / PhoneArea.H);
            flower = MapToField(flower, fieldW / PhoneArea.W, fieldH / PhoneArea.H);
            if (flower.width < 2f) return old;
            float below = flower.yMax + 4f;
            if (below + height <= floor) return new Rect(band.x, below, band.width, height);
            float top = 4f;
            if (safe.width >= 2f && safe.height >= 2f) top = Mathf.Max(top, fieldH - safe.yMax + 4f);
            float above = card.y - 4f - height;
            if (above >= top) return new Rect(band.x, above, band.width, height);
            float cls = Mathf.Min(height, TipPill.Height(fieldH));
            float word = flower.y + flower.height * ClaimWordShare + 2f;
            if (word + cls <= floor)
                return new Rect(band.x, Mathf.Max(word, Mathf.Min(below, floor - cls)), band.width, cls);
            return old;
        }

        // b125 (Inspector round 3 on e3d0d1ab): on 820 "Tap to claim!" kept the home seat, which
        // is over the Daily wheel's top wedge ($100) and its pointer. Like the phones, the plate
        // now sits in the floor band, below the wheel and the Claim word. It keeps the home
        // plate's height (and so its face). A glass too short for that keeps the home seat.
        static Rect IpadDailyClaimPlate(float fieldW, float fieldH, Rect seat, Rect floor, float bot)
        {
            DailyLayout(DeviceFit.Ui(), out var card, out var flower, out _, out _);
            if (PhoneArea.W < 2f || PhoneArea.H < 2f) return seat;
            card = MapToField(card, fieldW / PhoneArea.W, fieldH / PhoneArea.H);
            flower = MapToField(flower, fieldW / PhoneArea.W, fieldH / PhoneArea.H);
            float under = Mathf.Max(card.yMax, flower.yMax) + 4f;
            if (card.width < 2f) return seat;
            float limit = floor.height > 2f ? floor.yMax : fieldH - bot - 4f;
            float height = seat.height;
            float x = floor.width > 8f ? floor.x : seat.x;
            float width = floor.width > 8f ? floor.width : seat.width;
            if (under + height <= limit) return new Rect(x, limit - height, width, height);
            // The 820 Claim flower runs nearly to the floor. Like the short phones, the plate
            // may sit over the flower's lower petals, never over its Claim word.
            float word = flower.width > 2f ? flower.y + flower.height * ClaimWordShare + 2f : under;
            if (word + height <= limit) return new Rect(x, limit - height, width, height);
            // Notched 820: the floor band's gap leaves a few points too few. The plate may go
            // down to 4 pt above the safe bottom, the phone band's floor.
            float low = fieldH - bot - 4f;
            if (low > limit && word + height <= low) return new Rect(x, low - height, width, height);
            return seat;
        }

        // Same home band, lifted so it ends above the DEAL square. That square is
        // the poker-page button, and the home.poker tip is checked against it.
        // LEVEL words may still show through. Cards, rails, and Goldie stay clear.
        static float PhoneHomePokerBandY(float fieldW, float fieldH, Rect safe, float height, float floor)
        {
            float y = PhoneHomeBandY(fieldW, fieldH, safe, height, floor);
            var deal = PokerDealRect(fieldW, fieldH, safe);
            if (deal.width > 2f && y + height > deal.yMin - 4f)
                y = deal.yMin - 4f - height;
            var cards = PokerHandRow(fieldW, fieldH, safe);
            if (cards.width > 2f && y < cards.yMax + 4f)
                y = cards.yMax + 4f;
            if (y + height > floor) y = floor - height;
            return y;
        }

        // Cards to DEAL. The LEVEL words sit between them and may show through.
        static float PhonePokerBandY(float fieldW, float fieldH, Rect safe, float height, float floor)
        {
            var cards = PokerHandRow(fieldW, fieldH, safe);
            var deal = PokerDealRect(fieldW, fieldH, safe);
            float btn = PokerButtonTop(fieldW, fieldH, safe);
            float under = deal.yMin < btn ? deal.yMin : btn;
            float y = under - 4f - height;
            if (y < cards.yMax + 4f) y = cards.yMax + 4f;
            if (y + height > floor) y = floor - height;
            return y;
        }

        // Above Upgrade. The LEVEL words and the inspect card may show through.
        static float PhoneAlbumBandY(float fieldW, float fieldH, Rect safe, float height, float floor)
        {
            float ui = DeviceFit.Ui(fieldW, fieldH);
            float btnH = Mathf.Max(84f, 92f * Mathf.Min(ui, 1.35f));
            float btnTop = fieldH - Mathf.Max(0f, safe.yMin) - 36f * ui - btnH;
            float y = btnTop - 8f - height;
            if (y + height > floor) y = Mathf.Max(4f, floor - height);
            return y;
        }

        // The pillared 820 field (664 x 1180). A taller phone is wider than this
        // and keeps the standard class.
        public static bool IpadHomeField(float fieldW, float fieldH)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                fieldW /= k;
                fieldH /= k;
            }
            return fieldH >= 1100f && fieldH <= 1400f && fieldW > 0f && fieldW <= 720f;
        }

        // Old iPad mid-gap height (under the coins, above the cake / perch).
        // daily.claim still uses this seat. Other iPad home tips use the same
        // height on the floor so the cap and two-row fit stay.
        public static int HomeMidGapHeight(float fieldW, float fieldH, Rect safe)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try { return HomeMidGapHeight(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k)) * k; }
                finally { TipPill.Evaluating = was; }
            }
            int klass = TipPill.Height(fieldH);
            if (!IpadHomeField(fieldW, fieldH)) return klass;
            var logo = HomeLogoRect(fieldW, fieldH, safe);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            var level = SplashPress.LevelRect(fieldW, fieldH, safe);
            var perch = HomePerchRect(fieldW, fieldH, safe);
            float top = logo.yMax > coins.yMax ? logo.yMax : coins.yMax;
            float perchTop = perch.height > 2f ? perch.yMin : level.yMin;
            float room = perchTop - 4f - (top + 2f);
            float cake = level.yMin - 4f - (top + 2f);
            if (cake < room) room = cake;
            int h = Mathf.FloorToInt(room + 0.001f);
            if (h > klass) h = klass;
            if (h < 48) h = 48;
            return h;
        }

        // Tallest plate that sits under the coin row, above the perch and the
        // Level cake, at the full height of this class. 820 is 108, 820+safe is 76.
        // Brandon 2026-12-05: iPad home tips (except daily.claim) use this value
        // as the floor-plate height, not the mid-gap seat.
        public static int HomeTipHeight(float fieldW, float fieldH, Rect safe)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try { return HomeTipHeight(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k)) * k; }
                finally { TipPill.Evaluating = was; }
            }
            // Brandon 2026-12-05: the iPad home plate uses the same floor seat
            // as the phones, under the LEVEL words, not the mid gap above the cake.
            if (!IpadHomeField(fieldW, fieldH)) return TipPill.Height(fieldH);
            return HomeFloorPlateHeight(fieldW, fieldH, safe);
        }

        public static int HomeTipCap(float fieldH, int plateH) => TipPill.CapForHome(fieldH, plateH);

        // 20 px on every pill except the flush 820 home plate, which uses 14.
        // The notched home plate stays at 20. Widening that plate would close
        // the 4 px gap in front of the right rail.
        public static float TipTextPad(float fieldW, float fieldH, Rect safe, string spot)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1) return TipTextPad(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k), spot) * k;
            if (IpadHomeField(fieldW, fieldH) && IpadHomeTip(spot) && fieldH - safe.yMax <= 1f)
                return TipPill.HomeFlushTextPad;
            return TipPill.PhoneTextPad;
        }

        // FLOCK FIVE lockup. The face plus the letter extrusion.
        public static Rect HomeLogoRect(float w, float h, Rect safe)
        {
            float s = DeviceFit.Ui(w, h);
            float top = TopHudBox(h, safe, 0f);
            float bot = LogoBottom(h, safe, s);
            float width = w * 0.72f * 0.91f;
            return new Rect((w - width) * 0.5f, top, width, Mathf.Max(8f, bot - top));
        }

        // The coin icon sits on the old pig slot (Brandon, 2026-12-03: "The coin itself should be
        // where the piggy bank was"). The "$" amount runs to its left. Hive and poker stay put.
        public static Rect HomeCoinRowRect(float w, float h, Rect safe)
        {
            PlaceHomeCoins(w, h, safe, out var row, out _);
            return row;
        }

        // The glyphs DrawCoinCluster paints for "$1,000", plus the coin icon.
        public static Rect HomeCoinInk(float w, float h, Rect safe)
        {
            PlaceHomeCoins(w, h, safe, out _, out var ink);
            return ink;
        }

        // The coin sprite the flights and the tap use. Centered on the old pig slot.
        public static Rect HomeCoinIconRect(float w, float h, Rect safe)
        {
            float s = DeviceFit.Ui(w, h);
            var pig = SettledRailIcon(w, h, safe, true, 0);
            float icon = CoinBalanceIcon(w, s);
            return new Rect(pig.center.x - icon * 0.5f, pig.center.y - icon * 0.5f, icon, icon);
        }

        // Left edge for the amount. Inside the safe area, and clear of the Daily/VIP column when
        // the row runs level with it, so a large balance shrinks instead of sliding under them.
        public static float HomeCoinTextLeft(float w, float h, Rect safe)
        {
            float s = DeviceFit.Ui(w, h);
            float left = Mathf.Max(16f, safe.width > 1f ? safe.xMin + 16f : 16f);
            var icon = HomeCoinIconRect(w, h, safe);
            var col = HomeRailColumn(w, h, safe, false);
            if (col.width > 2f && col.yMin < icon.yMax && col.yMax > icon.yMin)
                left = Mathf.Max(left, col.xMax + 8f * s);
            return left;
        }

        // Where the painted "$amount" lands for a given balance: ends `gap` left of the coin, and
        // shrinks (never below 14 px) until it clears HomeCoinTextLeft. Tests use it for $1,234,567.
        public static Rect HomeCoinAmountRect(float w, float h, Rect safe, string text, out int px)
        {
            float s = DeviceFit.Ui(w, h);
            var iconR = HomeCoinIconRect(w, h, safe);
            px = Mathf.Max(14, Mathf.RoundToInt(iconR.width * 0.95f));
            float air = CoinAmountAir(s);
            float maxW = Mathf.Max(36f, iconR.xMin - air - HomeCoinTextLeft(w, h, safe));
            while (px > 14 && CoinAmountInkWidth(text, px) > maxW) px--;
            float tw = CoinAmountInkWidth(text, px);
            return new Rect(iconR.xMin - air - tw, iconR.center.y - px * 0.5f, tw, px);
        }

        // Clear air between the painted balance (outline included) and the coin.
        // Brandon, 2026-12-03: "the balance is riding on top of it". The old 8*s gap was
        // measured to the label rect, and the +4 rect plus the 2 px white and ~12% black
        // outline ate all of it (about 0 px at 360).
        public static float CoinAmountAir(float s) => 6f * s;

        // The outline StampOutlined adds on each side of the balance glyphs:
        // 2 px white plus the black ring DrawCoinCluster passes (12% of the font, at least 2).
        public static int CoinAmountRimPx(int fontPx) => 2 + Mathf.Max(2, Mathf.RoundToInt(fontPx * 0.12f));

        // Glyphs plus the outline on both sides: the ink the balance actually paints.
        public static float CoinAmountInkWidth(string text, int px) => TipPill.TextWidth(text, px) + CoinAmountRimPx(px) * 2f;

        static void PlaceHomeCoins(float w, float h, Rect safe, out Rect row, out Rect ink)
        {
            float s = DeviceFit.Ui(w, h);
            var iconR = HomeCoinIconRect(w, h, safe);
            float icon = iconR.width;
            float gap = CoinAmountAir(s);
            int px = Mathf.Max(14, Mathf.RoundToInt(icon * 0.95f));
            float textW = CoinAmountInkWidth("$1,000", px);
            float height = icon > px ? icon : px;
            float x0 = iconR.xMin - gap - textW;
            float limit = HomeCoinTextLeft(w, h, safe);
            if (x0 < limit) x0 = limit;
            ink = new Rect(x0, iconR.center.y - height * 0.5f, iconR.xMax - x0, height);
            row = ink;
        }

        // Right-edge twig and the hummingbird that flies just above it.
        public static Rect HomePerchRect(float w, float h, Rect safe)
        {
            float s = DeviceFit.Ui(w, h);
            var level = SplashPress.LevelRect(w, h, safe);
            float icon = HomeAvatarBirdPx(h);
            float twigH = Mathf.Max(28f, icon * 0.42f);
            float twigW = Mathf.Min(w * 0.46f, Mathf.Max(icon * 2.2f, 120f));
            float fly = icon * 0.95f;
            float y = level.yMin - twigH - 10f * s;
            float x = w - Mathf.Max(8f, (safe.width > 1f ? w - safe.xMax : 0f) + 6f) - twigW;
            return new Rect(x - fly, y - icon * 0.4f, twigW + fly, twigH + icon * 0.85f);
        }

        // Goldie's nameplate under the home bird. Tests and the 820 plate share it.
        public static Rect HomeGoldieRect(float w, float h, Rect safe)
        {
            var perch = HomePerchRect(w, h, safe);
            float s = DeviceFit.Ui(w, h);
            float icon = HomeAvatarBirdPx(h);
            float tagH = Mathf.Max(22f, 28f * s);
            float tagW = Mathf.Min(perch.width * 0.46f, 120f * s);
            float x = perch.xMax - tagW - 8f * s;
            // Under the feet. The home pill already ends 4 px above the perch.
            float y = perch.yMin + icon * 0.55f;
            return new Rect(x, y, tagW, tagH);
        }

        // Nameplate under the home bird at the high hover, swept through the
        // hop, the glide, and the landing rise, then padded 4 px. The still
        // perch box sits on the twig and misses the frames where "Goldie"
        // rides up into the flush 820 pill (about y 262–290).
        public static Rect HomeGoldieAnimatedUnion(float w, float h, Rect safe)
        {
            float s = DeviceFit.Ui(w, h);
            float icon = HomeAvatarBirdPx(h);
            float half = icon * 0.5f;
            float title = TopHudBox(h, safe, 0f) + (56f * 2f + 4f) * s;
            float birdTop = title + half + 8f * s;
            float plateH = 28f * s * 0.65f;
            float plateW = Mathf.Max(54f * s * 0.65f, icon * 0.92f * 0.65f);
            // AvatarPlateRect hangs the tag under the quad. The opaque body
            // ends higher, which is the plate the stills show near y 262.
            float hung = birdTop + half + s;
            float up = Mathf.Max(icon * 0.16f, Mathf.Max(22f * s, 10f * s)) + icon * 0.35f;
            float down = icon * 0.02f;
            float y0 = hung - up;
            float y1 = hung + plateH + down;
            var tag = HomeGoldieRect(w, h, safe);
            float x = tag.width > 2f ? tag.x : w - plateW - 8f * s;
            float width = tag.width > 2f ? Mathf.Max(tag.width, plateW) : plateW;
            const float pad = 4f;
            return new Rect(x - pad, y0 - pad, width + pad * 2f, (y1 - y0) + pad * 2f);
        }

        // LEVEL words on the play disc. The lower rim of the cake is not this rect.
        public static Rect LevelWordRect(float w, float h, Rect safe)
        {
            var rest = SplashPress.LevelRect(w, h, safe);
            var disc = PushButton.FlowerCap(rest);
            float stackH = disc.height * 0.56f;
            float stackY = disc.y + (disc.height - stackH) * 0.68f;
            float aloneH = disc.height * 0.55f;
            float aloneY = disc.y + (disc.height - aloneH) * 0.5f + disc.height * 0.018f;
            float top = aloneY < stackY ? aloneY : stackY;
            float bot = top + Mathf.Max(stackH, aloneH);
            if (bot > disc.yMax) bot = disc.yMax;
            return new Rect(disc.x, top, disc.width, Mathf.Max(8f, bot - top));
        }

        // The five poker cards. Same row DrawPokerPage seats.
        public static Rect PokerHandRow(float w, float h, Rect safe)
        {
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, w, h);
            float s = DeviceFit.Ui(w, h);
            var chrome = LayoutPokerChrome(w, h, safe, s);
            float gap = 2f * s;
            float side = 12f * s;
            float spanX = 0f;
            float spanW = w;
            if (safe.width > 8f)
            {
                float left = Mathf.Max(0f, safe.xMin);
                float right = Mathf.Max(0f, w - safe.xMax);
                if (Mathf.Abs(left - right) <= 1f)
                {
                    spanX = left;
                    spanW = Mathf.Max(8f, w - left - right);
                }
            }
            float maxRow = Mathf.Max(8f, spanW - side * 2f);
            float cardW = Mathf.Min(w * 0.205f, 138f * s);
            int n = 5;
            cardW = Mathf.Min(cardW, (maxRow - (n - 1) * gap) / n);
            float cardH = cardW * 1.42f;
            float rowW = n * cardW + (n - 1) * gap;
            float rowX = spanX + (spanW - rowW) * 0.5f;
            float btnY = PokerButtonTop(w, h, safe);
            float rowY = chrome.Below + Mathf.Max(0f, btnY - chrome.Below - cardH) * 0.5f - h * 0.05f;
            float maxY = btnY - cardH - 8f * s;
            if (rowY > maxY && maxY >= chrome.Below) rowY = maxY;
            if (rowY < chrome.Below) rowY = chrome.Below;
            return new Rect(rowX, rowY, rowW, cardH);
        }

        // One side rail column: hive/poker on the right (the coin sits in the
        // old pig slot above them), daily/VIP on the left.
        public static Rect HomeRailColumn(float w, float h, Rect safe, bool right)
        {
            int first = right ? 1 : 0;
            int last = right ? 2 : 1;
            var a = SettledRailIcon(w, h, safe, right, first);
            var b = SettledRailIcon(w, h, safe, right, last);
            float x0 = a.x < b.x ? a.x : b.x;
            float y0 = a.y < b.y ? a.y : b.y;
            float x1 = a.xMax > b.xMax ? a.xMax : b.xMax;
            float y1 = a.yMax > b.yMax ? a.yMax : b.yMax;
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        // Top of the open home gap, under the coins and above the perch.
        // `above` is false when that preferred seat does not fit and y was dropped.
        static float HomeOpenY(float fieldW, float fieldH, Rect safe, float height, out bool above)
        {
            var logo = HomeLogoRect(fieldW, fieldH, safe);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            var level = SplashPress.LevelRect(fieldW, fieldH, safe);
            var perch = HomePerchRect(fieldW, fieldH, safe);
            float top = logo.yMax > coins.yMax ? logo.yMax : coins.yMax;
            float perchTop = perch.height > 2f ? perch.yMin : level.yMin;
            float y = perchTop - 4f - height;
            above = y >= top + 2f && y + height <= level.yMin - 4f;
            if (!above)
                y = Mathf.Max(top + 2f, level.yMin - 4f - height);
            return y;
        }

        // Full class height in the open gap under the coins, above the Level cake,
        // between the rails. A perch that sticks into that gap narrows the plate.
        // It is never squashed: a short band picks this gap instead of shrinking.
        static Rect HomePageSeat(float fieldW, float fieldH, Rect safe, Rect floor, bool floorSeat = true)
        {
            var left = HomeRailColumn(fieldW, fieldH, safe, false);
            var right = HomeRailColumn(fieldW, fieldH, safe, true);
            float x0 = left.width > 2f ? left.xMax + 4f : floor.x;
            float x1 = right.width > 2f ? right.xMin - 4f : floor.xMax;
            if (!floorSeat)
            {
                // daily.claim keeps the mid-gap seat so IpadDailyClaimPlate
                // still starts from the pre-TF125 home gap.
                var perch = HomePerchRect(fieldW, fieldH, safe);
                HomeOpenY(fieldW, fieldH, safe, floor.height, out bool above);
                if (!above && perch.width > 2f)
                    x1 = Mathf.Min(x1, perch.xMin - 4f);
            }
            // Floor seat (Brandon 2026-12-05): below the LEVEL words. A mid-gap
            // perch no longer cuts the right edge.
            if (x1 - x0 < 48f)
            {
                x0 = left.width > 2f ? left.xMax + 4f : floor.x;
                x1 = right.width > 2f ? right.xMin - 4f : floor.xMax;
            }
            // Notched 820 only for the mid-gap daily.claim seat, where the Daily
            // hand sits beside the plate. A floor plate is below that hand.
            if (!floorSeat && fieldH - safe.yMax > 1f)
            {
                var daily = SettledRailIcon(fieldW, fieldH, safe, false, 0);
                if (daily.width > 2f)
                {
                    var logo = HomeLogoRect(fieldW, fieldH, safe);
                    var ink = HomeCoinInk(fieldW, fieldH, safe);
                    var pose = CoachTapSide(daily, logo, fieldW, fieldH, safe, default, default, default, ink);
                    float dh = GloveDh(DeviceFit.Ui(fieldW, fieldH));
                    float hand = 0f;
                    for (int dip = 0; dip <= 1; dip++)
                    {
                        var box = GlovePaintedBox(pose.End, pose.Angle, dh, dip, pose.Mirror);
                        if (box.xMax > hand) hand = box.xMax;
                    }
                    float edge = hand + 4f;
                    // A raw .4 rounds back onto the hand. The next half pixel
                    // stays past it, and the text box stays about 266.
                    if (Mathf.Round(edge) < edge)
                        edge = Mathf.Ceil(edge * 2f) * 0.5f;
                    if (edge > x0 && x1 - edge >= 80f)
                        x0 = edge;
                }
            }
            float y;
            float h = floor.height;
            if (floorSeat)
            {
                float botSafe = TipPill.SafeBottom(fieldH, safe);
                float floorY = fieldH - botSafe - 4f;
                float keep = 4f;
                var words = LevelWordRect(fieldW, fieldH, safe);
                if (words.width > 2f) keep = Mathf.Max(keep, words.yMax + 4f);
                var goldie = HomeGoldieRect(fieldW, fieldH, safe);
                if (goldie.width > 2f) keep = Mathf.Max(keep, goldie.yMax + 4f);
                h = HomeFloorPlateHeight(fieldW, fieldH, safe);
                float avail = floorY - keep;
                if (avail >= 8f && h > avail) h = Mathf.Max(8f, Mathf.Floor(avail + 0.001f));
                y = floorY - h;
                if (y < keep) y = keep;
            }
            else
                y = HomeOpenY(fieldW, fieldH, safe, h, out _);
            var seat = new Rect(x0, y, Mathf.Max(8f, x1 - x0), h);
            // Safety: if a hover nameplate still overlaps, try the usual shift.
            if (fieldH - safe.yMax <= 1f)
                seat = ClearHomeName(seat, fieldW, fieldH, safe);
            return seat;
        }

        static Rect ClearHomeName(Rect seat, float fieldW, float fieldH, Rect safe)
        {
            var tag = HomeGoldieAnimatedUnion(fieldW, fieldH, safe);
            if (tag.width < 2f) return seat;
            float gap = tag.yMin - seat.yMax;
            if (gap >= 4f || seat.yMin >= tag.yMax) return seat;
            if (seat.xMax <= tag.xMin - 4f || seat.xMin >= tag.xMax + 4f) return seat;
            var words = LevelWordRect(fieldW, fieldH, safe);
            var coins = HomeCoinRowRect(fieldW, fieldH, safe);
            var cake = SplashPress.LevelRect(fieldW, fieldH, safe);
            // The union already includes its 4 px pad. Sit under it, above the cake.
            // The coarse perch box fills this air; the nameplate is the keep-out.
            // Ceil so a later pixel snap cannot step back onto the union.
            float down = Mathf.Ceil(tag.yMax);
            var lower = new Rect(seat.x, down, seat.width, seat.height);
            bool downOk = lower.yMax <= fieldH - 4f
                && (words.width < 2f || lower.yMax <= words.yMin - 4f)
                && (coins.height < 2f || lower.yMin >= coins.yMax + 4f)
                && (cake.width < 2f || lower.yMax <= cake.yMin - 4f);
            if (downOk) return lower;
            float up = tag.yMin - 4f - seat.height;
            var higher = new Rect(seat.x, up, seat.width, seat.height);
            bool upOk = higher.y >= 4f
                && (coins.height < 2f || higher.yMin >= coins.yMax + 4f)
                && (words.width < 2f || !higher.Overlaps(words));
            if (upOk) return higher;
            return seat;
        }

        // Bee, badger, and the popup coaches: under the top HUD on their own page.
        static Rect PageSeat(float fieldW, float fieldH, Rect safe, Rect floor, float safeBottom)
        {
            float y = TopHudBox(fieldH, safe, 0f) + 16f;
            return TipPill.AtAnchor(floor, new Rect(floor.x, y, floor.width, 4f), fieldH, safeBottom);
        }

        // 8 px under the inspect card, class height. The put-back hint that used
        // to fill this slot is hidden while the Upgrade coach is up.
        static Rect AlbumCoachSeat(float fieldW, float fieldH, Rect safe, Rect floor)
        {
            float s = DeviceFit.Ui(fieldW, fieldH);
            float inset = Mathf.Max(34f, safe.yMin);
            var card = SeatedInspectCard(fieldW, fieldH, inset, s);
            float y = card.yMax + 8f;
            float limit = fieldH - Mathf.Max(8f, safe.yMin) - floor.height;
            if (y > limit) y = Mathf.Max(8f, limit);
            return new Rect(floor.x, y, floor.width, floor.height);
        }

        // Question band inside the restart confirm card, above Yes / No.
        static Rect RestartAskSeat(float fieldW, float fieldH, Rect safe, Rect floor, float safeBottom)
        {
            float s = DeviceFit.Ui(fieldW, fieldH);
            if (safe.width < 2f || safe.height < 2f)
                safe = new Rect(0f, 0f, fieldW, fieldH);
            float insetL = Mathf.Max(12f * s, safe.xMin + 8f);
            float insetR = Mathf.Max(12f * s, fieldW - safe.xMax + 8f);
            float span = fieldW - insetL - insetR;
            if (span < 8f) span = 8f;
            float cardW = Mathf.Min(span, Mathf.Min(fieldW * 0.88f, 600f * s));
            float cardH = Mathf.Max(220f * s, cardW * 0.46f);
            float hud = TopHudBox(fieldH, safe, 0f) + 4f * s;
            float bot = fieldH - Mathf.Max(8f, safe.yMin + 4f);
            float room = bot - hud - cardH;
            float y = hud + (room > 0f ? room * 0.42f : 0f);
            return TipPill.AtAnchor(floor, new Rect(insetL, y + 12f * s, cardW, 4f), fieldH, safeBottom);
        }

        // Inside the gift card, just above the Watch disc. Full class height.
        // The band above the disc is taller than the class pill, and it sits
        // under the feeder tray.
        static Rect GiftHandSeat(float fieldW, float fieldH, Rect safe)
        {
            GiftOfferBoxes(fieldW, fieldH, safe, out var card, out var watch, out var closeX);
            const float margin = 12f;
            float height = TipPill.Height(fieldH);
            float x = card.x + margin;
            float width = card.width - margin * 2f;
            if (width < 48f) width = Mathf.Max(8f, card.width);
            float y = watch.yMin - 8f - height;
            if (y < card.y + margin) y = card.y + margin;
            if (y + height > card.yMax - margin) y = card.yMax - margin - height;
            if (closeX.width > 2f && y < closeX.yMax && y + height > closeX.yMin
                && x + width > closeX.xMin - 8f)
                width = Mathf.Max(48f, closeX.xMin - 8f - x);
            return new Rect(x, y, width, height);
        }

        // b125 (Inspector round 3 on e3d0d1ab): "Crowns with crowns. / Bows with bows! Five a set."
        // is authored as two rows, but its second row is a little wider than the text box on
        // phones (311.8 of 292 at 360, 340 of 334 at 402), so it wrapped mid-phrase into three
        // rows at 360. A rule tip's text box may open toward the plate edge (never closer than
        // RuleTipMinPad points) so each authored row stays whole at the same size. Other tips,
        // and a row too wide even then, keep the standard box.
        public const float RuleTipMinPad = 8f;

        public static float RuleTipColumn(GUIStyle st, string text, Rect pill, float colW, int cap, int k)
        {
            if (st == null || string.IsNullOrEmpty(text) || !RuleTips.IsLine(text)) return colW;
            float wide = TipPill.WidestLine(st, text, cap) + 1f;
            if (wide <= colW) return colW;
            float most = pill.width - 2f * RuleTipMinPad * Mathf.Max(1, k);
            if (wide > most) return colW;
            return wide;
        }

        void DrawTipFamily(string text, float fade, string spot)
        {
            if (string.IsNullOrEmpty(text)) return;
            float fieldW = PhoneArea.W > 2f ? PhoneArea.W : 402f;
            float fieldH = PhoneArea.H > 2f ? PhoneArea.H : 874f;
            var safe = PhoneArea.Safe;
            var pill = PaintTipRect(fieldW, fieldH, safe, spot);
            pill = GrowTipPlate(pill, fieldW, fieldH, safe, spot, text);
            if (CaptionLayout.IsFireLine(text))
                pill = FireLessonPlate(fieldW, fieldH, safe);
            pill = LiftDrawnUnlockPokerPlate(pill, fieldW, fieldH, spot);
            if (!_tipTail)
            {
                _tipFrame = Time.frameCount;
                _tipLast = text;
                _tipLastFade = fade;
                _tipLastSpot = spot;
                _tipOut = 0f;
            }
            int cap = TipCap(fieldW, fieldH, safe, spot);
            // Radius from the point class, in field pixels (PointScale k).
            int ptK = TipPill.PointScale(fieldW, fieldH);
            float ptH = fieldH / ptK;
            float rad = (TipPill.PhoneField(fieldW, fieldH) ? TipPill.PhoneRadius(ptH) : TipPill.Radius(ptH)) * ptK;
            float limit = Mathf.Min(pill.width, pill.height) * 0.5f - 1f;
            if (rad > limit) rad = Mathf.Max(2f, limit);
            // The hold plate may span the screen over PAY TABLE and the trophy (iPhone); the
            // words keep the band's column.
            var plate = pill;
            bool flush = false;
            if (spot == "poker.hold")
                plate = PokerHoldCover(fieldW, fieldH, safe, pill, out flush);
            NoteTutorPlate(plate);
            _bannerLast = plate;
            _bannerLastFrame = Time.frameCount;
            BannerLast = plate + " fade " + fade + " px " + cap;
            float ink = TipPill.PlateAlpha;
            if (flush)
                DrawSolidRound(new Rect(plate.x - rad, plate.y, plate.width + rad * 2f, plate.height), rad, 0, ink * fade);
            else
                DrawSolidRound(plate, rad, 0, ink * fade);
            var st = CoachLineStyle();
            int keepSize = st.fontSize;
            bool keepWrap = st.wordWrap;
            var keepAlign = st.alignment;
            var keepStyle = st.fontStyle;
            // Kept so the snug measure stays on this paint path for the fit tests.
            var snug = CaptionLayout.MeasureSnug(st, text, cap, TipPill.TextPad(cap), TipPill.TextPad(cap));
            if (snug.Font < 0) cap = TipPill.Cap(ptH) * ptK;
            try
            {
                float pad = TipTextPad(fieldW, fieldH, safe, spot);
                float colW = spot == "poker.hold"
                    ? PokerHoldInner(fieldW, fieldH, safe, pill)
                    : TipPill.InnerWidth(pill, pad);
                if (spot != "poker.hold") colW = RuleTipColumn(st, text, pill, colW, cap, ptK);
                int drawPx = TipPill.PaintSize(st, text, colW, cap, out string shown);
                st.fontSize = drawPx;
                // Shown already broke on spaces. Leaving wrap on lets the
                // label split a word that the measure thought would fit.
                st.wordWrap = false;
                st.alignment = TextAnchor.MiddleCenter;
                st.fontStyle = FontStyle.Bold;
                if (spot == "poker.hold") shown = PokerHoldBreak(st, text, shown, drawPx, colW);
                int ring = TipPill.Outline(drawPx);
                // Hold text is left-padded to the plate's full width (the tip paints in front of
                // the trophy it may cross). Other tips stay centered.
                var words = spot == "poker.hold"
                    ? new Rect(pill.x + pad, pill.y, colW, pill.height)
                    : new Rect(pill.x + (pill.width - colW) * 0.5f, pill.y, colW, pill.height);
                if (DismissBird.Shows(shown) && CaptionLayout.IsFireLine(shown))
                {
                    // Fire plate: bird sits under the second line, centered. Lift the words
                    // if that seat would cover the caption. The plate height stays put.
                    words = DismissBird.LiftForUnderBird(words, plate, drawPx, shown);
                }
                else if (DismissBird.Shows(shown))
                {
                    // b126: keep every letter on the plate. Slide the words clear of the corner bird,
                    // and when that is not enough re-fit them one notch narrower (never clip a letter).
                    bool fit = false;
                    for (int attempt = 0; attempt < 4 && !fit; attempt++)
                    {
                        var slot = DismissBird.IconRect(plate, words, drawPx);
                        float inkW = 0f;
                        var shownLines = shown.Split('\n');
                        foreach (var ln in shownLines) inkW = Mathf.Max(inkW, st.CalcSize(new GUIContent(ln)).x);
                        if (DismissBird.Nudge(words, slot, plate, drawPx, inkW, shownLines.Length, out var nudged, out float deficit))
                        {
                            words = nudged;
                            fit = true;
                            break;
                        }
                        colW = Mathf.Max(48f, colW - (deficit * 2f + 4f));
                        drawPx = TipPill.PaintSize(st, text, colW, cap, out shown);
                        st.fontSize = drawPx;
                        ring = TipPill.Outline(drawPx);
                        words = new Rect(pill.x + (pill.width - colW) * 0.5f, pill.y, colW, pill.height);
                    }
                    if (!fit) words = DismissBird.FitText(words, DismissBird.IconRect(plate, words, drawPx), drawPx);
                }
                var prevC = GUI.color;
                GUI.color = Color.white;
                // Bird sits on the plate, then the words paint over it so the corner stays readable.
                DismissBird.DrawAt(shown, words, plate, drawPx, fade, PlayClock.Now);
                StampBannerText(words, shown, st, fade, true, ring, true);
                GUI.color = prevC;
                KeepCaptionOnTop(1, plate, words, shown, drawPx, fade, ring);
            }
            finally
            {
                st.fontSize = keepSize;
                st.wordWrap = keepWrap;
                st.alignment = keepAlign;
                st.fontStyle = keepStyle;
            }
        }

        // The plate that just left fades out instead of vanishing for one frame.
        // A tip painted this frame owns the seat, so the tail stays down.
        void DrawTipFadeOut()
        {
            if (_tipTail) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (_tipFrame == Time.frameCount) return;
            if (string.IsNullOrEmpty(_tipLast) || _tipLastFade < 0.04f) return;
            _tipOut += TipPill.FadeOut > 0f ? Time.unscaledDeltaTime / TipPill.FadeOut : 1f;
            if (_tipOut >= 1f)
            {
                _tipLast = null;
                return;
            }
            _tipTail = true;
            try { DrawTipFamily(_tipLast, _tipLastFade * (1f - _tipOut), _tipLastSpot); }
            finally { _tipTail = false; }
        }

        // b89: the glove paints after the caption. Full-width banners at a fixed
        // size (b85, b87 f4d5f1e) can reach the glove's body. Each caption records
        // its text paint here; DrawGloveAt stamps the words again over any glove
        // that touches the plate, the same frame.
        struct CaptionPaint
        {
            public int Frame;
            public int Kind; // 1 banner, 2 snug, 3 boxed
            public Rect Plate, Text;
            public string Shown;
            public int Px, Ring;
            public float Fade;
        }

        CaptionPaint _capTop;
        public static int TapCueFrame = -1;
        bool _capRepainting;
        public static int CaptionRepaints;
        public static int CaptionGloveHit = -1;

        void KeepCaptionOnTop(int kind, Rect plate, Rect text, string shown, int px, float fade, int ring)
        {
            if (_capRepainting) return;
            // b126: the one tap-to-continue cue. Drawn on top of the finished plate; the plate is never resized for it.
            if (TapCue.ForCaption(shown)) { TapCue.DrawAt(plate, px, fade, PlayClock.Now); TapCueFrame = Time.frameCount; }
            _capTop = new CaptionPaint { Frame = Time.frameCount, Kind = kind, Plate = plate, Text = text, Shown = shown, Px = px, Ring = ring, Fade = fade };
        }

        // Called after a glove draw with that glove's screen box.
        void RepaintCaptionOver(Rect gloveBox)
        {
            if (CaptionLayout.GloveOverCaptions) return; // b92: the glove stays on top, no word restamp
            if (_capRepainting || _capTop.Kind == 0 || _capTop.Frame != Time.frameCount) return;
            if (!CaptionLayout.GloveHitsCaption(gloveBox, _capTop.Plate)) return;
            CaptionGloveHit = Time.frameCount;
            if (Event.current != null && Event.current.type != EventType.Repaint) return;
            _capRepainting = true;
            var st = CoachLineStyle();
            int keepPx = st.fontSize; bool keepWrap = st.wordWrap;
            var prevC = GUI.color;
            try
            {
                // Words only. A second plate fill would darken the band where it
                // already sits; the glove may show through the plate, never the words.
                st.fontSize = _capTop.Px;
                st.wordWrap = _capTop.Kind == 1;
                StampBannerText(_capTop.Text, _capTop.Shown, st, _capTop.Fade, true, _capTop.Ring);
                CaptionRepaints++;
            }
            finally
            {
                GUI.color = prevC;
                st.fontSize = keepPx; st.wordWrap = keepWrap;
                _capRepainting = false;
            }
        }

        // Bee glyph in the left of an already-widened plate. The words stay put.
        static void DrawCaptionBee(Rect plate, float lineH, float fade)
        {
            var spr = SpriteCatalog.Bee;
            if (spr == null || spr.texture == null || fade < 0.02f) return;
            float icon = lineH * 0.85f;
            if (icon < 18f) icon = 18f;
            float x = plate.x + lineH * 0.28f;
            float y = plate.center.y - icon * 0.5f;
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(x, y, icon, icon), spr.texture, ScaleMode.ScaleToFit, true);
            GUI.color = prev;
        }

        // Glove poke plus each lifted bird, once per line placement. The scan below only
        // tests this list, so it does not walk the flock on every candidate row.
        void CoachFillBlocks(float s)
        {
            if (_blocks == null || _blocks.Length < 48) _blocks = new ScreenBox[48];
            _blockN = 0;
            float pad = 12f * s;
            if (_gloveVis)
            {
                AddGlove(_gloveShown, _gloveShownAng, s, pad, _gloveMirror);
                AddArcPose(0f, s, pad);
                AddArcPose(0.35f, s, pad);
                AddArcPose(0.55f, s, pad);
                AddArcPose(1f, s, pad);
            }
            if (_restVis)
            {
                AddGlove(_restShown, _restAng, s, pad, _restMirror);
                AddRestPose(0.06f, s, s, pad);
                AddRestPose(_restTravelHi, s, s, pad);
            }
            AddPestBlock(pad);
            AddComboBlock(pad);
            AddLiftedBirds(pad);
            AddGardenObstacles(pad);
            AddStampBlock(s, pad);
        }

        void AddStampBlock(float s, float pad)
        {
            if (!GardenStampLive() || _blocks == null || _blockN >= _blocks.Length) return;
            var stamp = GardenStampRect(s);
            _blocks[_blockN].X0 = stamp.xMin - pad;
            _blocks[_blockN].Y0 = stamp.yMin - pad;
            _blocks[_blockN].X1 = stamp.xMax + pad;
            _blocks[_blockN].Y1 = stamp.yMax + pad;
            _blockN++;
        }

        void AddRestPose(float t, float layoutS, float drawS, float pad)
        {
            if (_restAway.sqrMagnitude < 0.0001f) return;
            TapArc(_restTip, _restAim, _restAway, layoutS, t, out var pos, out float ang, _restMirror);
            bool restMirror = _restMirror;
            SeatGlove(ref pos, ref ang, _restAim, layoutS, ref restMirror, 0f);
            AddGlove(pos, ang, drawS, pad, _restMirror);
        }

        void AddArcPose(float t, float s, float pad)
        {
            if (_gloveAway.sqrMagnitude < 0.0001f) return;
            TapArc(_gloveTip, _cueAimGui, _gloveAway, s, t, out var pos, out float ang, _gloveMirror);
            bool arcMirror = _gloveMirror;
            SeatGlove(ref pos, ref ang, _cueAimGui, s, ref arcMirror, 0f);
            AddGlove(pos, ang, s, pad, _gloveMirror);
        }

        void AddGlove(Vector2 pivot, float ang, float s, float pad, bool mirror = false)
        {
            if (_blockN >= _blocks.Length) return;
            var tex = CoachGloveTex();
            if (tex == null) return;
            float dh = GloveDh(s);
            var rect = GloveRect(pivot, dh, mirror);
            if (!RotAabb(rect.x, rect.y, rect.width, rect.height, pivot, ang, pad, out var box)) return;
            _blocks[_blockN].X0 = box.xMin;
            _blocks[_blockN].Y0 = box.yMin;
            _blocks[_blockN].X1 = box.xMax;
            _blocks[_blockN].Y1 = box.yMax;
            _blockN++;
        }

        void AddGardenObstacles(float pad)
        {
            var cam = _garden.Cam;
            if (cam == null) return;
            var feeders = _garden.Feeders;
            if (feeders != null)
            {
                for (int i = 0; i < feeders.Length; i++)
                {
                    var f = feeders[i];
                    if (f == null) continue;
                    var sr = f.GetComponentInChildren<SpriteRenderer>();
                    if (sr != null && sr.enabled) AddBounds(cam, sr.bounds, pad);
                }
            }
            var branches = _garden.Branches;
            if (branches == null) return;
            for (int i = 0; i < branches.Length; i++)
            {
                var view = branches[i];
                if (view == null) continue;
                var sr = view.GetComponent<SpriteRenderer>();
                if (sr != null && sr.enabled) AddBounds(cam, sr.bounds, pad);
            }
        }

        void AddBounds(Camera cam, Bounds b, float pad)
        {
            if (_blockN >= _blocks.Length) return;
            if (!ProjectGui(cam, b, pad, out var box)) return;
            _blocks[_blockN].X0 = box.xMin;
            _blocks[_blockN].Y0 = box.yMin;
            _blocks[_blockN].X1 = box.xMax;
            _blocks[_blockN].Y1 = box.yMax;
            _blockN++;
        }

        // Sprite bounds in GUI space. Shared by the keepout list and the top-row test.
        static bool ProjectGui(Camera cam, Bounds b, float pad, out Rect box)
        {
            box = default;
            if (cam == null) return false;
            var a = cam.WorldToScreenPoint(new Vector3(b.min.x, b.max.y, 0f));
            var c = cam.WorldToScreenPoint(new Vector3(b.max.x, b.min.y, 0f));
            if (a.z < 0f && c.z < 0f) return false;
            float x0 = (a.x < c.x ? a.x : c.x) - pad;
            float x1 = (a.x > c.x ? a.x : c.x) + pad;
            float y0 = PhoneArea.H - (a.y > c.y ? a.y : c.y) - pad;
            float y1 = PhoneArea.H - (a.y < c.y ? a.y : c.y) + pad;
            box = new Rect(x0, y0, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
            return box.width > 1f && box.height > 1f;
        }

        void AddLiftedBirds(float pad)
        {
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null) return;
            for (int b = 0; b < branches.Length && _blockN < _blocks.Length; b++)
            {
                var view = branches[b];
                if (view == null) continue;
                var birds = view.Birds;
                for (int i = 0; i < birds.Length && _blockN < _blocks.Length; i++)
                {
                    var sr = birds[i];
                    if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                    var idle = sr.GetComponent<BirdIdle>();
                    if (idle == null || idle.Shrouded || idle.Lift < 0.9f) continue;
                    if (!LiftedGui(cam, view, idle, pad, out var box)) continue;
                    _blocks[_blockN].X0 = box.xMin;
                    _blocks[_blockN].Y0 = box.yMin;
                    _blocks[_blockN].X1 = box.xMax;
                    _blocks[_blockN].Y1 = box.yMax;
                    _blockN++;
                }
            }
        }

        bool BlocksHit(Rect line)
        {
            for (int i = 0; i < _blockN; i++)
            {
                float x0 = _blocks[i].X0;
                float y0 = _blocks[i].Y0;
                float x1 = _blocks[i].X1;
                float y1 = _blocks[i].Y1;
                if (x1 >= line.xMin && x0 <= line.xMax && y1 >= line.yMin && y0 <= line.yMax)
                    return true;
            }
            return false;
        }

        static bool RotAabb(float left, float top, float dw, float dh, Vector2 pivot, float ang, float pad, out Rect box)
        {
            float rad = ang * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float sn = Mathf.Sin(rad);
            float minX = 0f, minY = 0f, maxX = 0f, maxY = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? left : left + dw;
                float y = (i & 2) == 0 ? top : top + dh;
                float dx = x - pivot.x;
                float dy = y - pivot.y;
                float rx = pivot.x + dx * c - dy * sn;
                float ry = pivot.y + dx * sn + dy * c;
                if (i == 0)
                {
                    minX = maxX = rx;
                    minY = maxY = ry;
                }
                else
                {
                    if (rx < minX) minX = rx;
                    if (ry < minY) minY = ry;
                    if (rx > maxX) maxX = rx;
                    if (ry > maxY) maxY = ry;
                }
            }
            minX -= pad;
            minY -= pad;
            maxX += pad;
            maxY += pad;
            box = new Rect(minX, minY, Mathf.Max(0f, maxX - minX), Mathf.Max(0f, maxY - minY));
            return true;
        }

        bool CoachBirdsBlock(Rect line, float pad)
        {
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null) return false;
            for (int b = 0; b < branches.Length; b++)
            {
                var view = branches[b];
                if (view == null) continue;
                var birds = view.Birds;
                for (int i = 0; i < birds.Length; i++)
                {
                    var sr = birds[i];
                    if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                    var idle = sr.GetComponent<BirdIdle>();
                    if (idle == null || idle.Shrouded || idle.Lift < 0.9f) continue;
                    if (!LiftedGui(cam, view, idle, pad, out var box)) continue;
                    if (box.xMax >= line.xMin && box.xMin <= line.xMax && box.yMax >= line.yMin && box.yMin <= line.yMax)
                        return true;
                }
            }
            return false;
        }

        // Rest through the full hop, so the reserved box is where the wings arrive, not where they are this frame.
        static bool LiftedGui(Camera cam, BranchView view, BirdIdle idle, float pad, out Rect box)
        {
            box = default;
            var up = view.transform.TransformPoint(new Vector3(idle.RestLocal.x, idle.RestLocal.y + idle.Lift, idle.RestLocal.z));
            var down = view.transform.TransformPoint(idle.RestLocal);
            float top = (up.y > down.y ? up.y : down.y) + LiftHead;
            float bot = (up.y < down.y ? up.y : down.y) - LiftFoot;
            float x = up.x;
            var a = cam.WorldToScreenPoint(new Vector3(x - LiftHalfW, top, 0f));
            var b = cam.WorldToScreenPoint(new Vector3(x + LiftHalfW, bot, 0f));
            if (a.z < 0f && b.z < 0f) return false;
            float gx0 = (a.x < b.x ? a.x : b.x) - pad;
            float gx1 = (a.x > b.x ? a.x : b.x) + pad;
            float gy0 = PhoneArea.H - (a.y > b.y ? a.y : b.y) - pad;
            float gy1 = PhoneArea.H - (a.y < b.y ? a.y : b.y) + pad;
            box = new Rect(gx0, gy0, Mathf.Max(0f, gx1 - gx0), Mathf.Max(0f, gy1 - gy0));
            return true;
        }

        // Same pose DrawGloveAt renders. Update calls this before OnGUI, so the
        // hit rect cannot wait for the draw to store _gloveBody.
        Rect OnScreenGlove()
        {
            var live = LiveGloveRect();
            if (_gloveBodyFrame >= 0 && Time.frameCount - _gloveBodyFrame <= 1 && _gloveBody.width > 2f)
            {
                if (live.width < 2f) return _gloveBody;
                return Rect.MinMaxRect(
                    Mathf.Min(live.xMin, _gloveBody.xMin), Mathf.Min(live.yMin, _gloveBody.yMin),
                    Mathf.Max(live.xMax, _gloveBody.xMax), Mathf.Max(live.yMax, _gloveBody.yMax));
            }
            return live;
        }

        Rect LiveGloveRect()
        {
            float dh = GloveDh(DeviceFit.Ui());
            float dip = _gloveHoldPose ? _gloveHoldDip : _gloveDip;
            var tex = CoachGloveCurl(dip);
            if (tex == null || dh < 1f) return _gloveBody;
            float ang = ResolveDrawAngle(_gloveShownAng, _gloveMirror, _gloveFaceOn, _gloveHoldPose, _gloveApproach);
            var pivot = GloveBobPivot(_gloveShown, ang, AdPause.Unscaled, _gloveHoldPose);
            float dw = dh * (tex.width / (float)Mathf.Max(1, tex.height));
            bool mirror = _gloveMirror;
            DrawnGlovePose(ref pivot, ref ang, ref mirror, dw, dh, PhoneArea.W, PhoneArea.H, _gloveFaceOn);
            return ScreenGloveRect(pivot, ang, dh, dip, mirror);
        }

        void DrawCoachGlove(float s)
        {
            bool fading = _gloveAct == TutorGloveAct.FadeOutOnTap;
            if (_gloveAlpha < 0.03f) return;
            if (!fading && !_gloveVis) return;
            float dip = _gloveHoldPose ? _gloveHoldDip : _gloveDip;
            DrawGloveAt(_gloveShown, _gloveShownAng, GloveSize(s), _gloveAlpha, dip, _gloveMirror);
        }

        // Unmirrored rect keeps the fingertip pixel on the pivot. mirror is for the
        // hit box only: the draw flips with a negative scale around that same pivot.
        Rect GloveRect(Vector2 pivot, float dh, bool mirror)
        {
            var tex = CoachGloveTex();
            float dw = tex == null ? dh : dh * (tex.width / (float)Mathf.Max(1, tex.height));
            float u = mirror ? 1f - _gloveTipU : _gloveTipU;
            return new Rect(pivot.x - u * dw, pivot.y - (1f - _gloveTipV) * dh, dw, dh);
        }

        // One bob, in screen pixels. Peak-to-peak is 8. Not scaled by DeviceFit.
        public const float GloveBobAmp = 4f;

        public static float GloveBobPx(float unscaledTime, bool hold)
        {
            if (hold) return 0f;
            return Mathf.Sin(unscaledTime * 2.35f) * GloveBobAmp;
        }

        public static Vector2 GloveBobPivot(Vector2 pivot, float ang, float unscaledTime, bool hold)
        {
            float bob = GloveBobPx(unscaledTime, hold);
            float rad = ang * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * bob;
            d.x = Mathf.Clamp(d.x, -8f, 8f);
            return pivot + d;
        }

        // The quad DrawGloveAt renders, after bob, dip scale, and rotation.
        // GUI space (y down), before the pillar shift. Update hit-tests this same rect.
        // The pivot passed in is already bobbed.
        public static Rect ScreenGloveRect(Vector2 pivot, float ang, float dh, float dip, bool mirror)
        {
            var tex = CoachGloveCurl(dip);
            float dw = tex == null ? dh * (220f / 300f) : dh * (tex.width / (float)Mathf.Max(1, tex.height));
            float left = pivot.x - _gloveTipU * dw;
            float top = pivot.y - (1f - _gloveTipV) * dh;
            float widen = 1f + 0.07f * dip;
            float squash = 1f - 0.12f * dip;
            float sx = mirror ? -widen : widen;
            float rad = ang * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float sn = Mathf.Sin(rad);
            float minX = 0f, minY = 0f, maxX = 0f, maxY = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? left : left + dw;
                float y = (i & 2) == 0 ? top : top + dh;
                float dx = (x - pivot.x) * sx;
                float dy = (y - pivot.y) * squash;
                float rx = pivot.x + dx * c - dy * sn;
                float ry = pivot.y + dx * sn + dy * c;
                if (i == 0) { minX = maxX = rx; minY = maxY = ry; }
                else
                {
                    if (rx < minX) minX = rx;
                    if (rx > maxX) maxX = rx;
                    if (ry < minY) minY = ry;
                    if (ry > maxY) maxY = ry;
                }
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        // Screen point is bottom-up, the rect is GUI y-down. Same conversion Pressed uses.
        public static bool LessonGloveHit(Vector2 screen, float screenH, Rect drawn)
        {
            if (drawn.width < 2f || drawn.height < 2f) return false;
            return drawn.Contains(PointerToGui(screen, screenH));
        }

        // Bottom-up screen pixels to GUI y-down. One flip, matching Pressed.
        public static Vector2 PointerToGui(Vector2 screenBottomUp, float screenH)
        {
            return new Vector2(screenBottomUp.x, screenH - screenBottomUp.y);
        }

        // CSS canvas pixels to the framebuffer the glove is drawn in.
        // Identity when the buffer matches the CSS size.
        public static Vector2 CanvasPointer(Vector2 cssBottomUp, float cssW, float cssH, float bufferW, float bufferH)
        {
            if (cssW < 1f || cssH < 1f || bufferW < 1f || bufferH < 1f) return cssBottomUp;
            return new Vector2(cssBottomUp.x * bufferW / cssW, cssBottomUp.y * bufferH / cssH);
        }

        public enum PressFate { Miss, Home, Restart, Glove, Caption }

        // Handler order the player uses: Home and Restart, then the drawn glove, then the caption.
        public static PressFate GardenPressFate(Vector2 screenBottomUp, float screenH, Rect home, Rect restart, Rect glove, bool captionUp, bool gloveUp)
        {
            bool homeHit, restartHit;
            if (GardenHudPoint(screenBottomUp, screenH, home, restart, out homeHit, out restartHit))
                return homeHit ? PressFate.Home : PressFate.Restart;
            if (gloveUp && LessonGloveHit(screenBottomUp, screenH, glove))
                return PressFate.Glove;
            if (captionUp) return PressFate.Caption;
            return PressFate.Miss;
        }

        // The release that left the level must not open the gear under the same spot.
        public static bool GearTakesRelease(bool exitHeld, int exitId, int eventId, bool isRelease, Vector2 releaseGui, Rect gear)
        {
            if (SwallowLevelExit(exitHeld, exitId, isRelease ? PointerEdge.Release : PointerEdge.None, eventId))
                return false;
            if (gear.width < 2f) return false;
            return gear.Contains(releaseGui);
        }

        // b125 (Brandon, build 124): the bet-step glove points at DEAL and only DEAL.
        // The + disc is kept clear of the hand. The + disc is aimed at only when there
        // is no DEAL rect yet. The point is the outer rim, so the hand is not on the BET amount.
        public static Vector2 PokerBetGloveAim(Rect plus, Rect deal)
        {
            float w = PhoneArea.W > 2f ? PhoneArea.W : 402f;
            float h = PhoneArea.H > 2f ? PhoneArea.H : 874f;
            var safe = PhoneArea.Safe;
            float top = safe.height > 2f ? Mathf.Max(0f, h - safe.yMax) : 0f;
            float bot = safe.height > 2f ? Mathf.Max(0f, safe.yMin) : 0f;
            return PokerBetGloveAim(plus, deal, w, h, top, bot, DeviceFit.Ui());
        }

        public static Vector2 PokerBetGloveAim(Rect plus, Rect deal, float w, float h, float top, float bot, float s)
        {
            bool onDeal = deal.width >= 8f;
            var button = onDeal ? deal : plus;
            if (button.width < 4f || button.height < 4f) return button.center;
            if (onDeal && PokerDealFingerAim(plus, deal, w, h, top, bot, s, out var onCap))
                return onCap;
            var ban = onDeal && plus.width > 2f ? new Rect[] { plus } : null;
            return GloveOutside(button, ban, w, h, s, false, top, bot);
        }

        // b125 (Brandon t454, live build 124): "Pick a bet. Tap Deal." and its glove focus on DEAL
        // only. The bet glove is drawn rising at GloveBelowDeg (fingertip up and left, the hand
        // trailing down and right). Seated outside DEAL's rect, that fingertip pointed at the +
        // disc. The fingertip now lands on the painted DEAL button, low and left of the word, so the
        // hand trails over DEAL's own base: off the + disc and the BET amount to its left, off the
        // DEAL word, and inside the safe field at the aim and at the poke's rest.
        public static bool PokerDealFingerAim(Rect plus, Rect deal, float w, float h, float top, float bot, float s, out Vector2 aim)
        {
            aim = deal.center;
            if (deal.width < 8f || deal.height < 8f) return false;
            if (s < 0.2f) s = 0.2f;
            if (top < 0f) top = 0f;
            if (bot < 0f) bot = 0f;
            float y0 = top, y1 = h - bot;
            if (y1 < y0 + 8f) { y0 = 0f; y1 = h; }
            var cap = PushButton.FlowerCap(deal);
            var word = CoachTapLabel(cap);
            float dh = GloveDh(s);
            float gap = 4f * s;
            var plusBan = plus.width > 2f
                ? new Rect(plus.x - gap, plus.y - gap, plus.width + gap * 2f, plus.height + gap * 2f)
                : default;
            // The poke rests back along the finger (down and right), about the press distance.
            float press = CoachTapPress(w, h) * 0.8f;
            // Low and left on the painted button (the flower ring and base under the cap), so the
            // hand clears the DEAL word above it. Nearest the word first. Pass 0 also keeps the
            // poke's rest inside the field; pass 1 (a DEAL seated at the very bottom of the field)
            // keeps only the landed hand inside, so the rest may trail its cuff off the bottom edge.
            for (int pass = 0; pass <= 1; pass++)
            {
                for (int vi = 0; vi <= 10; vi++)
                {
                    float v = 0.50f + vi * 0.025f;
                    for (int ui = 0; ui <= 8; ui++)
                    {
                        float u = 0.30f - ui * 0.03f;
                        var p = new Vector2(deal.x + deal.width * u, deal.y + deal.height * v);
                        if (!PokerDealPainted(deal, p)) continue;
                        if (!PokerDealHandClear(p, dh, plusBan, word, 0f, y0, w, y1)) continue;
                        if (pass == 0 && !PokerDealHandClear(p + new Vector2(press, press), dh, plusBan, word, 0f, y0, w, y1))
                            continue;
                        aim = p;
                        return true;
                    }
                }
            }
            return false;
        }

        // Inside the painted DEAL button (cap, flower ring, and base), a margin in from its edge.
        public static bool PokerDealPainted(Rect deal, Vector2 p)
        {
            if (deal.width < 8f || deal.height < 8f) return false;
            float dx = (p.x - (deal.x + deal.width * 0.5f)) / (deal.width * 0.46f);
            float dy = (p.y - (deal.y + deal.height * 0.5f)) / (deal.height * 0.38f);
            return dx * dx + dy * dy <= 0.9f;
        }

        static bool PokerDealHandClear(Vector2 tip, float dh, Rect plusBan, Rect word, float x0, float y0, float x1, float y1)
        {
            for (int dip = 0; dip <= 1; dip++)
            {
                var hand = PokerBetHandRect(tip, dh, dip);
                if (plusBan.width > 2f && hand.Overlaps(plusBan)) return false;
                if (word.width > 2f && hand.Overlaps(word)) return false;
                if (hand.xMin < x0 - 0.5f || hand.yMin < y0 - 0.5f || hand.xMax > x1 + 0.5f || hand.yMax > y1 + 0.5f)
                    return false;
            }
            return true;
        }

        // The bet glove as drawn: fingertip at tip, rising at GloveBelowDeg. Tests audit this.
        public static Rect PokerBetHandRect(Vector2 tip, float dh, float dip)
        {
            GloveSpan(tip, GloveBelowDeg, dh, dip, false, out float x0, out float y0, out float x1, out float y1);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        // What the bet-step glove taps: DEAL whenever there is one.
        public static Rect PokerBetGloveTap(Rect plus, Rect deal) => deal.width >= 8f ? deal : plus;

        // Bold advance in ems. Uppercase is wider than lowercase; a space is a third of an em.
        public static float UpgradeGlyphEm(char c)
        {
            if (c == ' ') return 0.28f;
            if (c >= 'A' && c <= 'Z') return 0.62f;
            return 0.52f;
        }

        public static float UpgradeWordEm(string word)
        {
            float n = 0f;
            if (string.IsNullOrEmpty(word)) return 0f;
            for (int i = 0; i < word.Length; i++) n += UpgradeGlyphEm(word[i]);
            return n;
        }

        // "Upgrade  FREE" as two glyph boxes, centered in the same label the button paints.
        // The boxes are the ink, one em tall, not the whole label slot.
        public static void UpgradeWordBoxes(Rect button, out Rect upgrade, out Rect free)
        {
            var label = new Rect(
                button.x + button.width * 0.06f,
                button.y + button.height * 0.10f,
                button.width * 0.88f,
                button.height * 0.80f);
            const string left = "Upgrade";
            const string gap = "  ";
            const string right = "FREE";
            float em = UpgradeWordEm(left) + UpgradeWordEm(gap) + UpgradeWordEm(right);
            if (em < 0.1f) em = 0.1f;
            int px = Mathf.RoundToInt(button.height * 0.50f);
            if (px < 16) px = 16;
            while (px > 16 && em * px > label.width) px--;
            float row = em * px;
            if (row > label.width) row = label.width;
            float x0 = label.center.x - row * 0.5f;
            float y0 = label.center.y - px * 0.5f;
            float upW = row * (UpgradeWordEm(left) / em);
            float gapW = row * (UpgradeWordEm(gap) / em);
            float freeW = row * (UpgradeWordEm(right) / em);
            upgrade = new Rect(x0, y0, upW, px);
            free = new Rect(x0 + upW + gapW, y0, freeW, px);
        }

        public static Rect UpgradeFreeGlyph(Rect button)
        {
            UpgradeWordBoxes(button, out _, out var free);
            return free;
        }

        public static Vector2 UpgradeGloveSettle(Rect button) => UpgradeGloveSettle(button, DeviceFit.Ui());

        public static Vector2 UpgradeGloveSettle(Rect button, float s) =>
            UpgradeGloveSettle(button, s, PhoneArea.W > 2f ? PhoneArea.W : 402f, PhoneArea.H > 2f ? PhoneArea.H : 874f, 0f, 0f);

        // The quad DrawGloveAt paints, rest or pressed, at the angle the hand
        // is actually drawn. Thumb and fingers ride this rect, not the upright box.
        public static Rect GlovePaintedBox(Vector2 pivot, float ang, float dh, float dip, bool mirror)
        {
            GloveSpan(pivot, ang, dh, dip, mirror, out float x0, out float y0, out float x1, out float y1);
            return new Rect(x0, y0, Mathf.Max(1f, x1 - x0), Mathf.Max(1f, y1 - y0));
        }

        // Fingertip for a hand that points at the target from outside. The
        // pressed frame reaches farther, so the seat uses that reach. Both
        // frames stay off the target and off `ban`, inside the safe field.
        public static bool TryPointOutside(Rect target, bool fromLeft, Rect[] ban,
            float fieldW, float fieldH, float s, float safeTop, float safeBot, out Vector2 aim)
        {
            aim = target.center;
            if (target.width < 4f || target.height < 4f) return false;
            if (s < 0.2f) s = 0.2f;
            if (fieldW < 8f) fieldW = 402f;
            if (fieldH < 8f) fieldH = 874f;
            if (safeTop < 0f) safeTop = 0f;
            if (safeBot < 0f) safeBot = 0f;
            float y0 = safeTop;
            float y1 = fieldH - safeBot;
            if (y1 < y0 + 8f) { y0 = 0f; y1 = fieldH; }
            float dh = GloveDh(s);
            float ang = ClampUpright(fromLeft);
            float past = 0f, back = 0f, above = 0f, below = 0f;
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(Vector2.zero, ang, dh, dip, fromLeft);
                float toward = fromLeft ? box.xMax : -box.xMin;
                float away = fromLeft ? -box.xMin : box.xMax;
                if (toward > past) past = toward;
                if (away > back) back = away;
                if (-box.yMin > above) above = -box.yMin;
                if (box.yMax > below) below = box.yMax;
            }
            float contact = fromLeft ? target.xMin - 0.5f : target.xMax + 0.5f;
            float x = fromLeft ? contact - past : contact + past;
            float yLo = Mathf.Max(target.yMin, y0 + above);
            float yHi = Mathf.Min(target.yMax, y1 - below);
            // Sit on the lower end of the outer edge. A plate that hangs over the
            // top of the button (the album coach on 820+safe) meets a hand
            // centered on the button; the press frame is the one that clips it.
            float y = yHi >= yLo - 0.01f
                ? yHi
                : Mathf.Clamp(target.center.y, y0 + above, Mathf.Max(y0 + above, y1 - below));
            float step = Mathf.Max(4f, dh * 0.05f);
            for (int i = 0; i <= 18; i++)
            {
                float slide = step * i;
                float ax = fromLeft ? x - slide : x + slide;
                var trial = new Vector2(ax, y);
                if (PointingClear(trial, ang, fromLeft, dh, target, ban, 0f, y0, fieldW, y1))
                {
                    aim = trial;
                    return true;
                }
            }
            aim = new Vector2(x, y);
            return false;
        }

        static bool PointingClear(Vector2 aim, float ang, bool mirror, float dh, Rect target, Rect[] ban,
            float x0, float y0, float x1, float y1)
        {
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GlovePaintedBox(aim, ang, dh, dip, mirror);
                if (box.xMin < x0 - 0.5f || box.yMin < y0 - 0.5f || box.xMax > x1 + 0.5f || box.yMax > y1 + 0.5f)
                    return false;
                if (target.width > 2f && box.Overlaps(target)) return false;
                if (ban == null) continue;
                for (int i = 0; i < ban.Length; i++)
                {
                    var f = ban[i];
                    if (f.width > 2f && f.height > 2f && box.Overlaps(f)) return false;
                }
            }
            return true;
        }

        // safeTop / safeBot are GUI insets. The hand points in from the side
        // whose painted sprite, rest and pressed, misses the button and both words.
        public static Vector2 UpgradeGloveSettle(Rect button, float s, float fieldW, float fieldH, float safeTop, float safeBot)
        {
            UpgradeWordBoxes(button, out var upgrade, out var free);
            var ban = new Rect[] { upgrade, free };
            if (TryPointOutside(button, false, ban, fieldW, fieldH, s, safeTop, safeBot, out var right))
                return right;
            if (TryPointOutside(button, true, ban, fieldW, fieldH, s, safeTop, safeBot, out var left))
                return left;
            return right;
        }

        // rail: the icons stack, so the hand goes to the right of the icon and
        // points left at its outer edge, clear of the icon below.
        public static Vector2 GloveOutside(Rect target, Rect[] forbidden, float fieldW, float fieldH, float s) =>
            GloveOutside(target, forbidden, fieldW, fieldH, s, false, 0f, 0f);

        public static Vector2 GloveOutside(Rect target, Rect[] forbidden, float fieldW, float fieldH, float s, bool rail, float safeTop, float safeBot)
        {
            if (target.width < 2f || target.height < 2f) return target.center;
            if (s < 0.2f) s = 0.2f;
            if (fieldW < 8f) fieldW = 402f;
            if (fieldH < 8f) fieldH = 874f;
            if (safeTop < 0f) safeTop = 0f;
            if (safeBot < 0f) safeBot = 0f;
            float x0 = 0f, y0 = safeTop, x1 = fieldW, y1 = fieldH - safeBot;
            if (y1 < y0 + 8f) { y0 = 0f; y1 = fieldH; }
            float dh = GloveDh(s);
            var uv = GloveAuditTip();
            float dw = GloveAuditDw(dh);
            float rise = (1f - uv.y) * dh;
            float leftReach = uv.x * dw * 1.07f;
            float rightReach = (1f - uv.x) * dw * 1.07f;
            const float touch = 0.5f;
            // Quad is not centered on the fingertip. This y puts the quad's
            // vertical middle on the target's middle.
            float yMid = target.center.y - (uv.y - 0.5f) * dh;
            float xMid = target.center.x - (0.5f - uv.x) * dw;
            var below = new Vector2(xMid, target.yMax + touch + rise);
            var right = new Vector2(target.xMax + touch + leftReach, yMid);
            var left = new Vector2(target.xMin - touch - rightReach, yMid);
            // Slide along the touched edge so a neighbor can be missed without
            // leaving the edge or the safe field.
            float step = Mathf.Max(6f, dh * 0.08f);
            Vector2 seated;
            if (!rail && SeekGlove(below, step, 0f, target, forbidden, x0, y0, x1, y1, dh, out seated))
                return seated;
            if (SeekGlove(right, 0f, step, target, forbidden, x0, y0, x1, y1, dh, out seated))
                return seated;
            if (SeekGlove(left, 0f, step, target, forbidden, x0, y0, x1, y1, dh, out seated))
                return seated;
            return right;
        }

        static bool SeekGlove(Vector2 origin, float stepX, float stepY, Rect target, Rect[] forbidden,
            float x0, float y0, float x1, float y1, float dh, out Vector2 found)
        {
            if (GloveSeatClear(origin, target, forbidden, x0, y0, x1, y1, dh))
            {
                found = origin;
                return true;
            }
            for (int i = 1; i <= 24; i++)
            {
                var a = new Vector2(origin.x + stepX * i, origin.y + stepY * i);
                if (GloveSeatClear(a, target, forbidden, x0, y0, x1, y1, dh))
                {
                    found = a;
                    return true;
                }
                a = new Vector2(origin.x - stepX * i, origin.y - stepY * i);
                if (GloveSeatClear(a, target, forbidden, x0, y0, x1, y1, dh))
                {
                    found = a;
                    return true;
                }
            }
            found = origin;
            return false;
        }

        public static bool GloveSeatClear(Vector2 aim, Rect target, Rect[] forbidden, float fieldW, float fieldH, float dh) =>
            GloveSeatClear(aim, target, forbidden, 0f, 0f, fieldW, fieldH, dh);

        public static bool GloveSeatClear(Vector2 aim, Rect target, Rect[] forbidden, float x0, float y0, float x1, float y1, float dh)
        {
            for (int dip = 0; dip <= 1; dip++)
            {
                var box = GloveAuditBox(aim, 0f, dh, dip);
                if (!GloveBoxClear(box, target, forbidden)) return false;
                if (box.xMin < x0 - 0.5f || box.yMin < y0 - 0.5f || box.xMax > x1 + 0.5f || box.yMax > y1 + 0.5f)
                    return false;
            }
            return true;
        }

        static bool GloveBoxClear(Rect box, Rect target, Rect[] forbidden)
        {
            if (target.width > 2f && box.Overlaps(target)) return false;
            if (forbidden == null) return true;
            for (int i = 0; i < forbidden.Length; i++)
            {
                var f = forbidden[i];
                if (f.width > 2f && f.height > 2f && box.Overlaps(f)) return false;
            }
            return true;
        }

        public static bool GloveInside(Rect box, float x0, float y0, float x1, float y1)
        {
            return box.xMin >= x0 - 0.5f && box.yMin >= y0 - 0.5f
                && box.xMax <= x1 + 0.5f && box.yMax <= y1 + 0.5f;
        }

        // The rect DrawGloveAt paints. Tests read GlovePainted after this.
        public static Rect GlovePainted;
        public static Vector2 GlovePaintedAim;

        public static Rect PaintGloveRect(Vector2 aim, float s, float dip)
        {
            var box = GloveAuditBox(aim, 0f, GloveDh(s), dip);
            GlovePainted = box;
            GlovePaintedAim = aim;
            return box;
        }

        // The rect DrawTipFamily paints, and the last one it stored.
        public static Rect TipPainted;
        public static string TipPaintedSpot = "";

        public static Rect PaintTipRect(float fieldW, float fieldH, Rect safe, string spot)
        {
            var pill = TipPill.Snap(TipFrame(fieldW, fieldH, safe, spot));
            TipPainted = pill;
            TipPaintedSpot = spot ?? "";
            return pill;
        }

        // DrawTipFamily paints this rect. The unlock line lifts the phone plate;
        // TipFrame itself stays on the shared home floor for the other tips.
        public static Rect DrawnHomePokerPlate(float fieldW, float fieldH, Rect safe, string text)
        {
            var pill = PaintTipRect(fieldW, fieldH, safe, "home.poker");
            pill = GrowTipPlate(pill, fieldW, fieldH, safe, "home.poker", text);
            return LiftDrawnUnlockPokerPlate(pill, fieldW, fieldH, "home.poker");
        }

        static Rect LiftDrawnUnlockPokerPlate(Rect pill, float fieldW, float fieldH, string spot)
        {
            if (spot != "home.poker" || !PokerUnlock.Fresh) return pill;
            float lift = UnlockTipLiftY(fieldW, fieldH);
            if (lift > 0f) pill.y -= lift;
            TipPainted = pill;
            TipPaintedSpot = "home.poker";
            return pill;
        }

        // The plate DrawTipFamily paints. Starts from TipFrame. Class height when
        // two rows fit the inner width. A longer wrap grows inside the clear band.
        public static Rect TipPlate(float fieldW, float fieldH, Rect safe, string spot, string text)
        {
            var plate = GrowTipPlate(TipFrame(fieldW, fieldH, safe, spot), fieldW, fieldH, safe, spot, text);
            if (CaptionLayout.IsFireLine(text))
                plate = FireLessonPlate(fieldW, fieldH, safe);
            return plate;
        }

        // Fire caption, lifted above the gift/scorch row so the struck limb stays visible.
        // Phones keep the shared 3-row band height so both lesson lines fit at the class cap.
        public static Rect FireLessonPlate(float fieldW, float fieldH, Rect safe)
        {
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try
                {
                    return TipPill.FromPoints(FireLessonPlate(fieldW / k, fieldH / k, TipPill.ToPoints(safe, k)), k);
                }
                finally { TipPill.Evaluating = was; }
            }
            var band = TipFrame(fieldW, fieldH, safe, "coach.line");
            float h = TipPill.PhoneField(fieldW) ? TipPill.PhoneBandHeight(fieldH) : band.height;
            if (h < 8f) h = band.height;
            // iPad garden plate is two lines tall. The fire bird sits under the second
            // line, so this plate grows just enough for that seat. Phones already have
            // the 3-row band.
            if (!TipPill.PhoneField(fieldW))
            {
                int cap = TipPill.IpadGardenCap;
                string shown = CaptionLayout.HeadlineGap(CaptionLayout.FireLine);
                float need = DismissBird.CaptionInkHeight(cap, shown)
                    + Mathf.Max(4f, cap * DismissBird.GapEm)
                    + DismissBird.Size(cap)
                    + 8f;
                if (h < need) h = need;
            }
            CornerAnchor.AdRowBand(fieldW, fieldH, out _, out _, out _, out _, out float giftTop, out _);
            float y = giftTop - 8f - h;
            float top = safe.height > 2f ? safe.yMin + 4f : 4f;
            if (y < top) y = top;
            // Keep the plate above the gift row even if the HUD clamp would push it down.
            if (y + h > giftTop - 8f) y = giftTop - 8f - h;
            if (y < 4f) y = 4f;
            return TipPill.Snap(new Rect(band.x, y, band.width, h));
        }

        public static Rect GrowTipPlate(Rect plate, float fieldW, float fieldH, Rect safe, string spot, string text)
        {
            if (string.IsNullOrEmpty(text)) return plate;
            int k = TipPill.PointScale(fieldW, fieldH);
            if (k > 1)
            {
                int was = TipPill.Evaluating;
                TipPill.Evaluating = k;
                try
                {
                    var grown = TipPill.FromPoints(GrowTipPlate(TipPill.ToPoints(plate, k), fieldW / k, fieldH / k, TipPill.ToPoints(safe, k), spot, text), k);
                    TipPainted = grown;
                    TipPaintedSpot = spot ?? "";
                    return grown;
                }
                finally { TipPill.Evaluating = was; }
            }
            // The phone band is one height for every tip. It does not grow.
            if (TipPill.PhoneField(fieldW)
                || (IpadHomeField(fieldW, fieldH) && GardenTip(spot)))
            {
                // Phones and the iPad garden class are one height. They do not grow.
                plate = TipPill.Snap(plate);
                TipPainted = plate;
                TipPaintedSpot = spot ?? "";
                return plate;
            }
            int cap = TipCap(fieldW, fieldH, safe, spot);
            var style = CoachCaptionStyle();
            float content = TipPill.InnerWidth(plate, TipTextPad(fieldW, fieldH, safe, spot));
            TipPill.PaintSize(style, text, content, cap, out string shown);
            int lines = TipPill.CountLines(shown);
            float need = TipPill.LinesHeight(cap, lines, plate.height);
            if (need > plate.height + 0.5f)
            {
                TipRoom(fieldW, fieldH, safe, spot, plate, out float top, out float bot);
                plate = TipPill.GrowInto(plate, need, top, bot);
            }
            plate = TipPill.Snap(plate);
            TipPainted = plate;
            TipPaintedSpot = spot ?? "";
            return plate;
        }

        // Vertical band a grown plate may fill. top/bot are GUI y, down.
        static void TipRoom(float fieldW, float fieldH, Rect safe, string spot, Rect plate, out float top, out float bot)
        {
            top = plate.y;
            bot = plate.yMax;
            if (GardenTip(spot) || string.IsNullOrEmpty(spot))
            {
                CornerAnchor.GardenArtSpan(fieldW, fieldH, safe, out _, out float artBottom, out _);
                float air = Mathf.Max(6f, TipPill.ClearGap(fieldH) * 0.35f);
                float bandTop = artBottom + air;
                if (bandTop < top) top = bandTop;
                float safeFloor = fieldH - TipPill.SafeBottom(fieldH, safe) - 4f;
                if (safeFloor > bot) bot = safeFloor;
                return;
            }
            if (HomePageTip(spot) && spot != "daily.claim")
            {
                float room = HomeFloorRoom(fieldW, fieldH, safe, out float floorY);
                float bandTop = floorY - room;
                if (bandTop < top) top = bandTop;
                if (floorY > bot) bot = floorY;
                return;
            }
            if (spot == "daily.claim")
            {
                var logo = HomeLogoRect(fieldW, fieldH, safe);
                var coins = HomeCoinRowRect(fieldW, fieldH, safe);
                var level = SplashPress.LevelRect(fieldW, fieldH, safe);
                var perch = HomePerchRect(fieldW, fieldH, safe);
                float hi = logo.yMax > coins.yMax ? logo.yMax : coins.yMax;
                float bandTop = hi + 2f;
                if (bandTop < top) top = bandTop;
                float perchTop = perch.height > 2f ? perch.yMin : level.yMin;
                float bandBot = perchTop - 4f;
                float cake = level.yMin - 4f;
                if (cake < bandBot) bandBot = cake;
                if (bandBot > bot) bot = bandBot;
                return;
            }
            if (spot == "ad.hand")
            {
                GiftOfferBoxes(fieldW, fieldH, safe, out var card, out var watch, out _);
                float bandTop = card.y + 12f;
                float bandBot = watch.yMin - 8f;
                if (bandTop < top) top = bandTop;
                if (bandBot > bot) bot = bandBot;
                return;
            }
            if (spot == "album.coach")
            {
                float inset = Mathf.Max(34f, safe.yMin);
                float s = DeviceFit.Ui(fieldW, fieldH);
                var card = SeatedInspectCard(fieldW, fieldH, inset, s);
                float bandTop = card.yMax + 8f;
                if (bandTop < top) top = bandTop;
                float bandBot = fieldH - Mathf.Max(8f, safe.yMin);
                if (bandBot > bot) bot = bandBot;
            }
        }

        public static float AdvanceRuleHold(float held, float unscaledDelta)
        {
            if (unscaledDelta < 0f) unscaledDelta = 0f;
            return held + unscaledDelta;
        }

        public static bool RuleHoldDone(float held) => held >= RuleTips.ReadSeconds;

        public static bool GardenHudPoint(Vector2 screen, float screenH, Rect home, Rect restart, out bool homeHit, out bool restartHit)
        {
            // screen is bottom-origin play pixels. PlayPointer already removed the pillar.
            var gui = new Vector2(screen.x, screenH - screen.y);
            homeHit = home.width > 2f && home.Contains(gui);
            restartHit = !homeHit && restart.width > 2f && restart.Contains(gui);
            return homeHit || restartHit;
        }

        void DrawGloveAt(Vector2 pivot, float ang, float dh, float alpha, float dip, bool mirror = false)
        {
            var tex = CoachGloveCurl(dip);
            if (tex == null) return;
            ang = ResolveDrawAngle(ang, mirror, _gloveFaceOn, _gloveHoldPose, _gloveApproach);
            pivot = GloveBobPivot(pivot, ang, AdPause.Unscaled, _gloveHoldPose);
            float dw = dh * (tex.width / (float)tex.height);
            // b88: a locked approach does not flip to fit the glass. An unlocked
            // rest pose may still pull an off-glass pivot inside, without a new aim.
            DrawnGlovePose(ref pivot, ref ang, ref mirror, dw, dh, PhoneArea.W, PhoneArea.H, _gloveFaceOn);
            var rect = new Rect(
                pivot.x - _gloveTipU * dw,
                pivot.y - (1f - _gloveTipV) * dh,
                dw, dh);
            // Scale in the glove's own up (finger) axis, then rotate, so the dip squashes the fingertip.
            // Negative X mirrors across the finger. The tip stays on the pivot, the back stays toward the camera.
            float widen = 1f + 0.07f * dip;
            float squash = 1f - 0.12f * dip;
            float sx = (mirror ? -widen : widen);
            var drawn = ScreenGloveRect(pivot, ang, dh, dip, mirror);
            GlovePainted = drawn;
            GlovePaintedAim = pivot;
            bool haveBox = drawn.width > 2f && drawn.height > 2f;
            if (haveBox && alpha > 0.05f) { _gloveBody = drawn; _gloveBodyFrame = Time.frameCount; GloveBodyAlpha = alpha; }
            var prev = GUI.matrix;
            // Pivot rotation first, then the matrix already in use (GuiBase). The old
            // order rotated the iPad pillar shift (OffX, 0), so the fingertip landed
            // above Claim on 820 while phones (OffX 0) stayed on the word.
            var m = GloveDrawMatrix(pivot, ang, sx, squash, prev);
            // b89 (Brandon): the caption reads on top of the glove. When the hand still
            // reaches this frame's caption plate, it is cut at the plate edge, so it
            // slides out from under the banner instead of lying across it.
            if (!(haveBox && DrawGloveClipped(tex, rect, m, alpha, drawn, pivot)))
            {
                GUI.matrix = m;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
                GUI.matrix = prev;
                GUI.color = Color.white;
            }
            if (haveBox)
                RepaintCaptionOver(drawn);
        }

        Rect _gloveBody;
        int _gloveBodyFrame = -10;
        public static float GloveBodyAlpha;
        public static int GloveClips;

        // Last drawn glove box, while that glove is still on screen.
        Rect GloveBodyFresh()
        {
            return _gloveBodyFrame >= Time.frameCount - 2 ? _gloveBody : default;
        }

        static Material _gloveClipMat;
        static readonly Vector3[] _gq = new Vector3[4];
        static readonly Vector2[] _gu = new Vector2[4];

        // The glove quad, cut to the side of the plate that holds the fingertip and
        // drawn as a polygon. GUI.BeginClip does not hold under the glove's rotated
        // matrix, so the cut is done on the quad itself. False: draw it normally.
        bool DrawGloveClipped(Texture tex, Rect rect, Matrix4x4 m, float alpha, Rect gloveBox, Vector2 tip)
        {
            if (CaptionLayout.GloveOverCaptions) return false; // b92: never cut the glove at a plate
            if (_capRepainting || _capTop.Kind == 0 || _capTop.Frame != Time.frameCount) return false;
            if (!CaptionLayout.GloveHitsCaption(gloveBox, _capTop.Plate)) return false;
            var keep = CaptionLayout.GloveKeepRect(_capTop.Plate, tip, PhoneArea.W, PhoneArea.H);
            if (keep.width < 1f || keep.height < 1f) return false;
            if (_gloveClipMat == null)
            {
                var sh = Shader.Find("UI/Default");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) return false;
                _gloveClipMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (Event.current == null || Event.current.type != EventType.Repaint) return true;
            _gq[0] = m.MultiplyPoint3x4(new Vector3(rect.xMin, rect.yMin, 0f)); _gu[0] = new Vector2(0f, 1f);
            _gq[1] = m.MultiplyPoint3x4(new Vector3(rect.xMax, rect.yMin, 0f)); _gu[1] = new Vector2(1f, 1f);
            _gq[2] = m.MultiplyPoint3x4(new Vector3(rect.xMax, rect.yMax, 0f)); _gu[2] = new Vector2(1f, 0f);
            _gq[3] = m.MultiplyPoint3x4(new Vector3(rect.xMin, rect.yMax, 0f)); _gu[3] = new Vector2(0f, 0f);
            var poly = CaptionLayout.ClipQuadY(_gq, _gu, keep.yMin, keep.yMax);
            GloveClips++;
            if (poly.Count < 3) return true;
            _gloveClipMat.mainTexture = tex;
            _gloveClipMat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, PhoneArea.W, PhoneArea.H, 0f);
            GL.Begin(GL.TRIANGLES);
            GL.Color(new Color(1f, 1f, 1f, alpha));
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                GL.TexCoord2(poly[0].z, poly[0].w); GL.Vertex3(poly[0].x, poly[0].y, 0f);
                GL.TexCoord2(poly[i].z, poly[i].w); GL.Vertex3(poly[i].x, poly[i].y, 0f);
                GL.TexCoord2(poly[i + 1].z, poly[i + 1].w); GL.Vertex3(poly[i + 1].x, poly[i + 1].y, 0f);
            }
            GL.End();
            GL.PopMatrix();
            return true;
        }

        public const float GloveScreenMargin = 6f;

        // Finger angle of the perch-to-aim line. 0 is up, 90 is right, -90 is left.
        public static float GloveApproachDeg(Vector2 perch, Vector2 aim)
        {
            var d = aim - perch;
            if (d.sqrMagnitude < 1f) return 0f;
            return Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
        }

        // Lock the finger to the approach line and, if the perch quad leaves the
        // glass, slide the perch toward the aim along that same line. The angle
        // and the mirror do not change. Called from GloveLockPose before fade-in.
        public static void CommitApproachFace(
            ref Vector2 perch, Vector2 aim, float dh, float dw,
            float screenW, float screenH, bool provisionalMirror,
            out float ang, out bool mirror)
        {
            CoachGloveTex();
            var dir = aim - perch;
            if (dir.sqrMagnitude < 1f)
            {
                ang = ClampUpright(provisionalMirror);
                mirror = provisionalMirror;
            }
            else
            {
                dir.Normalize();
                ang = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
                if (dir.x > 0.18f) mirror = true;
                else if (dir.x < -0.18f) mirror = false;
                else mirror = provisionalMirror;
            }
            if (screenW < 4f || screenH < 4f || dw < 1f || dh < 1f) return;
            if (GloveQuadOverflow(perch, ang, mirror, dw, dh, screenW, screenH) <= 0.5f) return;
            Vector2 start = perch;
            Vector2 kept = perch;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                if (t > 0.82f) break;
                var p = Vector2.Lerp(start, aim, t);
                kept = p;
                if (GloveQuadOverflow(p, ang, mirror, dw, dh, screenW, screenH) <= 0.5f)
                {
                    perch = p;
                    return;
                }
            }
            perch = kept;
        }

        // The draw's angle. A locked face is already the approach and is not
        // replaced with the sideways ±90 pose.
        public static float ResolveDrawAngle(float ang, bool mirror, bool faceOn, bool holdPose, float approachDeg)
        {
            if (!faceOn && !holdPose && float.IsNaN(approachDeg))
                return ClampUpright(mirror);
            return ang;
        }

        // Screen fit for one draw. A locked face returns the pose unchanged so
        // frame 0 and the tap cannot pick different headings.
        public static void DrawnGlovePose(ref Vector2 pivot, ref float ang, ref bool mirror, float dw, float dh,
            float screenW, float screenH, bool faceOn)
        {
            if (faceOn) return;
            if (screenW < 4f || screenH < 4f) return;
            float m = GloveScreenMargin;
            pivot.x = Mathf.Clamp(pivot.x, m, screenW - m);
            pivot.y = Mathf.Clamp(pivot.y, m, screenH - m);
        }

        public static float GloveAuditDh(float s) => GloveDh(s);
        // b94 audit hooks: the lesson glove's drawn box, and how far a hand reaches over its tip.
        public static float GloveAuditBelowDeg => GloveBelowDeg;
        public static Rect GloveAuditBox(Vector2 pivot, float ang, float dh, float dip)
        {
            GloveSpan(pivot, ang, dh, dip, false, out float x0, out float y0, out float x1, out float y1);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }
        public static float GloveAuditAboveUpright(float s)
            => Mathf.Max(GloveAbove(ClampUpright(true), s, true, 0f), GloveAbove(ClampUpright(true), s, true, 1f));
        public static float GloveAuditArch(float s) => GloveArch(s);
        public static float GloveAuditAbove(float s)
            => Mathf.Max(GloveAbove(GloveBelowDeg, s, false, 0f), GloveAbove(GloveBelowDeg, s, false, 1f));
        public static float GloveAuditDw(float dh) => GloveDrawW(dh);
        public static Texture2D GloveAuditTexture() => CoachGloveCurl(0f);
        public static Vector2 GloveAuditTip()
        {
            CoachGloveTex();
            return new Vector2(_gloveTipU, _gloveTipV);
        }

        // Overflow (px) of the glove quad past the screen for a pose.
        public static float GloveQuadOverflow(Vector2 pivot, float ang, bool mirror, float dw, float dh, float screenW, float screenH)
        {
            float u = _gloveTipU, v = 1f - _gloveTipV;
            var q = Quaternion.Euler(0f, 0f, ang);
            float sx = mirror ? -1f : 1f;
            float over = 0f, m = GloveScreenMargin;
            for (int i = 0; i < 4; i++)
            {
                float lx = ((i & 1) == 0 ? -u : 1f - u) * dw * sx;
                float ly = ((i & 2) == 0 ? -v : 1f - v) * dh;
                Vector3 p = q * new Vector3(lx, ly, 0f);
                float x = pivot.x + p.x, y = pivot.y + p.y;
                if (x < m) over += m - x;
                if (x > screenW - m) over += x - (screenW - m);
                if (y < m) over += m - y;
                if (y > screenH - m) over += y - (screenH - m);
            }
            return over;
        }

        // One glove. The mirrored pair on the second reward sign is not posed.
        void PoseRestGlove()
        {
            _restVis = false;
            _restMirror = false;
        }

        void DrawRestGlove(float s)
        {
            if (!_restVis || _coachFade < 0.03f) return;
            DrawGloveAt(_restShown, _restAng, GloveSize(s), EaseOutCubic(_coachFade), TapDip(_glovePhase), _restMirror);
        }

        // Perch the tap hand uses, in GUI space. Matches the lesson focus, not the gift sign.
        bool CoachBranchAim(int branch, out Vector2 gui)
        {
            gui = default;
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null || _board == null) return false;
            if ((uint)branch >= (uint)branches.Length) return false;
            if ((uint)branch >= (uint)_board.Branches.Count) return false;
            var view = branches[branch];
            if (view == null) return false;
            Vector3 focus = view.transform.position + Vector3.up * 0.4f;
            var st = _board.Branches[branch];
            int run = st.TipRun();
            if (st.Count > 0 && run > 0)
            {
                int tip = st.Count - 1;
                if (!TipBody(view, tip, out focus))
                    focus = SeatOrWood(view, tip, view.transform.position);
            }
            var sp = cam.WorldToScreenPoint(focus);
            if (sp.z < 0f) return false;
            gui = new Vector2(sp.x, PhoneArea.H - sp.y);
            return true;
        }

        // Gift sign when it is up, otherwise the limb. Matches the primary gift glove.
        bool GiftPointAim(int branch, out Vector2 gui)
        {
            gui = default;
            var cam = _garden.Cam;
            var branches = _garden.Branches;
            if (cam == null || branches == null || _board == null) return false;
            if ((uint)branch >= (uint)branches.Length) return false;
            if ((uint)branch >= (uint)_board.Branches.Count) return false;
            var view = branches[branch];
            if (view == null) return false;
            Vector3 focus = view.transform.position + Vector3.up * 0.4f;
            if (view.Sign != null && view.Sign.gameObject.activeInHierarchy)
            {
                focus = view.Sign.position;
                var sign = view.Sign.GetComponent<SpriteRenderer>();
                if (sign != null && sign.sprite != null) focus = sign.bounds.center;
            }
            var sp = cam.WorldToScreenPoint(focus);
            if (sp.z < 0f) return false;
            gui = new Vector2(sp.x, PhoneArea.H - sp.y);
            return true;
        }

        void DrawCoach(float s, float top)
        {
            if (CoachResetHolds())
            {
                _restVis = false;
                return;
            }
            // The gift wash covers this pass. The Watch lesson is painted after it.
            if (_adHand) return;
            if (_levelHive)
            {
                _restVis = false;
                return;
            }
            PoseRestGlove();
            if (_cueLine != null)
            {
                int capHi = Mathf.RoundToInt(32f * s);
                GardenLineBox(s, out float capW, out float capH);
                // Pest intros: the shared StandardCaptionBox (width, height, font range) and the
                // standard plate slack, exactly like the garden lessons. Seat latched, so static.
                if (_pestCue != 0)
                    DrawCoachLine(_cueLine, s, top);
                else if (_hiveLevelLive && _cueLine == HiveIntroLine)
                    DrawBeeGardenLine(_cueLine, s);
                else if (_leafIntro || _hiveLevelLive || _hiveIntroLive)
                    DrawCoachLine(_cueLine, s, top, capH, capHi);
                else
                    DrawCoachLine(_cueLine, s, top, capH);
            }
            DrawTutorOverlay(s);
        }

        // Shared tutorial overlay. The caller paints the caption first.
        // The glove is last, over the plate and every other tutorial mark.
        void DrawTutorOverlay(float s)
        {
            if (CoachResetHolds()) return;
            if (_restVis)
                DrawRestGlove(s);
            DrawCoachGlove(s);
            DrawFireArrow(s);
            // Caption plate and words paint after the arrow so the lesson text stays readable.
            if (_pestCue == PestCueFire && CaptionLayout.IsFireLine(_cueLine))
                DrawTipFamily(_cueLine, EaseOutCubic(_coachFade), "coach.line");
        }

        // Move a caption off a dialog. Above, then below, then a thin strip in the free gap.
        static Rect ClearOfDialog(Rect line, Rect dialog, float s)
        {
            if (dialog.width < 8f || dialog.height < 8f || !line.Overlaps(dialog)) return line;
            float gap = 10f * s;
            float above = dialog.y - gap - line.height;
            if (above >= 4f)
            {
                line.y = above;
                return line;
            }
            float below = dialog.yMax + gap;
            if (below + line.height <= PhoneArea.H - 4f)
            {
                line.y = below;
                return line;
            }
            float room = dialog.y - gap - 4f;
            if (room > 28f * s)
            {
                line.y = 4f;
                line.height = Mathf.Max(28f * s, room - 4f);
                return line;
            }
            float roomB = PhoneArea.H - 4f - below;
            if (roomB > 28f * s)
            {
                line.y = below;
                line.height = roomB;
            }
            return line;
        }

        // Play-flower keepouts cover the whole bloom. The LEVEL words sit lower.
        // A claim line under the button lives in the petals above those words.
        void LiftLevelWords()
        {
            var platform = FlowerPlayRect();
            if (platform.width < 2f || _blocks == null) return;
            const float plateY = 12f;
            float words = FlowerLevelTop() - plateY;
            float wide = platform.width * 0.75f;
            float low = PhoneArea.H * 0.72f;
            for (int i = 0; i < _blockN; i++)
            {
                float w = _blocks[i].X1 - _blocks[i].X0;
                if (w < wide || _blocks[i].Y1 < low || _blocks[i].Y0 >= words) continue;
                _blocks[i].Y0 = words;
            }
        }

        // Held so a caption does not jump every frame. Once a sentence is held,
        // that x,y stays. The glove arc must not move it. Forbidden on the first
        // seat: the glove's drawn rect over its whole tap arc, the LEVEL flower,
        // both side rails, and the bird plus its name plate. holdWant keeps the
        // caller's seat when the only hit is the bloom above LEVEL.
        Rect NudgeCaption(string key, Rect want, float s, Rect obstacle = default, bool holdWant = false)
        {
            CoachFillBlocks(s);
            AddSplashKeepouts(s);
            AddAimBlock(s);
            AddDailyFrameKeepout(s);
            AddTutorKeepouts(s);
            // Claim line sits under the button, in the petals above the LEVEL words.
            // The full play-flower block has no room there and was throwing the bar to the top.
            if (holdWant)
                LiftLevelWords();
            if (obstacle.width > 2f && obstacle.height > 2f)
            {
                if (_blocks == null || _blockN >= _blocks.Length) GrowBlocks();
                if (_blocks != null && _blockN < _blocks.Length)
                {
                    var hang = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f);
                    float px = hang.x;
                    float py = hang.y;
                    _blocks[_blockN].X0 = obstacle.xMin - px;
                    _blocks[_blockN].Y0 = obstacle.yMin - py;
                    _blocks[_blockN].X1 = obstacle.xMax + px;
                    _blocks[_blockN].Y1 = obstacle.yMax + py;
                    _blockN++;
                }
            }
            if (_coachLineFor != key)
            {
                _coachLineFor = key;
                _coachLineHeld = false;
                _coachHoldXOn = false;
            }
            if (_coachLineHeld)
            {
                var held = want;
                held.y = _coachLineHold;
                if (_coachHoldXOn) held.x = _coachLineHoldX;
                return held;
            }
            if (CaptionSeat(want, s, out var placed, holdWant))
            {
                _coachLineHold = want.y;
                _coachLineHoldX = want.x;
                _coachHoldXOn = true;
                _coachLineHeld = true;
                return placed;
            }
            // Stay under the claim button. Scanning from the top parks the bar on the logo.
            if (holdWant)
            {
                _coachLineHold = want.y;
                _coachLineHoldX = want.x;
                _coachHoldXOn = true;
                _coachLineHeld = true;
                return want;
            }
            if (SeekOpenCaption(want, want.x, s, out var found))
                return found;
            AvatarChannel(s, out float chL, out float chR);
            const float padX = 18f;
            float innerL = chL + 6f * s + padX;
            float innerR = chR - 6f * s - padX - want.width;
            if (innerL < 4f) innerL = 4f;
            if (innerR < 4f) innerR = 4f;
            if (innerR < innerL) innerR = innerL;
            // The hand sits on the aim's side. Try the open side first.
            bool gloveOnRight = _cueAimGui.x >= PhoneArea.W * 0.5f;
            float prefer = gloveOnRight ? innerL : innerR;
            float other = gloveOnRight ? innerR : innerL;
            if (Mathf.Abs(prefer - want.x) > 1f && SeekOpenCaption(want, prefer, s, out found))
                return found;
            if (Mathf.Abs(other - want.x) > 1f && Mathf.Abs(other - prefer) > 1f
                && SeekOpenCaption(want, other, s, out found))
                return found;
            _coachLineHeld = false;
            _coachHoldXOn = false;
            if (!BlocksHit(want)) return want;
            return ParkOffGlove(want, s);
        }

        // Highest row at this x that misses every forbidden rect. Holds that seat.
        bool SeekOpenCaption(Rect want, float x, float s, out Rect placed)
        {
            placed = want;
            float minY = CaptionFloorY(s);
            float maxY = PhoneArea.H - want.height - 4f;
            if (maxY < minY) return false;
            for (float y = minY; y <= maxY; y += 6f)
            {
                var probe = want;
                probe.x = x;
                probe.y = y;
                if (!CaptionSeat(probe, s, out placed)) continue;
                _coachLineHold = y;
                _coachLineHoldX = x;
                _coachHoldXOn = true;
                _coachLineHeld = true;
                return true;
            }
            return false;
        }

        // Last seat when every scanned row still touches a keepout. Push clear of the
        // glove arc even if a rail has to give, so the bar does not stay on the hand.
        Rect ParkOffGlove(Rect want, float s)
        {
            if (!GloveArcRect(s, true, out var sweep)) return want;
            float gap = 8f * s + 18f;
            var parked = want;
            float above = sweep.yMin - gap - want.height;
            float below = sweep.yMax + gap;
            if (above >= 4f) parked.y = above;
            else if (below + want.height <= PhoneArea.H - 4f) parked.y = below;
            bool overX = parked.xMax > sweep.xMin - gap && parked.x < sweep.xMax + gap;
            bool overY = parked.yMax > sweep.yMin - gap && parked.y < sweep.yMax + gap;
            float leftOf = sweep.xMin - gap - want.width;
            if (overX && overY && leftOf >= 4f)
                parked.x = leftOf;
            if (parked.x < 4f) parked.x = 4f;
            float floorY = CaptionFloorY(s);
            if (parked.y < floorY) parked.y = floorY;
            return parked;
        }

        // LEVEL flower, both rails, the perched bird, and its name plate.
        // The glove's drawn rect, including the whole tap arc, is in the same list.
        void AddTutorKeepouts(float s)
        {
            float pad = 12f + 8f * s;
            if (pad < 18f) pad = 18f;
            AddKeepout(FlowerPlayRect(), pad);
            AddKeepout(HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe), pad);
            AddKeepout(SplashHiveRect(), pad);
            AddKeepout(SplashPokerRect(), pad);
            AddKeepout(SplashDailyRect(), pad);
            var vip = SplashNoAdsRect();
            AddKeepout(vip, pad);
            if (vip.width > 2f) AddKeepout(SplashNoAdsRibbon(vip), pad);
            if (!GloveArcRect(s, true, out var sweep)) return;
            AddKeepout(sweep, pad);
        }

        // Union of the glove over this step's arc: the perch (or the angled
        // start), the bow, and the tap. A fade keeps the drawn hand out of this
        // rect so the next plate is seated on the new aim. livePose also takes
        // where the hand is this frame. Slack covers the fingertip bob.
        bool GloveArcRect(float s, bool livePose, out Rect box)
        {
            box = default;
            bool fading = _gloveAct == TutorGloveAct.FadeOutOnTap || _gloveAct == TutorGloveAct.Hidden;
            if (!_gloveVis && !_glovePosing && !fading) return false;
            if (fading && _cueAimGui.sqrMagnitude < 1f && !_glovePosing) return false;
            float dh = GloveDh(s);
            bool any = false;
            float x0 = 0f, y0 = 0f, x1 = 0f, y1 = 0f;
            if (livePose && _gloveVis && !fading)
                UnionGlove(ref any, ref x0, ref y0, ref x1, ref y1, _gloveShown, _gloveShownAng, dh, _gloveDip, _gloveMirror);
            Vector2 rest;
            Vector2 away;
            bool mirror;
            float ang;
            if (_glovePosing || !_gloveVis || fading)
                NaturalGlovePose(s, out rest, out away, out mirror, out ang);
            else
            {
                rest = _gloveRest;
                away = _gloveAway;
                mirror = _gloveMirror;
                ang = _gloveRestAng;
            }
            var aim = fading || _glovePosing || !_gloveLockOn ? _cueAimGui : _gloveLockAim;
            bool angled = !float.IsNaN(_gloveApproach);
            void Take(Vector2 pivot, float poseAng, bool poseMirror, float dip)
            {
                var p = pivot;
                float a = poseAng;
                bool m = poseMirror;
                SeatGlove(ref p, ref a, aim, s, ref m, dip, _gloveApproach);
                UnionGlove(ref any, ref x0, ref y0, ref x1, ref y1, p, a, dh, dip, m);
            }
            Vector2 start = angled ? GloveEntryPoint(rest, aim, away, dh) : rest;
            for (int step = 0; step <= 4; step++)
                Take(Vector2.Lerp(start, rest, step / 4f), ang, mirror, 0f);
            if (away.sqrMagnitude > 0.0001f || angled)
            {
                for (int step = 0; step <= 8; step++)
                {
                    float t = step / 8f;
                    Vector2 pos;
                    float poseAng;
                    if (angled)
                    {
                        pos = Vector2.Lerp(rest, aim, t);
                        poseAng = ang;
                    }
                    else
                        TapArc(rest, aim, away, s, t, out pos, out poseAng, mirror, _gloveApexMinY);
                    Take(pos, poseAng, mirror, 0f);
                    Take(pos, poseAng, mirror, 1f);
                }
            }
            if (!any) return false;
            float slack = dh * 0.028f + 8f;
            x0 -= slack;
            y0 -= slack;
            x1 += slack;
            y1 += slack;
            box = new Rect(x0, y0, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
            return box.width > 2f && box.height > 2f;
        }

        static void UnionGlove(ref bool any, ref float x0, ref float y0, ref float x1, ref float y1,
            Vector2 pivot, float ang, float dh, float dip, bool mirror)
        {
            GloveSpan(pivot, ang, dh, dip, mirror, out float gx0, out float gy0, out float gx1, out float gy1);
            if (!any)
            {
                any = true;
                x0 = gx0;
                y0 = gy0;
                x1 = gx1;
                y1 = gy1;
                return;
            }
            if (gx0 < x0) x0 = gx0;
            if (gy0 < y0) y0 = gy0;
            if (gx1 > x1) x1 = gx1;
            if (gy1 > y1) y1 = gy1;
        }

        void GrowBlocks()
        {
            int n = _blocks == null ? 64 : _blocks.Length * 2;
            if (n < 64) n = 64;
            var next = new ScreenBox[n];
            if (_blocks != null)
            {
                int c = _blockN;
                if (c > _blocks.Length) c = _blocks.Length;
                for (int i = 0; i < c; i++) next[i] = _blocks[i];
            }
            _blocks = next;
        }

        // Open daily pop-up only. The frame rect is forbidden so a caption cannot cover
        // the heading. Pad matches CoachPanelRect, or the bar still overlaps the gold.
        void AddDailyFrameKeepout(float s)
        {
            if (!_dailyOpen || _blocks == null || _blockN >= _blocks.Length) return;
            DailyLayout(s, out var card, out _, out var board, out float band);
            var frame = DailyFrameOuter(card, board, band);
            const float px = 18f;
            const float py = 12f;
            _blocks[_blockN].X0 = frame.xMin - px;
            _blocks[_blockN].Y0 = frame.yMin - py;
            _blocks[_blockN].X1 = frame.xMax + px;
            _blocks[_blockN].Y1 = frame.yMax + py;
            _blockN++;
        }

        // Prefer the splash-band seat when it is still clear. Otherwise keep the candidate
        // that already missed every block, so the logo clamp cannot drop the bar on the frame.
        bool CaptionSeat(Rect candidate, float s, out Rect placed, bool pin = false)
        {
            placed = candidate;
            if (candidate.y < 2f || candidate.yMax > PhoneArea.H - 2f) return false;
            if (BlocksHit(candidate)) return false;
            if (pin) return true;
            var seated = SeatSplashCaption(candidate, s);
            if (!BlocksHit(seated)) placed = seated;
            return true;
        }

        // Splash lessons only. Garden PlaceCaption does not call this.
        void AddSplashKeepouts(float s)
        {
            if (!_splash || _home != HomeFace.Splash) return;
            float pad = 12f + 8f * s;
            AddKeepout(FlowerPlayRect(), pad);
            AddKeepout(SplashTitleHalo(), pad);
            AddKeepout(HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe), pad);
            AddKeepout(SplashHiveRect(), pad);
            AddKeepout(SplashPokerRect(), pad);
            AddKeepout(SplashDailyRect(), pad);
            var vip = SplashNoAdsRect();
            AddKeepout(vip, pad);
            if (vip.width > 2f) AddKeepout(SplashNoAdsRibbon(vip), pad);
        }

        void AddKeepout(Rect zone, float pad)
        {
            if (zone.width < 2f || zone.height < 2f) return;
            if (_blocks == null || _blockN >= _blocks.Length) GrowBlocks();
            if (_blocks == null || _blockN >= _blocks.Length) return;
            _blocks[_blockN].X0 = zone.xMin - pad;
            _blocks[_blockN].Y0 = zone.yMin - pad;
            _blocks[_blockN].X1 = zone.xMax + pad;
            _blocks[_blockN].Y1 = zone.yMax + pad;
            _blockN++;
        }

        // Panel pad is 12×18. The text rect has to sit inside the free band
        // or the bubble still covers LEVEL, a rail, or the logo.
        Rect SeatSplashCaption(Rect caption, float s)
        {
            if (!_splash || _home != HomeFace.Splash) return caption;
            const float padY = 12f;
            const float padX = 18f;
            float gap = 8f * s;
            float flowerTop = FlowerPlayRect().y;
            float limit = flowerTop - gap - padY;
            var logo = SplashTitleHalo();
            float logoClear = logo.yMax + gap + padY;
            if (caption.yMax + padY > flowerTop - gap)
                caption.y = limit - caption.height;
            if (caption.y - padY < logo.yMax + gap)
            {
                float room = limit - logoClear;
                float minH = 28f * s;
                if (room >= minH)
                {
                    if (caption.height > room) caption.height = room;
                    caption.y = logoClear;
                    if (caption.yMax > limit) caption.y = limit - caption.height;
                }
                else if (limit - minH > 4f)
                {
                    caption.height = Mathf.Max(minH, limit - (logo.yMax + 4f));
                    caption.y = limit - caption.height;
                }
            }
            if (caption.y < 4f) caption.y = 4f;
            AvatarChannel(s, out float chL, out float chR);
            float left = chL + 6f * s + padX;
            float right = chR - 6f * s - padX;
            if (right - left < 80f * s)
            {
                left = 8f;
                right = PhoneArea.W - 8f;
            }
            float span = right - left;
            if (caption.width > span) caption.width = Mathf.Max(80f * s, span);
            if (caption.x < left) caption.x = left;
            if (caption.xMax > right) caption.x = right - caption.width;
            if (caption.x < 4f) caption.x = 4f;
            return caption;
        }

        void AddAimBlock(float s)
        {
            if (_blocks == null || _blockN >= _blocks.Length) return;
            float p = 22f * s;
            var a = _cueAimGui;
            _blocks[_blockN].X0 = a.x - p;
            _blocks[_blockN].Y0 = a.y - p;
            _blocks[_blockN].X1 = a.x + p;
            _blocks[_blockN].Y1 = a.y + p;
            _blockN++;
        }

        void TickHivePop()
        {
            if (!_hivePopping) return;
            _hivePop += PlayClock.Delta / 0.40f;
            if (_hivePop >= 1f)
            {
                _hivePop = 1f;
                _hivePopping = false;
                _hivePopMul = 1f;
                return;
            }
            float u = _hivePop;
            float settle = Mathf.SmoothStep(0.42f, 1f, u);
            float over = Mathf.Sin(u * Mathf.PI) * 0.12f * (1f - u);
            _hivePopMul = Mathf.Clamp(settle + over, 0.35f, 1.14f);
        }

        // One splash lesson at a time. Pending flags stay set; only the turn that
        // wins this frame is live. Ads, the streak board, RewardGap, VIP, the ask,
        // and the welcome card all hold the queue. Order when several are owed:
        // streak board, adoption, a pending welcome, then daily, hive, poker.
        bool SplashLessonRoom()
        {
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive) return false;
#endif
            if (!_splash || _home != HomeFace.Splash || !_railInit) return false;
            if (RewardLessonHold() || _welcomeQueued) return false;
            if (VipOffer.IsOpen || _dailyAskOpen || _welcomeOpen || _welcomeGlove) return false;
            // A card the player opened early waits. The claim glove is the live lesson.
            if (_dailyOpen && !_dailyIntroLive) return false;
            if (Ads.IsBusy || GamePause.Paused) return false;
            return true;
        }

        // Look is owed while the greet adopted the bird and the name is not done.
        bool ChainLookOwed()
        {
            return AdoptResume.LookOwed(AvatarAdopted(),
                PlayerPrefs.GetInt(AvatarNamedPref, -1),
                ClipAvatarName(PlayerPrefs.GetString(AvatarNamePref, "")).Length > 0);
        }

        // Tap Daily is owed only while the greet has been seen and the coach key is 0.
        // Same rule after an early Play in this session and after a kill.
        bool DailyChainOwed()
        {
            return AdoptResume.DailyOwed(AvatarAdopted(), PlayerPrefs.GetInt(CoachDailyKey, 0) != 0);
        }

        // The badger flower waits while either of those is still owed.
        bool HomeChainOwed()
        {
            return ChainLookOwed() || DailyChainOwed();
        }

        // Glove and caption wait until the adopted bird is perched on the branch.
        bool SplashDailyTurn()
        {
            if (!SplashLessonRoom() || !_dailyIntro) return false;
            if (LevelData.NextPlay < 1 && !DailyChainOwed()) return false;
            if (AdoptHoldsQueue() || !BirdSettledOnBranch() || WelcomeOwnsTurn()) return false;
            return true;
        }

        bool SplashHiveTurn()
        {
            if (!SplashLessonRoom() || !_hiveIntro || _dailyIntro || AdoptHoldsQueue()) return false;
            if (WelcomeOwnsTurn()) return false;
            return true;
        }

        bool SplashPokerTurn()
        {
            if (!SplashLessonRoom() || !_pokerIntro || LevelData.NextPlay < 1 || !PokerUnlock.Unlocked) return false;
            if (_dailyIntro || _hiveIntro || AdoptHoldsQueue() || WelcomeOwnsTurn()) return false;
            return true;
        }

        // Streak toast, an ad, or an earlier lesson owns the home screen. Hive waits its turn.
        void TickHiveIntro()
        {
            bool live = SplashHiveTurn();
            if (!live)
            {
                if (_hiveIntroLive && HoldLiveLesson()) return;
                bool was = _hiveIntroLive;
                _hiveIntroLive = false;
                if (was)
                {
                    _gloveVis = false;
                    DropGlovePress();
                    if (string.Equals(_cueLine, HiveHomeLine)) _cueLine = null;
                }
                return;
            }
            if (!_hiveIntroLive)
            {
                _hivePopping = true;
                _hivePop = 0f;
                _hivePopMul = 0.35f;
                _gloveReady = false;
                _coachFade = 0f;
            }
            _hiveIntroLive = true;
            _hiveIntroSaw = true;
            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
        }

        void MarkHiveCoach()
        {
            if (PlayerPrefs.GetInt(CoachHiveKey, 0) != 0) return;
            PlayerPrefs.SetInt(CoachHiveKey, 1);
            PlayerPrefs.Save();
        }

        void ArmHiveIntro()
        {
            _hiveIntro = false;
            _hiveIntroLive = false;
            _hiveIntroSaw = false;
            if (Hive.LegacyAdopted)
            {
                MarkHiveCoach();
                return;
            }
            if (PlayerPrefs.GetInt(CoachHiveKey, 0) != 0) return;
            // Dawn Garden (level 1) is the first board with inner bees.
            // The home lesson waits until that clear, same gate as the poker intro.
            if (LevelData.NextPlay < 1) return;
            // No hive on the rail, and no lesson, until the first Bee card has been received.
            if (!Hive.Collected) return;
            _hiveIntro = true;
            if (_dailyIntro) return;
            _gloveReady = false;
            _gloveVis = false;
            DropGlovePress();
            _coachFade = 0f;
            TickHiveIntro();
        }

        void DismissHiveIntro()
        {
            bool any = _hiveIntro || _hiveIntroLive || _hiveLevelLive || _hiveLevelCue;
            if (!any) return;
            // The home lesson stamps only while it is on the splash.
            // Opening the garden hive must not consume that one-time flag.
            if (_hiveIntroLive || (_hiveIntroSaw && !_hiveLevelLive)) MarkHiveCoach();
            // The cards pop-up being open is not a dismiss. The callout waits until it
            // closes. Tapping the hive while the callout is up does dismiss it.
            var step = (_hiveLevelLive || _hiveLevelCue) ? CoachStep.HiveGarden : CoachStep.HiveHome;
            bool dropLevel = _hiveLevelLive;
            _hiveIntro = false;
            _hiveIntroLive = false;
            _hiveIntroSaw = false;
            if (dropLevel)
            {
                if (PlayerPrefs.GetInt(CoachHiveGardenKey, 0) == 0)
                {
                    PlayerPrefs.SetInt(CoachHiveGardenKey, 1);
                    PlayerPrefs.Save();
                }
                _hiveLevelCue = false;
                _hiveLevelLive = false;
            }
            _cueHand = false;
            _cueLine = null;
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            _coachFade = 0f;
            NoteLessonDismiss(step);
        }

        void NoteHiveIntroLeft()
        {
            _hiveIntro = false;
            _hiveIntroLive = false;
            _hiveIntroSaw = false;
            _hiveLevelCue = false;
            _hiveLevelLive = false;
        }

        bool BoardHasBees()
        {
            if (_board == null) return false;
            var list = _board.Branches;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                int n = b.Count;
                for (int k = 0; k < n - 1; k++)
                    if (b.IsShrouded(k)) return true;
            }
            return false;
        }

        // First board that actually has inner-shroud bees. Queued behind the other
        // intros and never opened over an ad. Bee Thicket is the first authored
        // hive level; Dawn Garden also hides inner birds, so the check is the board.
        void ArmLevelBeeIntro()
        {
            _hiveLevelLive = false;
            if (PlayerPrefs.GetInt(CoachHiveGardenKey, 0) != 0) return;
            if (Hive.LegacyAdopted) return;
            if (Ads.IsBusy) return;
            if (!BoardHasBees()) return;
            _hiveLevelCue = true;
        }

        void TickLevelBee()
        {
            if (SeasonReveal.HoldsPlay) return;
            if (!_hiveLevelCue) return;
            if (PlayerPrefs.GetInt(CoachHiveGardenKey, 0) != 0)
            {
                _hiveLevelCue = false;
                _hiveLevelLive = false;
                return;
            }
            if (_hiveLevelLive)
            {
                _cueHand = true;
                CueLine(HiveIntroLine);
                _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
                return;
            }
            if (HoldLiveLesson()) return;
            // After the first bee card, and only once the collected-cards pop-up has closed.
            if (!Hive.Collected || _levelHive) return;
            if (_splash || _won || Ads.IsBusy || Ads.IsShowing) return;
            if (_coach || _leafIntro || _pestCue != 0 || _adHand || _gift != GiftFace.None) return;
            _hiveLevelLive = true;
            _gloveReady = false;
            _glovePhase = 0f;
            _coachFade = 0f;
            CueLine(HiveIntroLine);
        }

        Vector2 LevelHiveAim()
        {
            HudLayout(out _, out _, out _, out _, out var hive);
            return GloveTarget(hive);
        }

        // Home rail lessons (hive, poker, daily) own the pointer. While one is live the only
        // honored tap is that lesson's own rail button; LEVEL, the pig, VIP and the other
        // rail buttons are ignored, so a stray tap cannot skip or break the step.
        // Returns the rail the live step waits on, or -1 when no step holds the home screen.
        int HomeStepRail()
        {
            if (!_splash || _home != HomeFace.Splash) return -1;
            if (_hiveIntroLive) return RailHive;
            if (_pokerIntroLive) return RailPoker;
            if (_dailyIntroLive && !_dailyOpen && !_dailyAskOpen) return RailDaily;
            return -1;
        }

        // One check for every home hit. Pass the rail the control belongs to, or -1 for
        // anything that is not a rail lesson button (the LEVEL flower).
        bool HomeTapAllowed(int rail)
        {
            int own = HomeStepRail();
            return own < 0 || own == rail;
        }

        // THE tutorial tap gate. CoachTap decides any-tap versus the glove's target.
        // Home rails keep HomeTapAllowed, the garden coach keeps CoachReject, and a guided
        // comb keeps its tile HitPad. A step listed here is eaten at the top of OnGUI,
        // before any control sees it, so DEAL, bet +/-, the cards, the pay table, album
        // sleeves or another Back cannot take a tap that is not the step's.
        // Informational (CoachTap.AnyTap): the first press anywhere finishes the step and
        // is eaten, so the control under the finger does not also fire. Required: only the
        // target (and a listed swipe) gets through. Claim-only Daily is not in this gate.
        // No stored flag for which step: it is derived from the live lesson on every event,
        // so leaving the page, finishing the step, or a pause (OnGUI returns before the gate)
        // ends it on the spot. An empty target fails open. An any-tap step is not blind time.
        const int GatePokerBack = 1;
        const int GateAlbumPage = 2;
        const int GateAdoptGreet = 3;
        const int GateAlbumUpgrade = 4;
        const int GateLeaf = 5;
        const int GateBadgerLesson = 6;
        const int GateAlbumHoney = 7;
        const int GatePest = 8;
        const int GateGlove = 9;
        const int GateBadgerGuide = 10;
        const int GateBadgerResult = 11;

        struct StepGate
        {
            public int Step;
            // GUI rect, y down: the control the glove points at.
            public Rect Target;
            // Optional: a swipe that starts here may end the step too (album pages).
            public Rect SwipeArea;
            // Any press anywhere finishes the step (the whole screen is the target).
            public bool AnyTap;
            // Advance, but do not eat the press. The control under the finger still runs.
            public bool Pass;
        }

        float _gateBlindSince = -1f;
        Rect _bgGateToggle;
        Rect _bgGateFreeze; // b110: frozen Freeze Spray, its own rect (not a union with Hot Sauce)
        int _coachAteFrame = -1;
        // Unscaled. A lesson dismiss arms this. Board and HUD taps wait it out.
        // Per instance. A static survived edit-mode tests, which never run OnEnable.
        float _lessonGuardUntil;

        // Resume, a fresh round, and an ad close are not a lesson dismiss.
        public static void ClearLessonGuard()
        {
            if (_app != null) _app._lessonGuardUntil = 0f;
        }

#if UNITY_EDITOR
        internal static int CoachFrameOffsetForTests;
        static int CoachFrameNow => Time.frameCount + CoachFrameOffsetForTests;
#endif
        void MarkCoachAte() => _coachAteFrame =
#if UNITY_EDITOR
            CoachFrameNow;
#else
            Time.frameCount;
#endif

        bool CoachAteThisFrame() => _coachAteFrame ==
#if UNITY_EDITOR
            CoachFrameNow;
#else
            Time.frameCount;
#endif

        bool LessonGuardUp() => CoachDismiss.GuardBlocks(AdPause.Unscaled, _lessonGuardUntil);

        // The tap that just dismissed a lesson, and any tap during the guard.
        bool LessonTapBlocked() => CoachAteThisFrame() || LessonGuardUp();

        // Every lesson dismiss comes through here. Informational steps eat the
        // tap. Required and claim steps do not, so their own control still runs.
        // The guard always arms.
        void NoteLessonDismiss(CoachStep step)
        {
            var r = CoachDismiss.Resolve(new CoachDismiss.Input
            {
                LessonUp = true,
                Step = step,
                OnTarget = !CoachTap.Consumes(step),
                Now = AdPause.Unscaled,
                GuardUntil = _lessonGuardUntil,
            });
            _lessonGuardUntil = r.GuardUntil;
            if (r.Consumed) MarkCoachAte();
            // The step moved. A fade that starts or finishes after this must not bring the hand back.
            // Alpha drops here so a repaint later in this same OnGUI cannot still paint the hand.
            _gloveHidStep = -1;
            _gloveFadeDismissed = true;
            _gloveAlpha = 0f;
            _gloveVis = false;
            DropGlovePress();
            _gloveHoldPose = false;
        }

        // One application of CoachDismiss for a tap that is finishing a lesson.
        // True when the board, the gift branch, and the HUD must not also see it.
        // deliverBoard is the required step whose target is a branch hop. That tap
        // falls through. Every other dismiss, including a finger on the gift, is eaten.
        bool FinishLessonTap(CoachStep step, bool onTarget, bool deliverBoard, System.Action dismiss)
        {
            var r = CoachDismiss.Resolve(new CoachDismiss.Input
            {
                LessonUp = true,
                Step = step,
                OnTarget = onTarget,
                OverBranch = deliverBoard,
                OverGift = true,
                OverHud = true,
                Now = AdPause.Unscaled,
                GuardUntil = _lessonGuardUntil,
            });
            if (r.DeliveredTarget && r.BranchPick) return false;
            _lessonGuardUntil = r.GuardUntil;
            if (r.Dismissed && dismiss != null) dismiss();
            if (r.Consumed || r.Dismissed) MarkCoachAte();
            return true;
        }

        void SwallowLessonGuard()
        {
            if (!LessonGuardUp()) return;
            var e = Event.current;
            if (e == null) return;
            var t = e.type;
            if (t != EventType.MouseDown && t != EventType.MouseUp && t != EventType.MouseDrag) return;
            if (t == EventType.MouseUp) GUIUtility.hotControl = 0;
            if (GardenHudGui(PlayPointer.Gui(e))) return;
            e.Use();
        }

        bool GardenHudGui(Vector2 gui)
        {
            HudShaken(out var restart, out _);
            GardenCornerHits(restart, out _, out var homeHitRect, out var restartHitRect);
            bool homeHit, restartHit;
            var bottom = new Vector2(gui.x, PhoneArea.H - gui.y);
            return GardenHudPoint(bottom, PhoneArea.H, homeHitRect, restartHitRect, out homeHit, out restartHit);
        }

        bool GardenHudAct(Vector2 screen)
        {
            var canvas = new Vector2(screen.x, PhoneArea.H - screen.y);
            if (OverlayOwnsPress(canvas, false)) return true;
            HudShaken(out var restart, out _);
            GardenCornerHits(restart, out _, out var homeHitRect, out var restartHitRect);
            bool homeHit, restartHit;
            if (!GardenHudPoint(screen, PhoneArea.H, homeHitRect, restartHitRect, out homeHit, out restartHit)) return false;
            // Home and Restart share HitHud's guard. A glove-owned press does not
            // open either, and Restart stays down for the resume window.
            if (homeHit)
            {
                if (GloveOwnsHudPress()) return true;
                ShowSplash();
                return true;
            }
            return ActRestart();
        }

        // One application of CoachTap. Informational fills the screen and eats the press.
        // Required keeps the target the caller set. Pass is only an informational step
        // that does not consume; none of the current lessons are that.
        static void ApplyCoachRule(ref StepGate gate, CoachStep step)
        {
            bool any = CoachTap.AnyTap(step);
            gate.AnyTap = any;
            gate.Pass = any && !CoachTap.Consumes(step);
            if (!any) return;
            gate.Target = new Rect(0f, 0f, Mathf.Max(2f, PhoneArea.W), Mathf.Max(2f, PhoneArea.H));
        }

        bool BadgerLessonGateLive()
        {
            if (!_splash || _home != HomeFace.Badger || !_bgLessonLive || _bgStage != BadgerStage.Lesson)
                return false;
            if (_bgLessonStep < 0 || _bgLessonStep >= BadgerCopy.LessonCount) return false;
            return CoachTap.AnyTap(CoachTap.BadgerLesson(_bgLessonStep));
        }

        CoachStep PestCoachStep()
        {
            if (_pestCue == PestCueOstrich) return CoachStep.Ostrich;
            if (_pestCue == PestCueHawk) return CoachStep.Hawk;
            if (_pestCue == PestCueBee) return CoachStep.Bee;
            if (_pestCue == PestCueFire) return CoachStep.Fire;
            return CoachStep.Sparrow;
        }

        bool PestAnyTapLive(out CoachStep step)
        {
            step = default;
            if (_pestCue == 0) return false;
            step = PestCoachStep();
            return CoachTap.AnyTap(step);
        }

        // Honeycombs-by-rarity. Any tap advances. It must not also flip or close the card.
        bool AlbumHoneyGateLive()
        {
            if (!_albumTutorOn || _albumTutorStep != 3) return false;
            if (!_splash || _home != HomeFace.Hive) return false;
            if (!AlbumInspectReady() || !AlbumPageSettled() || !TutorialGateClear()) return false;
            return CoachTap.AnyTap(CoachStep.AlbumHoney);
        }

        bool StepTapGate(out StepGate gate)
        {
            gate = default;
            // Daily claim ("Tap to claim!") is ClaimOnly. Only the Claim flower advances
            // it. The X on the card still closes the pop-up. CoachTap owns that exception.
            if (_dailyIntroLive && _dailyOpen && !_dailyAskOpen && !CoachTap.AnyTap(CoachStep.DailyClaim))
                return false;
            CoachStep rule = default;
            bool have = false;
            if (BadgerLessonGateLive())
            {
                gate.Step = GateBadgerLesson;
                rule = CoachTap.BadgerLesson(_bgLessonStep);
                have = true;
            }
            else if (BadgerGuideLive())
            {
                // b123: moves 1-3 and the round-4 power step go through the one shared gate: only the glove's
                // control advances; back, other combs and other buttons are eaten. x2 re-tap (toggle) passes.
                RefreshBadgerGuideAim();
                int stage = BadgerPowerGuideStage();
                gate.Step = GateBadgerGuide;
                gate.Target = stage == 1 ? _bgPowerBtn : _bgGuideHit;
                _bgGateToggle = BadgerGateToggleRect(stage);
                _bgGateFreeze = BadgerGateFreezeRect();
                if (gate.Target.width < 2f) return false;
                return true;
            }
            else if (BadgerResultLive())
            {
                // b123: result screen. Only Continue advances; back and everything else is eaten.
                gate.Step = GateBadgerResult;
                gate.Target = BadgerContinueRect(BadgerLayout());
                _bgGateToggle = default;
                _bgGateFreeze = default;
                return gate.Target.width >= 2f;
            }
            else if (PestAnyTapLive(out rule))
            {
                // Restart starts the parade. It is not a dismiss.
                if (LeafRestartTap(Event.current)) return false;
                gate.Step = GatePest;
                have = true;
            }
            else if (PokerBackGateLive())
            {
                float s = DeviceFit.Ui();
                gate.Step = GatePokerBack;
                gate.Target = BackMedalRect(s, TopHud());
                rule = CoachStep.PokerBack;
                have = true;
            }
            else if (AlbumUpgradeGateLive())
            {
                gate.Step = GateAlbumUpgrade;
                gate.Target = _upgradeBtnR;
                rule = CoachStep.AlbumUpgrade;
                have = true;
            }
            else if (AlbumHoneyGateLive())
            {
                gate.Step = GateAlbumHoney;
                rule = CoachStep.AlbumHoney;
                have = true;
            }
            else if (AlbumPageGateLive())
            {
                gate.Step = GateAlbumPage;
                gate.Target = _albumPagerR;
                gate.SwipeArea = _albumSwipeR;
                rule = CoachStep.AlbumPage;
                have = true;
            }
            else if (AdoptGreetUp() && AdoptTurn())
            {
                gate.Step = GateAdoptGreet;
                rule = CoachStep.AdoptGreet;
                have = true;
            }
            else if (LeafCaptionLive())
            {
                if (LeafRestartTap(Event.current)) return false;
                gate.Step = GateLeaf;
                rule = CoachStep.Leaf;
                have = true;
            }
            if (!have)
            {
                // b103: every other lesson. Only the glove's armed target takes taps.
                if (GloveFocusLive() && _gloveTapRectOn)
                {
                    gate.Step = GateGlove;
                    gate.Target = _gloveTapRect;
                    return true;
                }
                return false;
            }
            ApplyCoachRule(ref gate, rule);
            if (gate.Target.width < 2f || gate.Target.height < 2f)
            {
                gate = default;
                return false;
            }
            return true;
        }

        // b103 (Brandon): the global rule. A lesson glove is posed on a control this frame, so that
        // control is the only thing that takes a tap (poker steps, rails, hive, ad hand, VIP pitch,
        // adopt look, Level 1). Board lessons (_coach / gift) are gated by CoachReject and HitHud.
        public static bool GloveFocusAllows(bool lessonLive, bool fresh, bool inside, bool exempt)
            => !lessonLive || !fresh || inside || exempt;

        // The glove-focus gate (GateGlove) never swallows the gift card's X. Other lesson gates keep their own rules.
        public static bool GateExemptsGiftClose(int step, bool onGiftX) => step == GateGlove && onGiftX;

        bool GloveFocusLive()
        {
            if (Ads.IsShowing || GamePause.Paused) return false;
            if (!GloveTargetFresh()) return false;
            if (!TutorialStepActive() && !_adHand) return false;
            return true;
        }

        // Level 1 / garden lessons: Restart and Hive do nothing unless the glove is on them.
        bool CueGloveOwnsHud() => GloveTargetFresh() && !Ads.IsShowing && ((_coach && _cueHand) || _cueGift);

        // Finishes a gated step: the heal (stuck, no glove) and an any-tap step's press share it.
        void CompleteGatedStep(int step)
        {
            if (step == GatePokerBack) MarkPokerBackDone();
            else if (step == GateAlbumPage) FinishAlbumTutor();
            else if (step == GateAlbumUpgrade) FinishUpgradeTutor();
            else if (step == GateAdoptGreet) AdvanceAdoptGreet();
            else if (step == GateLeaf) DismissLeafIntro();
            else if (step == GateBadgerLesson) AdvanceBadgerLesson();
            else if (step == GateAlbumHoney) AdvanceAlbumTutor(AlbumStepPage);
            else if (step == GatePest) DismissPestIntro();
        }

        // Album lesson, last step: "Swipe to turn the page! Or tap a page number." The glove is
        // on the page chips; a swipe on the sheet is the other valid answer.
        bool AlbumPageGateLive()
        {
            if (!_albumTutorOn || _albumTutorStep < AlbumStepPage) return false;
            if (!_splash || _home != HomeFace.Hive || _hiveInspect >= 0) return false;
            if (!_albumPagerOk || !AlbumPageSettled() || !TutorialGateClear()) return false;
            return true;
        }

        // Post-badger Collection step: glove on the Upgrade control under inspect.
        bool AlbumUpgradeGateLive()
        {
            if (!_upgradeTutorOn || !Hive.UpgradesUnlocked) return false;
            if (!_splash || _home != HomeFace.Hive || _hiveInspect < 0) return false;
            if (_upgradeBtnR.width < 8f || !AlbumPageSettled() || !TutorialGateClear()) return false;
            return true;
        }

        // What the off-target gate decided. Ignore means the event was not a
        // pointer. Pass means the handler saw it and left it for the control
        // underneath. Use means eat it. ClearHotControl is only set on a Use
        // that used to zero hotControl, which is a mouse-up.
        internal struct OffTargetVerdict
        {
            internal enum Act { Ignore, Pass, Use }
            internal Act Kind;
            internal bool ClearHotControl;

            internal static OffTargetVerdict Ignore()
                => new OffTargetVerdict { Kind = Act.Ignore };
            internal static OffTargetVerdict Pass()
                => new OffTargetVerdict { Kind = Act.Pass };
            internal static OffTargetVerdict Consume(EventType type)
                => new OffTargetVerdict { Kind = Act.Use, ClearHotControl = type == EventType.MouseUp };
        }

        // Called at the top of OnGUI, after the pause early-out, like SwallowResumePointer.
        void SwallowOffTargetTap()
        {
            SwallowOffTargetTap(Event.current);
        }

        // Applies the verdict to a live IMGUI event. A null current still
        // returns before any caption changes.
        bool SwallowOffTargetTap(Event e)
        {
            if (e == null) return false;
            var v = JudgeOffTargetTap(e.type, PlayPointer.Gui(e), e.button);
            if (v.Kind == OffTargetVerdict.Act.Ignore) return false;
            if (v.ClearHotControl) GUIUtility.hotControl = 0;
            if (v.Kind == OffTargetVerdict.Act.Use) e.Use();
            return true;
        }

        // Same decisions as the OnGUI wrapper, without touching Event.current.
        // A left press is button 0 only. A negative button does not advance.
        internal OffTargetVerdict JudgeOffTargetTap(EventType type, Vector2 pos, int button)
        {
            if (type != EventType.MouseDown && type != EventType.MouseUp && type != EventType.MouseDrag)
                return OffTargetVerdict.Ignore();
            // The bonus glove must not eat Watch, X, Home, or Restart, or a release
            // that missed the hand.
            if (CoachControlYields(pos, type == EventType.MouseUp))
                return OffTargetVerdict.Pass();
            // The name plate's chips, colors, and Done sit under this gate. A lesson
            // that eats every other press must leave the plate alone.
            if (RenamePlateOwns(_avatarRename, _avatarRenameR, pos, 0))
                return OffTargetVerdict.Pass();
            // The bet coach's glove gate used to eat Back before the medal's own
            // handler ran, so a new player could not leave. The same predicate the
            // tests call lets that tap through. A dealt hand still does not.
            bool betCoach = PokerBetCoachOpen(_pokerPageOn || _pokerDealHint, BirdPoker.PhaseNow == BirdPoker.Phase.Idle, !PokerMotionBusy());
            var backMedal = BackMedalRect(DeviceFit.Ui(), TopHud());
            if (CoachVeilLetsBackThrough(pos, betCoach, PokerHandHoldsBack(BirdPoker.PhaseNow), backMedal))
                return OffTargetVerdict.Pass();
            // A press already advanced an informational step this frame (IMGUI or the
            // Input System). Eat the rest of it, including the mouse-up, so the next
            // step does not take the same tap and a button underneath does not fire.
            if (CoachAteThisFrame())
                return OffTargetVerdict.Consume(type);
            if (!StepTapGate(out var gate))
            {
                // Hand-armed (hit function) gloves: VIP pitch, adopt look, cue targets.
                if (_gloveTapHit != null && GloveFocusLive())
                {
                    bool inside = GloveTapHits(new Vector2(pos.x, PhoneArea.H - pos.y));
                    if (!GloveFocusAllows(true, true, inside, HomeGearExempt(pos) || GiftCloseExempt(pos) || PlayExempt(pos)))
                        return OffTargetVerdict.Consume(type);
                }
                return OffTargetVerdict.Pass();
            }
            var kind = type == EventType.MouseDown ? GatePointer.Down : type == EventType.MouseUp ? GatePointer.Up : GatePointer.Drag;
            // b115 (Brandon): the ad offer's X is never gated. The ad-hand glove arms a tap RECT (Watch), so the gate
            // lands here and the hand-armed exemption above never ran: the X was eaten and the player was stuck.
            if (GateExemptsGiftClose(gate.Step, GiftCloseExempt(pos)))
                return OffTargetVerdict.Pass();
            if (gate.Step == GateBadgerGuide && BadgerFrozenUi.PressPasses(pos, default, _bgGateToggle, _bgGateFreeze))
                return OffTargetVerdict.Pass();
            if (gate.AnyTap)
            {
                if (HomeGearExempt(pos) || PlayExempt(pos))
                    return OffTargetVerdict.Pass();
                // b123: lessons 1-3 ignore back, the power row and combs: eaten, no advance.
                if (gate.Step == GateBadgerLesson && BadgerLessonIgnores(pos))
                    return OffTargetVerdict.Consume(type);
                if (TutorialHeal.GateAdvances(kind, true, button))
                {
                    if (!gate.Pass) MarkCoachAte();
                    CompleteGatedStep(gate.Step);
                }
                if (gate.Pass) return OffTargetVerdict.Pass();
                return OffTargetVerdict.Consume(type);
            }
            bool inSwipe = gate.SwipeArea.width > 2f && gate.SwipeArea.Contains(pos);
            bool swipeTaken = false;
            if (type == EventType.MouseUp && gate.SwipeArea.width > 2f && _pageSwipe.Tracking)
            {
                float s = DeviceFit.Ui();
                swipeTaken = PageSwipeDir(pos - _pageSwipe.Origin, AlbumSwipeMin(s), out _);
            }
            if (TutorialHeal.GateLets(kind, gate.Target.Contains(pos), inSwipe, swipeTaken))
                return OffTargetVerdict.Pass();
            return OffTargetVerdict.Consume(type);
        }

        // The posing step armed this rect within the last frame (CoachGloveAt → GloveArmTap).
        bool GloveArmedOn(Rect target)
        {
            if (_gloveTapFrame < 0) return false;
            int age = Time.frameCount - _gloveTapFrame;
            if (age < 0 || age > 1) return false;
            if (_gloveTapHit != null || !_gloveTapRectOn) return false;
            return _gloveTapRect.Overlaps(target);
        }

        bool TutorialGuideLive() =>
            _pestCue != 0 || _hiveLevelLive || _hiveIntroLive || _pokerIntroLive
            || _dailyIntroLive || _leafIntro || _adHand || _welcomeGlove || _adoptLive
            || _albumTutorOn || _upgradeTutorOn || _bgLessonLive || BadgerGuideLive() || (_coach && _cueHand);

        // One arbiter for every non-tutorial card. A live lesson blocks every
        // kind except the card that lesson owns. Player taps are refused.
        // Automatic rewards stay on one mask until the lesson is gone.
        enum PopupKind { None = 0, Gift = 1, Daily = 2, Streak = 4, Welcome = 8, Vip = 16, Ask = 32 }

        int _popupDefer;

        bool OtherTutorialLive()
        {
            return _tutorPause != 0
                || _hiveTutorOn
                || _hiveIntroLive
                || _hiveLevelLive
                || _pokerIntroLive
                || _dailyIntroLive
                || _leafIntro
                || _pestCue != 0
                || _adoptLive
                || _welcomeGlove
                || _pokerPageOn
                || _pokerDealHint
                || _adHand
                || _cueGift
                || _bgLessonLive
                || BadgerGuideLive()
                || (_coach && _cueHand);
        }

        // The poker back step counts while its tap gate is up, so automatic cards wait it out,
        // the hand ad does not cut in, and a resume restarts its glove (FreshTutorGlove).
        bool TutorialStepActive() => OtherTutorialLive() || _albumTutorOn || _upgradeTutorOn || PokerBackGateLive();

        // Ads, pause, a modal card, or a lesson that is already up. A lesson that
        // is itself running does not count. New lessons call this before they arm.
        bool TutorModalUp()
        {
            if (HoldLiveLesson() || Ads.IsShowing) return true;
            if (RewardLessonHold() || _welcomeQueued) return true;
            if (VipOffer.IsOpen || _dailyOpen || _dailyAskOpen || _welcomeOpen || _welcomeGlove || _adoptLive)
                return true;
            if (_gift != GiftFace.None) return true;
            return false;
        }

        bool TutorialGateClear()
        {
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive) return false;
#endif
            if (TutorModalUp()) return false;
            if (OtherTutorialLive()) return false;
            return true;
        }

        PopupKind TutorialOwnPopup()
        {
            // The home Daily lesson is checked first: a stale garden gift flag must not
            // make the lesson's own button look blocked and eat the first tap.
            if (_dailyIntroLive) return PopupKind.Daily;
            if (_adHand || _cueGift) return PopupKind.Gift;
            if (_welcomeGlove) return PopupKind.Vip;
            return PopupKind.None;
        }

        bool PopupBlocked(PopupKind kind)
        {
            if (kind == PopupKind.None || !TutorialStepActive()) return false;
            return TutorialOwnPopup() != kind;
        }

        bool IsTutorialBlocking => TutorialStepActive() && TutorialOwnPopup() == PopupKind.None;

        // True when this open may proceed. A blocked automatic open is remembered once.
        bool GatePopup(PopupKind kind, bool fromPlayer)
        {
            if (!PopupBlocked(kind)) return true;
            if (!fromPlayer) _popupDefer |= (int)kind;
            return false;
        }

        void TickPopups()
        {
            if (_popupDefer == 0) return;
            int want = _popupDefer;
            _popupDefer = 0;
            if ((want & (int)PopupKind.Ask) != 0) OpenAskPopup();
            if ((want & (int)PopupKind.Streak) != 0) OpenStreakBoard();
            // A freeze card waits out the lesson. A bit with no freeze left is dropped.
            if ((want & (int)PopupKind.Gift) != 0 && (_frozen || _freezeOffer || _gift != GiftFace.None))
                RaiseGiftCard();
            if ((want & (int)PopupKind.Welcome) != 0) OpenDeferredWelcome();
        }

        // Pause, an ad, or the resume swallow. A live lesson stays on its step.
        bool HoldLiveLesson()
        {
            return GamePause.Paused || Ads.IsBusy || GateNow < _resumeInputUntil;
        }

        // b126: when the current ownerless ad hold began (real time), or -1.
        float _orphanShowSince = -1f;
        float _diagNext, _diagUntilSlow;

        float OrphanShowFor()
        {
            bool orphan = Ads.IsShowing && !_watchGiftLive && !RewardedGrant.ProtectsTutorial
                && !Ads.HostOwnsAd && !Ads.StageGapOpen;
            if (!orphan) { _orphanShowSince = -1f; return 0f; }
            float t = Time.unscaledTime;
            if (_orphanShowSince < 0f) _orphanShowSince = t;
            return t - _orphanShowSince;
        }

        // b126: one state line a second while a gift stage is up or the garden is paused. The first 30 s of
        // an episode log every second, then every 10 s, so a long hang cannot flush the 60-line ring.
        void DiagTick()
        {
            bool active = _gift != GiftFace.None || GamePause.Paused;
            float t = Time.realtimeSinceStartup;
            if (!active) { _diagUntilSlow = 0f; _diagNext = 0f; return; }
            if (_diagUntilSlow <= 0f) _diagUntilSlow = t + 30f;
            if (t < _diagNext) return;
            _diagNext = t + (t < _diagUntilSlow ? 1f : 10f);
            AdLog.Add("hang-diag gift=" + _gift + " busy=" + _busy + " watchLive=" + _watchGiftLive
                + " paused=" + GamePause.Paused + " scale=" + Time.timeScale.ToString("0.##")
                + " adPause=" + AdPause.Active + " adShowing=" + Ads.IsShowing + " audioHold=" + AdAudioHold.Count
                + " gap=" + Ads.StageGapOpen + " showWaited=" + Ads.ShowWaited.ToString("0.0")
                + " playClock=" + PlayClock.Now.ToString("0.0") + " gateNow=" + GateNow.ToString("0.0")
                + " swallow=" + _swallowTapsUntil.ToString("0.0") + " suppress=" + _suppressGiftUntil.ToString("0.0")
                + " resume=" + _resumeInputUntil.ToString("0.0")
                + " stageHeld=" + PressRainbow.StageHeld() + " hitLock=" + _hitLock
                + " adhandPref=" + PlayerPrefs.GetInt(CoachAdHandKey, 0));
        }

        // True while the WatchGift coroutine (the ad stage behind the Watch lesson) is alive.
        bool _watchGiftLive;
        int _watchStarts;
#if UNITY_EDITOR
        // DEV-ONLY. Inspect-only. Not a shipping-path proof.
        internal int EditorWatchRequests;
#endif

        // THE interruption check, shared by every tutorial. A lesson that is backgrounded,
        // closed, or cut off half-way can leave a flag, a pause, an ad stage or a tap gate
        // behind with nothing left to clear it. Those held Daily (blocked by the lesson
        // gate) and the bonus branches (blocked by the open ad stage) shut. This runs on
        // start, splash, pause, resume and focus, and every few frames in Update, so a
        // half-done step is always reset or completed cleanly. TutorialHeal.Plan decides;
        // this applies. A healthy lesson plans nothing and is never touched.
        void HealInterruptedTutorials()
        {
            // A reward callback during the close stays queued until the screen is recorded.
            bool heldBusy = RewardedGrant.UiBusy;
            RewardedGrant.UiBusy = true;
            try
            {
            float now = GateNow;
            HealBadgerShow();
            DiagTick();
            // Step tap gate: how long it has held taps with no glove posed on its target.
            // A pause, an ad, or the resume swallow is not blind time.
            bool gateUp = StepTapGate(out var gate);
            if (!gateUp || gate.AnyTap || GloveArmedOn(gate.Target) || GamePause.Paused || Ads.IsShowing || now < _resumeInputUntil)
                _gateBlindSince = -1f;
            else if (_gateBlindSince < 0f)
                _gateBlindSince = now;
            var snap = new TutorSnapshot
            {
                Splash = _splash,
                GiftCard = _gift == GiftFace.Card,
                GiftMovie = _gift == GiftFace.Movie || _gift == GiftFace.Wait,
                WatchRunning = _watchGiftLive,
                RewardInFlight = RewardedGrant.ProtectsTutorial,
                AdHand = _adHand,
                PauseHeld = GamePause.Paused,
                AdShowing = Ads.IsShowing,
                TutorPause = _tutorPause != 0,
                SparrowCueLive = _pestCue == PestCueSparrow && PestCueAlive(),
                HomeLessonLive = _hiveIntroLive || _pokerIntroLive || _dailyIntroLive || _bgLessonLive || BadgerGuideLive(),
                ResumeGateLeft = _resumeInputUntil - now,
                TapGateLeft = _swallowTapsUntil - now,
                GiftGateLeft = _suppressGiftUntil - now,
                StepGateBlind = _gateBlindSince < 0f ? 0f : now - _gateBlindSince,
                OrphanShowSeconds = OrphanShowFor()
            };
            var fix = TutorialHeal.Plan(snap);
            if (fix == TutorFix.None) return;
            AdLog.Add("tutorial heal: " + fix);
            if ((fix & TutorFix.DropAdHand) != 0)
            {
                DismissAdHand();
                if (string.Equals(_cueLine, AdHandLine)) _cueLine = null;
                CoachHideGlow();
                CoachHideRipples();
            }
            if ((fix & TutorFix.ReleaseTutorPause) != 0)
                PestIntroHide();
            if ((fix & TutorFix.ClearWatchStage) != 0)
            {
                // The screen is gone. A reward that already fired still applies.
                RewardedGrant.NoteUiClosed();
                _gift = GiftFace.None;
                _busy = false;
                _swallowTapsUntil = now + 0.45f;
                _suppressGiftUntil = now + 1f;
            }
            if ((fix & TutorFix.ClampGates) != 0)
            {
                if (snap.ResumeGateLeft > TutorialHeal.MaxGateSeconds) _resumeInputUntil = now + 0.35f;
                if (snap.TapGateLeft > TutorialHeal.MaxGateSeconds) _swallowTapsUntil = now + 0.45f;
                if (snap.GiftGateLeft > TutorialHeal.MaxGateSeconds) _suppressGiftUntil = now + 1f;
            }
            if ((fix & TutorFix.DropHomeLessons) != 0)
            {
                if (_hiveIntroLive)
                {
                    _hiveIntroLive = false;
                    _hiveIntroSaw = false;
                }
                // b131: a heal reset must not stamp the lesson as done (only a real tap does).
                NotePokerIntroLeft(false);
                NoteDailyIntroLeft(false);
                if (_bgLessonLive) EndBadgerLesson();
                _gloveVis = false;
            }
            if ((fix & TutorFix.ResetLeakedPause) != 0 && GamePause.Paused && !Ads.IsShowing && _tutorPause == 0)
                GamePause.Reset();
            if ((fix & TutorFix.ForceClearShow) != 0)
            {
                // b126: an ad hold nothing owns. Release the show, the audio hold and any stolen pause depth.
                Ads.ForceClear();
                if (_tutorPause == 0) GamePause.Reset();
                _orphanShowSince = -1f;
                if (_gift == GiftFace.Wait || _gift == GiftFace.Movie)
                {
                    _gift = GiftFace.None;
                    _busy = false;
                }
                _swallowTapsUntil = now + 0.45f;
                _suppressGiftUntil = now + 1f;
            }
            if ((fix & TutorFix.FinishGatedStep) != 0)
            {
                // Finish cleanly rather than hold taps behind a glove that cannot show.
                CompleteGatedStep(gate.Step);
                _gateBlindSince = -1f;
                _gloveVis = false;
            }
            }
            finally
            {
                RewardedGrant.UiBusy = heldBusy;
            }
        }

        // Same aim, arc restarted. The lesson flags stay. A suspension is not a tap.
        void FreshTutorGlove()
        {
            if (!TutorialStepActive()) return;
            GloveVeilReset();
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _tutorSeatOn = false;
        }

        void HoldTutorPause(bool hold)
        {
            if (hold)
            {
                if (_tutorPause != 0 || Ads.IsShowing) return;
                // Shared music duck: the bed fades out over 0.6 s instead of cutting with the pause.
                MixDesk.TutorFreeze(true);
                GamePause.Push();
                GamePause.TutorHold = true;
                _tutorPause = 1;
                return;
            }
            ReleaseTutorPause();
        }

        // Restart and Home both leave the caption. The pause has to be gone
        // before SnapRound, or FlyOffAll waits forever and the seed is never copied.
        void ReleaseCaptionPause()
        {
            if (_ruleTip != RuleTip.None) DismissRuleTip();
            else ReleaseTutorPause();
        }

        void ReleaseTutorPause()
        {
            if (_tutorPause == 0) return;
            GamePause.Pop();
            GamePause.TutorHold = false;
            _tutorPause = 0;
            // The bed fades back up over 0.6 s (MixDesk follows the freeze state).
            MixDesk.TutorFreeze(false);
            // A solved board left by the scrap finishes now (also polled every idle frame).
            TrySolvedFinish();
        }

        // Glove, caption, and the completing tap stay alive while the garden is frozen.
        void TickPausedTutorial()
        {
            if (FirePlateTimedOut())
            {
                DismissPestIntro();
                return;
            }
            if (_pestCue == PestCueSparrow)
            {
                if (!PestCueAlive())
                {
                    PestIntroHide();
                    return;
                }
                // Watchdog: a frozen garden never waits on one lesson for long.
                _pestHeld += Mathf.Min(AdPause.UnscaledDelta, 0.1f);
                if (_pestHeld > PestHoldMax && !Ads.IsShowing)
                {
                    DismissPestIntro();
                    return;
                }
                ApplyPestCue();
            }
            else if (_pestCue == PestCueFire)
            {
                if (!PestCueAlive())
                {
                    PestIntroHide();
                    return;
                }
                ApplyPestCue();
            }
            else _pestHeld = 0f;
            if (_ruleTip != RuleTip.None)
            {
                RuleTipPausedTick();
                return;
            }
            if (Ads.IsShowing) return;
            if (!Pressed(out var screen)) return;
            if (GardenHudAct(screen)) return;
            if (_pestCue != 0)
            {
                PestIntroTap(screen);
                return;
            }
            if (_hiveLevelLive)
            {
                HudLayout(out _, out _, out _, out var restart, out var hive);
                hive = CornerAnchor.HiveStrawHit(CornerAnchor.HiveAlignedDraw(hive, restart));
                var gui = new Vector2(screen.x, PhoneArea.H - screen.y);
                if (hive.Contains(gui)) OpenLevelHive();
            }
        }

        // First real collect, lesson not stamped, not a pre-stamp album.
        bool HiveLessonOwed()
        {
            return Hive.Collected && !Hive.LegacyAdopted && PlayerPrefs.GetInt(CoachHiveKey, 0) == 0;
        }

        // Home rail, garden hive, and the album. Hidden until the lesson is on screen
        // or already stamped. A book that already has cards and is not waiting on that
        // lesson is shown and stamped, so a missed intro cannot hide it. The in-garden
        // skep still pops on the first collect so the visitor has a hive to fly to.
        bool HiveReachable()
        {
            if (PlayerPrefs.GetInt(CoachHiveKey, 0) == 0 && Hive.Found > 0 && !HiveLessonOwed())
                MarkHiveCoach();
            if (_hiveLevelLive || _hiveIntroLive) return true;
            if (_hiveIntro && !_hiveIntroLive) return false;
            if (PlayerPrefs.GetInt(CoachHiveKey, 0) != 0) return true;
            if (!_splash && Hive.Collected) return true;
            return false;
        }

        bool SplashHiveShown() => HiveReachable();

        // The corner hive is not drawn in the first garden. Layout tests have
        // no live app, so they take the centered seat too.
        public static bool GardenHiveOnScreen()
        {
            return _app != null && _app.HiveReachable();
        }

        // Clear middle of the splash: under the logo and the coin row, above the
        // play flower, inset from every rail button that shares that band.
        Rect SplashIntroBand(float s)
        {
            float flowerTop = FlowerPlayRect().y;
            float titleBottom = TopHud() + (56f * 2f + 4f) * s;
            float hudBottom = titleBottom;
            var coins = HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            if (coins.height > 1f) hudBottom = Mathf.Max(hudBottom, coins.yMax);
            var vip = SplashRailSeat(RailVip);
            if (vip.height > 1f) hudBottom = Mathf.Max(hudBottom, SplashNoAdsRibbon(vip).yMax);

            float margin = 14f * s;
            float y0 = hudBottom + margin;
            float y1 = flowerTop - margin - 12f;
            if (y1 < y0 + 64f * s)
            {
                y0 = titleBottom + 8f * s;
                y1 = Mathf.Max(y0 + 72f * s, flowerTop - 8f * s);
            }
            float h = Mathf.Min(176f * s, Mathf.Max(96f * s, y1 - y0));
            float y = y0;
            // Build 83 item 11b: home captions sit across the top, right under the title/HUD row.
            if (y + h > y1) y = Mathf.Max(8f, y1 - h);

            float left = Mathf.Max(18f * s, PhoneArea.Safe.xMin + 12f);
            float right = PhoneArea.W - Mathf.Max(18f * s, PhoneArea.W - PhoneArea.Safe.xMax + 12f);
            float pad = 12f * s;
            void Eat(Rect obstacle, bool fromLeft)
            {
                if (obstacle.width < 2f || obstacle.height < 2f) return;
                if (obstacle.yMax < y - 2f || obstacle.y > y + h + 2f) return;
                if (fromLeft) left = Mathf.Max(left, obstacle.xMax + pad);
                else right = Mathf.Min(right, obstacle.x - pad);
            }
            Eat(vip, true);
            Eat(SplashNoAdsRect(), true);
            Eat(SplashRailSeat(RailDaily), true);
            Eat(SplashDailyRect(), true);
            Eat(coins, false);
            Eat(SplashRailSeat(RailHive), false);
            Eat(SplashHiveRect(), false);
            Eat(SplashRailSeat(RailPoker), false);
            Eat(SplashPokerRect(), false);

            float span = right - left;
            float w = Mathf.Min(span, PhoneArea.W * 0.58f);
            if (w < 96f * s)
            {
                w = Mathf.Min(PhoneArea.W * 0.62f, PhoneArea.W - 36f * s);
                left = (PhoneArea.W - w) * 0.5f;
            }
            else left += (span - w) * 0.5f;
            return new Rect(left, y, w, h);
        }

        // The shared standard caption box for splash, poker, and album lessons. fontHi
        // lets a lesson ask for a bigger line (0 = standard). The caption fades in on
        // its own repaint, so a step whose glove is not ticking (poker hold, back) can
        // never sit at fade 0, which drew the grey text with only its outline.
        // pin seats the plate exactly at r: no glove-avoidance re-seat, no latch. Used when
        // the spot is a rule (the poker hold line stays above the cards).
        // platePad: per-side plate grow from a caption anchor (AnchoredCaptionBox).
        void DrawSplashIntroLine(string line, Rect r, float s, int fontHi = 0, bool pin = false, Vector2 platePad = default, bool opaque = false)
        {
            if (CoachResetHolds()) return;
            if (GuiPaint())
                _coachFade = Mathf.Min(1f, _coachFade + AdPause.UnscaledDelta / TipPill.FadeIn);
            int hi = fontHi > 0 ? fontHi : Mathf.Max(18, Mathf.RoundToInt(34f * s));
            var seat = pin ? r : SeatTutorialCaption(line, s, r.y, r.width, r.height, r.y, r.x);
            if (_capSpot == null) CapSpot("home.intro");
            PaintCoachCaption(line, seat, s, 12, hi, platePad, opaque);
        }

        // Measures a caption to its longest line at the biggest font in [floor, hi] that
        // fits maxW. Returns a rect at the origin (w, h). Shared by the poker intro box.
        Rect FitCaptionBox(string line, float maxW, int hi, int floor)
        {
            // Captions are static once a step starts, so the measure is cached per
            // (line, width, size range). The shared cache also serves DailyIntroBox.
            if (CaptionFitHit(CapFitBox, line, maxW, hi, floor, out var hitSize))
                return new Rect(0f, 0f, hitSize.x, hitSize.y);
            var fitted = MeasureCaptionBox(line, maxW, hi, floor);
            CaptionFitStore(CapFitBox, line, maxW, hi, floor, new Vector2(fitted.width, fitted.height));
            return fitted;
        }

        // ---- shared caption measure cache ----
        // One small LRU for every measured tutorial plate. CalcSize/CalcHeight on the
        // same static sentence ran every OnGUI pass (Layout and Repaint) for the poker,
        // hive, badger, pest and daily lessons; now a step measures once.
        const int CapFitBox = 0;
        const int CapFitDaily = 1;
        const int CapFitSlots = 10;
        static readonly string[] _capFitLine = new string[CapFitSlots];
        static readonly int[] _capFitKind = new int[CapFitSlots];
        static readonly float[] _capFitMaxW = new float[CapFitSlots];
        static readonly int[] _capFitHi = new int[CapFitSlots];
        static readonly int[] _capFitFloor = new int[CapFitSlots];
        static readonly Vector2[] _capFitSize = new Vector2[CapFitSlots];
        static readonly int[] _capFitUse = new int[CapFitSlots];
        static int _capFitSerial;
        static int _capFitFont = int.MinValue;

        static bool CaptionFitHit(int kind, string line, float maxW, int hi, int floor, out Vector2 size)
        {
            size = default;
            if (line == null) return false;
            // A font swap (skin change) drops every entry.
            var font = CoachLineStyle().font;
            int fontId = font != null ? font.GetInstanceID() : 0;
            if (fontId != _capFitFont)
            {
                _capFitFont = fontId;
                for (int i = 0; i < CapFitSlots; i++) _capFitLine[i] = null;
                return false;
            }
            for (int i = 0; i < CapFitSlots; i++)
            {
                if (_capFitLine[i] == null || _capFitKind[i] != kind) continue;
                if (_capFitHi[i] != hi || _capFitFloor[i] != floor) continue;
                if (Mathf.Abs(_capFitMaxW[i] - maxW) > 0.01f) continue;
                if (!string.Equals(_capFitLine[i], line)) continue;
                _capFitUse[i] = ++_capFitSerial;
                size = _capFitSize[i];
                return true;
            }
            return false;
        }

        static void CaptionFitStore(int kind, string line, float maxW, int hi, int floor, Vector2 size)
        {
            if (line == null) return;
            int slot = 0;
            int oldest = int.MaxValue;
            for (int i = 0; i < CapFitSlots; i++)
            {
                if (_capFitLine[i] == null) { slot = i; break; }
                if (_capFitUse[i] < oldest)
                {
                    oldest = _capFitUse[i];
                    slot = i;
                }
            }
            _capFitLine[slot] = line;
            _capFitKind[slot] = kind;
            _capFitMaxW[slot] = maxW;
            _capFitHi[slot] = hi;
            _capFitFloor[slot] = floor;
            _capFitSize[slot] = size;
            _capFitUse[slot] = ++_capFitSerial;
        }

        static Rect MeasureCaptionBox(string line, float maxW, int hi, int floor)
        {
            var st = CoachLineStyle();
            hi = CaptionPx(hi);
            floor = CaptionPx(floor);
            // A long one-line sentence is measured as two balanced lines, which is how
            // PaintCoachCaption wraps it. Otherwise it would shrink to fit one row.
            string measured = line.IndexOf('\n') > 0 ? line : BalanceTwoLines(line);
            int br = measured.IndexOf('\n');
            string top = br > 0 ? measured.Substring(0, br) : measured;
            string bot = br > 0 ? measured.Substring(br + 1) : measured;
            float w = maxW;
            float h = 32f;
            for (int fs = hi; fs >= floor; fs--)
            {
                st.fontSize = fs;
                BindFit(st, top, false);
                _fitScratch.fontSize = fs;
                float wa = _fitScratch.CalcSize(_fitContent).x;
                BindFit(st, bot, false);
                _fitScratch.fontSize = fs;
                float wb = _fitScratch.CalcSize(_fitContent).x;
                float need = (wa > wb ? wa : wb) + 8f;
                if (need > maxW && fs > floor) continue;
                float useW = need > maxW ? maxW : need;
                if (useW < 8f) useW = 8f;
                BindFit(st, line, true);
                _fitScratch.fontSize = fs;
                float th = _fitScratch.CalcHeight(_fitContent, useW);
                BindFit(st, top, false);
                _fitScratch.fontSize = fs;
                // As many rows as the lines asked for (2 for the poker plate, 4 for a pest).
                int rows = 1;
                for (int ci = 0; ci < measured.Length; ci++)
                    if (measured[ci] == '\n') rows++;
                float two = _fitScratch.CalcSize(_fitContent).y * rows;
                if (th > two + 1f) th = two;
                w = useW;
                h = th > 1f ? th : 1f;
                break;
            }
            return new Rect(0f, 0f, w, h);
        }

        // Splits a long sentence at the space nearest its middle. Short or break-free
        // text comes back unchanged.
        static string BalanceTwoLines(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 26) return line;
            int mid = line.Length / 2;
            int best = -1;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] != ' ') continue;
                if (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid)) best = i;
            }
            if (best <= 0 || best >= line.Length - 1) return line;
            return line.Substring(0, best) + "\n" + line.Substring(best + 1);
        }

        // The hive step uses the same seat as the poker step: over the LEVEL button,
        // which is fine here because the glove is driving the player to the rail.
        Rect HiveHomeCaption(float s) => AnchoredCaptionBox(HiveHomeLine, s, CaptionAnchor.CoverDiscLettering, out _);

        // One line, under the Watch flower so the plate clears the button base.
        static Rect AdHandCaptionRect(float s)
        {
            GiftCardLayout(s, out _, out var flower);
            float w = Mathf.Min(StandardPopupWidth(s), PhoneArea.W - 24f);
            float h = 56f * s;
            float below = flower.yMax;
            return PlacePopupTutorCaption(s, w, h, below, flower);
        }

        void DrawHiveIntro(float s)
        {
            if (!_hiveIntroLive) return;
            DrawAnchoredIntroLine(HiveHomeLine, s, CaptionAnchor.CoverDiscLettering);
            DrawTutorOverlay(s);
        }

        // Daily, then hive, then poker. The rail samples a hidden slot until this turn.
        void TickPokerIntro()
        {
            bool live = SplashPokerTurn();
            if (!live)
            {
                if (_pokerIntroLive && HoldLiveLesson()) return;
                bool was = _pokerIntroLive;
                _pokerIntroLive = false;
                if (was)
                {
                    _gloveVis = false;
                    DropGlovePress();
                }
                return;
            }
            if (!_pokerIntroLive)
            {
                _gloveReady = false;
                _coachFade = 0f;
                if (PokerUnlock.BeginMoment())
                {
                    _pokerMomentT0 = AdPause.Unscaled;
                    Sfx.BeeFound();
                }
            }
            _pokerIntroLive = true;
            _pokerIntroSaw = true;
            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
        }

        void MarkPokerCoach()
        {
            if (PlayerPrefs.GetInt(CoachPokerKey, 0) != 0) return;
            PlayerPrefs.SetInt(CoachPokerKey, 1);
            PlayerPrefs.Save();
            PokerUnlock.EndFresh();
        }

        void ArmPokerIntro()
        {
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerIntroSaw = false;
            if (LevelData.NextPlay < 1) return;
            if (!PokerUnlock.Unlocked) return;
            if (PlayerPrefs.GetInt(CoachPokerKey, 0) != 0) return;
            _pokerIntro = true;
            if (_dailyIntro || _hiveIntro) return;
            _gloveReady = false;
            _gloveVis = false;
            DropGlovePress();
            _coachFade = 0f;
            TickPokerIntro();
        }

        void DismissPokerIntro()
        {
            if (!_pokerIntro) return;
            if (_pokerIntroSaw) MarkPokerCoach();
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerIntroSaw = false;
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            _coachFade = 0f;
            NoteLessonDismiss(CoachStep.PokerIntro);
        }

        void NotePokerIntroLeft(bool markSeen = true)
        {
            if (markSeen && _pokerIntroSaw) MarkPokerCoach();
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerIntroSaw = false;
        }

        void DrawPokerIntro(float s)
        {
            if (!_pokerIntroLive) return;
            // Opaque plate. The painted band is the full-width coins tip under the glove path
            // (PokerCoinsBand). This box is only the measure seat the banner replaces.
            var pr = PokerIntroBox(s);
            CapSpot("home.poker");
            DrawSplashIntroLine(PokerIntroNow, pr, s, PokerIntroFontHi(s), true, default, true);
            DrawTutorOverlay(s);
        }

        // The rect DrawSplashIntroLine will paint for the coins line: same band PokerCoinsBand seats.
        Rect PokerIntroTipBand(float s, Rect seat)
        {
            var band = BannerRect("home.poker", PokerIntroNow, PhoneArea.W, PhoneArea.H, PhoneArea.Safe, seat, _pokerTitleBottom, false, s, out _, false);
            return PokerCoinsBand(band, PhoneArea.W, PhoneArea.H, PhoneArea.Safe, s);
        }

        // Poker intro caption: bigger than the standard line and seated over the LEVEL
        // button, so the player's eye (and tap) goes to Poker instead. Same shared
        // caption box; this only picks the size (PokerIntroFontHi) and the seat.
        int PokerIntroFontHi(float s) => Mathf.Max(24, Mathf.RoundToInt(46f * s * CaptionLayout.TextFit(PhoneArea.W, PhoneArea.H)));
        static int LessonFontHi(float s) => Mathf.RoundToInt(32f * s * CaptionLayout.TextFit(PhoneArea.W, PhoneArea.H));

        void ClearPokerIntroOffBird(ref Rect r, float s)
        {
            // The coins line used to sit on the home bird and its name tag.
            var bird = AvatarHomePoint();
            float icon = HomeAvatarIcon(s);
            if (icon < 8f) return;
            float top = bird.y - icon * 0.65f;
            float bot = bird.y + icon * 1.35f;
            if (r.yMax <= top + 2f || r.y >= bot - 2f) return;
            float below = bot + 8f * s;
            if (below + r.height < PhoneArea.H - 8f) r.y = below;
            else r.y = Mathf.Max(8f, top - r.height - 8f * s);
        }

        Rect PokerIntroBox(float s)
        {
            var r = AnchoredCaptionBox(PokerIntroNow, s, CaptionAnchor.CoverDiscLettering, out _);
            var disc = FlowerPlayRect();
            float railW = PhoneArea.W * 0.17f;
            float maxW = PhoneArea.W - railW * 2f;
            if (r.width > maxW) { r.x += (r.width - maxW) * 0.5f; r.width = maxW; }
            r.x = (PhoneArea.W - r.width) * 0.5f;
            if (disc.width > 2f) r.y = disc.yMin - r.height - 18f * s;
            float floorY = TopHud() + (56f * 2f + 4f) * s + 64f * s;
            // The line sits under the balance row, never on it.
            var rail = SettledRailIcon(PhoneArea.W, PhoneArea.H, PhoneArea.Safe, true, 0);
            if (rail.height > 2f)
            {
                var pad0 = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f);
                float under = rail.yMax + 6f + pad0.y;
                if (under > floorY) floorY = under;
            }
            if (r.y < floorY) r.y = floorY;
            ClearPokerIntroOffBird(ref r, s);
            var button = SplashPokerRect();
            var aim = GloveTargetAt(button, PokerGloveU, PokerGloveV);
            var hand = PokerPointHand(aim, s);
            var hang = CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f);
            float padX = hang.x + (_anchorPad.x > 0f ? _anchorPad.x : 0f);
            float padY = hang.y + (_anchorPad.y > 0f ? _anchorPad.y : 0f);
            // Tall phones: the open sky between the glove/button row and the drawn disc
            // fits the line at full width. Seat it there, not in a narrow column beside the hand.
            if (disc.width > 2f)
            {
                float discTop = FlowerDisc(disc, 0f).yMin;
                float rowBottom = Mathf.Max(hand.height > 2f ? hand.yMax : 0f, button.height > 2f ? button.yMax : 0f);
                // The snug plate pads with the shared BoxPad only (no disc-cover pad).
                float gapY = 6f * s;
                float belowY = rowBottom + gapY + hang.y;
                float room = discTop - gapY - hang.y - belowY;
                if (room >= r.height)
                {
                    // No rail buttons sit this low, so the line takes the screen width.
                    float edge = Mathf.Max(8f, PhoneArea.W * 0.06f) + hang.x;
                    r.x = edge;
                    r.width = PhoneArea.W - edge * 2f;
                    r.y = belowY + (room - r.height) * 0.5f;
                    ClearPokerIntroOffBird(ref r, s);
                    return r;
                }
            }
            // Never across the left rail (gift, VIP): narrow instead of sliding over it.
            return LiftPokerCaption(r, padX, padY, button, hand, floorY, 18f * s, railW);
        }

        // Landed poker glove: fingertip on the aim, body to the left, finger pointing right.
        public static Rect PokerPointHand(Vector2 aim, float s)
        {
            if (s < 0.2f) s = 0.2f;
            return GloveBody(aim, ClampUpright(true), s, true);
        }

        // The poker line shares a row with the rail button. Lift the plate above
        // that row and above the hand that reaches in from the left.
        public static Rect LiftPokerCaption(Rect text, float padX, float padY, Rect button, Rect hand, float floorY, float gap, float minX = 8f)
        {
            if (text.width < 2f || text.height < 2f) return text;
            if (padX < 0f) padX = 0f;
            if (padY < 0f) padY = 0f;
            if (gap < 0f) gap = 0f;
            if (minX < 0f) minX = 0f;
            var plate = new Rect(text.x - padX, text.y - padY, text.width + padX * 2f, text.height + padY * 2f);
            bool shareBtn = button.width > 2f && button.height > 2f
                && plate.yMax > button.yMin && button.yMax > plate.yMin;
            bool hitHand = hand.width > 2f && hand.height > 2f && plate.Overlaps(hand);
            if (!shareBtn && !hitHand) return text;
            float top = float.PositiveInfinity;
            if (shareBtn) top = button.yMin;
            if (hand.height > 2f && hand.yMin < top) top = hand.yMin;
            float y = top - gap - text.height - padY - 1f;
            if (y > text.y) y = text.y;
            if (y < floorY) y = floorY;
            text.y = y;
            // A floor under the coin row can pin the plate back onto the hand.
            // Move it left only by the overlap, and never across the left rail.
            // Width that is still on the hand is cut off the right edge.
            var seated = new Rect(text.x - padX, text.y - padY, text.width + padX * 2f, text.height + padY * 2f);
            float block = float.PositiveInfinity;
            if (button.width > 2f && button.height > 2f && seated.Overlaps(button))
                block = button.xMin;
            if (hand.width > 2f && hand.height > 2f && seated.Overlaps(hand) && hand.xMin < block)
                block = hand.xMin;
            if (block < float.PositiveInfinity)
            {
                float plateRightMax = block - gap;
                float plateLeft = text.x - padX;
                float plateRight = text.x + text.width + padX;
                if (plateRight > plateRightMax)
                {
                    float over = plateRight - plateRightMax;
                    float room = plateLeft - minX;
                    if (room < 0f) room = 0f;
                    float shift = over < room ? over : room;
                    text.x -= shift;
                    float still = over - shift;
                    if (still > 0.5f)
                    {
                        text.width -= still;
                        if (text.width < 80f) text.width = 80f;
                    }
                }
                plateLeft = text.x - padX;
                if (plateLeft < minX)
                {
                    text.x += minX - plateLeft;
                    float plateRightNow = text.x + text.width + padX;
                    if (plateRightNow > plateRightMax)
                    {
                        text.width -= plateRightNow - plateRightMax;
                        if (text.width < 80f) text.width = 80f;
                    }
                }
            }
            return text;
        }

        // Where a home step seats the shared measured plate (FitCaptionBox). The step names
        // an anchor; AnchoredCaptionBox owns the geometry, so no lesson carries an offset.
        enum CaptionAnchor
        {
            // Text box centered on the play flower (the seat before build 58).
            Default,
            // Plate covers the whole LEVEL N + difficulty stack on the play disc, a little
            // bigger than the standard plate, so no line is left half hidden.
            // Used by the hive and poker home steps.
            CoverDiscLettering,
        }

        // Cover plate: this much taller than the standard plate, the extra split evenly as
        // padding on every side. Same text box, same font.
        const float CoverPlateGrow = 1.12f;
        // The plate edge clears the lettering ink (outline included) by at least this
        // (reference px, times s). Build 59: 6 -> 10 so the rounded corners clear it too.
        const float CoverPlateMargin = 10f;

        // Set once per step: the first frame of a line measures and seats it, then every
        // frame reuses it. Only a new line, level label, or screen size re-measures.
        string _anchorLine;
        CaptionAnchor _anchorKind;
        int _anchorScreenW;
        int _anchorScreenH;
        int _anchorNext = -1;
#if UNITY_EDITOR
        string _anchorShotEase;
        int _anchorShotNumber;
#endif
        Rect _anchorSeat;
        Vector2 _anchorPad;

        // Static, pinned caption for a home step (no glove re-seat, no per-frame measure).
        // opaque: the step's plate is drawn at full alpha (per step, not global).
        void DrawAnchoredIntroLine(string line, float s, CaptionAnchor anchor, bool opaque = false)
        {
            var r = AnchoredCaptionBox(line, s, anchor, out var pad);
            CapSpot(line == PokerIntroLine || line == PokerUnlock.UnlockLine ? "home.poker" : "home.anchored");
            DrawSplashIntroLine(line, r, s, PokerIntroFontHi(s), true, pad, opaque);
        }

        // Shared by the hive and poker home steps. Returns the text box (what
        // PaintCoachCaption fits the font into); platePad is the extra plate per side.
        Rect AnchoredCaptionBox(string line, float s, CaptionAnchor anchor, out Vector2 platePad)
        {
            // Cheap key (no joke lookup per frame): the next level index decides the label.
            int next = LevelData.NextPlay;
            bool same = _anchorLine == line && _anchorKind == anchor
                && _anchorScreenW == PhoneArea.W && _anchorScreenH == PhoneArea.H
                && _anchorNext == next;
#if UNITY_EDITOR
            same = same && ReferenceEquals(_anchorShotEase, _shotEase) && _anchorShotNumber == _shotLevelNumber;
#endif
            if (same)
            {
                platePad = _anchorPad;
                return _anchorSeat;
            }
            HomeFlowerLabel(out string ease, out int number);
            float maxW = Mathf.Min(PhoneArea.W - 48f * s, PhoneArea.W * 0.86f);
            if (maxW < 80f * s) maxW = Mathf.Min(PhoneArea.W * 0.62f, PhoneArea.W - 36f * s);
            if (maxW < 8f) maxW = 8f;
            var fit = FitCaptionBox(line, maxW, PokerIntroFontHi(s), 16);
            float w = fit.width;
            float h = fit.height;
            var play = FlowerPlayRect();
            Rect r;
            platePad = Vector2.zero;
            if (anchor == CaptionAnchor.CoverDiscLettering)
            {
                var ink = FlowerLetteringInk(ease, number);
                // A held disc sinks its lettering by 3% of the flower (DrawPlayFlower's sink),
                // so the cover reaches that far down too.
                if (ink.height > 1f) ink.yMax += play.height * FlowerPressSink;
                var plate = CoachPanelRect(new Rect(0f, 0f, w, h));
                float m = CoverPlateMargin * s;
                float grow = plate.height * (CoverPlateGrow - 1f) * 0.5f;
                float padY = Mathf.Max(grow, (ink.height + m * 2f - plate.height) * 0.5f);
                float padX = Mathf.Max(grow, (ink.width + m * 2f - plate.width) * 0.5f);
                float roomX = (PhoneArea.W - 8f - plate.width) * 0.5f;
                if (padX > roomX) padX = roomX > 0f ? roomX : 0f;
                platePad = new Vector2(padX, padY);
                float cx = ink.width > 1f ? ink.center.x : play.center.x;
                float cy = ink.height > 1f ? ink.center.y : play.center.y;
                float x = cx - w * 0.5f;
                float y = cy - h * 0.5f;
                // Whole plate on screen.
                float ex = plate.width * 0.5f - w * 0.5f + padX;
                float ey = plate.height * 0.5f - h * 0.5f + padY;
                if (x - ex < 4f) x = 4f + ex;
                if (x + w + ex > PhoneArea.W - 4f) x = PhoneArea.W - 4f - ex - w;
                if (y + h + ey > PhoneArea.H - 4f) y = PhoneArea.H - 4f - ey - h;
                if (y - ey < 4f) y = 4f + ey;
                r = new Rect(x, y, w, h);
            }
            else
            {
                float x = play.center.x - w * 0.5f;
                float y = play.center.y - h * 0.5f;
                if (x < 4f) x = 4f;
                if (x + w > PhoneArea.W - 4f) x = PhoneArea.W - 4f - w;
                r = PlaceCaption(s, w, h, y - 8f * s);
                r.x = x;
            }
            _anchorLine = line;
            _anchorKind = anchor;
            _anchorScreenW = PhoneArea.W;
            _anchorScreenH = PhoneArea.H;
            _anchorNext = next;
#if UNITY_EDITOR
            _anchorShotEase = _shotEase;
            _anchorShotNumber = _shotLevelNumber;
#endif
            _anchorSeat = r;
            _anchorPad = platePad;
            return r;
        }

        // The label the splash flower shows (same source as the splash draw).
        void HomeFlowerLabel(out string ease, out int number)
        {
            int next = LevelData.NextPlay;
#if UNITY_EDITOR
            ease = _shotEase ?? LevelData.JokeEase(next);
            number = _shotLevelNumber > 0 ? _shotLevelNumber : next + 1;
#else
            ease = LevelData.JokeEase(next);
            number = next + 1;
#endif
        }

        // The LEVEL N + difficulty ink on the play disc at rest, in GUI pixels. Mirrors
        // DrawFlowerCaption's stack (as FlowerLevelTop does): LEVEL at its fitted size, the
        // joke at EaseSubtextPx with the same wrap and bottom clamp. OnGUI only (GUI.skin).
        // Measured once per step by AnchoredCaptionBox, not per frame.
        static Rect FlowerLetteringInk(string ease, int number)
        {
            var disc = FlowerDisc(FlowerPlayRect(), 0f);
            bool hasEase = !string.IsNullOrEmpty(ease);
            Rect lvR;
            Rect jokeR = default;
            TextAnchor lvAlign;
            if (hasEase)
            {
                float padX = disc.width * 0.04f;
                float stackH = disc.height * 0.56f;
                float stackY = disc.y + (disc.height - stackH) * 0.68f;
                float gap = disc.height * 0.005f;
                float lvH = stackH * 0.52f;
                float jokeH = stackH - lvH - gap;
                lvR = new Rect(disc.x + padX, stackY, disc.width - padX * 2f, lvH);
                jokeR = new Rect(disc.x + padX, stackY + lvH + gap, disc.width - padX * 2f, jokeH);
                lvAlign = TextAnchor.LowerCenter;
            }
            else
            {
                float padX = disc.width * 0.04f;
                float aloneH = disc.height * 0.55f;
                float aloneY = disc.y + (disc.height - aloneH) * 0.5f + disc.height * 0.018f;
                float aloneX = disc.x + padX + disc.width * 0.035f;
                lvR = new Rect(aloneX, aloneY, disc.width - padX * 2f - disc.width * 0.035f, aloneH);
                lvAlign = TextAnchor.MiddleCenter;
            }
            var lv = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = lvAlign,
                wordWrap = false
            };
            string level = "LEVEL " + number;
            bool quad = number >= 1000;
            bool triple = number >= 100;
            string fitProbe = level;
            if (!quad && (hasEase || triple)) fitProbe = "LEVEL 888";
            int lvHi = hasEase
                ? (quad ? 72 : (triple ? 64 : 84))
                : (quad ? 82 : (triple ? 78 : 96));
            lv.fontSize = FitFont(
                lv, fitProbe,
                lvR.width * (quad ? 0.98f : (triple ? 0.96f : 0.94f)),
                lvR.height * (hasEase ? 0.95f : 0.80f),
                quad ? 30 : (triple ? 26 : 30), lvHi);
            var lvInk = lv.CalcSize(new GUIContent(level));
            float lw = Mathf.Min(lvInk.x, lvR.width);
            float lh = Mathf.Min(lvInk.y, lvR.height);
            float ly = lvAlign == TextAnchor.LowerCenter ? lvR.yMax - lh : lvR.center.y - lh * 0.5f;
            // StampBannerText rings the glyphs with a black outline this thick on every side.
            float lvRing = BannerOutlinePx(lv.fontSize);
            var ink = new Rect(lvR.center.x - lw * 0.5f - lvRing, ly - lvRing, lw + lvRing * 2f, lh + lvRing * 2f);
            if (!hasEase) return ink;

            float s = DeviceFit.Ui();
            var joke = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.UpperCenter,
                wordWrap = false,
                fontSize = EaseSubtextPx(s)
            };
            var jc = new GUIContent(ease);
            float side = disc.width * 0.03f;
            float lineW = disc.width - side * 2f;
            if (lineW < jokeR.width) lineW = jokeR.width;
            var jInk = joke.CalcSize(jc);
            float textH = jInk.y;
            float textW = jInk.x;
            if (jInk.x > lineW)
            {
                joke.wordWrap = true;
                textH = joke.CalcHeight(jc, lineW);
                textW = lineW;
            }
            float y = jokeR.y;
            float bottom = disc.yMax - 2f;
            if (y + textH > bottom)
            {
                float minY = lvR.yMax + disc.height * 0.004f;
                float y2 = bottom - textH;
                if (y2 < minY) y2 = minY;
                if (y2 < y) y = y2;
            }
            float jokeRing = BannerOutlinePx(joke.fontSize);
            var jokeInk = new Rect(disc.center.x - textW * 0.5f - jokeRing, y - jokeRing, textW + jokeRing * 2f, textH + jokeRing * 2f);
            return Rect.MinMaxRect(
                Mathf.Min(ink.xMin, jokeInk.xMin),
                Mathf.Min(ink.yMin, jokeInk.yMin),
                Mathf.Max(ink.xMax, jokeInk.xMax),
                Mathf.Max(ink.yMax, jokeInk.yMax));
        }

        // First in the splash queue. Hive and poker stay pending until this one ends.
        // The gift stays hidden on a fresh level-1 unlock until this lesson is the
        // one on screen; an older save already shows the button.
        void TickDailyIntro()
        {
            bool live = SplashDailyTurn();
            if (!live)
            {
                if (_dailyIntroLive && HoldLiveLesson()) return;
                bool was = _dailyIntroLive;
                _dailyIntroLive = false;
                if (was)
                {
                    _gloveVis = false;
                    DropGlovePress();
                }
                return;
            }
            if (!_dailyIntroLive)
            {
                _gloveReady = false;
                _coachFade = 0f;
                _dailyGloveOnClaim = false;
                _glovePhase = 0f;
                _tapSent = false;
                // One count per home visit. A second ShowSplash must not arm it again.
                if (!_dailyResumedThisVisit)
                {
                    _chainDailyRuns++;
                    _dailyResumedThisVisit = true;
                }
            }
            _dailyIntroLive = true;
            _dailyIntroSaw = true;
            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
        }

        void MarkDailyCoach()
        {
            if (PlayerPrefs.GetInt(CoachDailyKey, 0) != 0) return;
            PlayerPrefs.SetInt(CoachDailyKey, 1);
            PlayerPrefs.Save();
        }

        void ArmDailyIntro()
        {
            _dailyIntro = false;
            _dailyIntroLive = false;
            _dailyIntroSaw = false;
            _dailyGloveOnClaim = false;
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive) return;
#endif
            if (LevelData.NextPlay < 1 && !DailyChainOwed()) return;
            if (PlayerPrefs.GetInt(CoachDailyKey, 0) != 0) return;
            _dailyIntro = true;
            _gloveReady = false;
            _gloveVis = false;
            DropGlovePress();
            _coachFade = 0f;
            TickDailyIntro();
        }

        void DismissDailyIntro()
        {
            if (!_dailyIntro) return;
            var step = (_dailyOpen || _dailyGloveOnClaim) ? CoachStep.DailyClaim : CoachStep.DailyRail;
            if (_dailyIntroSaw) MarkDailyCoach();
            _dailyIntro = false;
            _dailyIntroLive = false;
            _dailyIntroSaw = false;
            _dailyGloveOnClaim = false;
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            _coachFade = 0f;
            NoteLessonDismiss(step);
        }

        // markSeen is retained so a heal and a Play leave share one method. Neither
        // finished Tap Daily. Only DismissDailyIntro writes the pref, so the lesson
        // is back on the next home visit.
        void NoteDailyIntroLeft(bool markSeen = true)
        {
            if (markSeen) { }
            _dailyIntro = false;
            _dailyIntroLive = false;
            _dailyIntroSaw = false;
            _dailyGloveOnClaim = false;
            _dailyOpen = false;
        }

        void DrawDailyIntro(float s)
        {
            if (!_dailyIntroLive || _dailyOpen || _dailyAskOpen) return;
            CapSpot("home.daily");
            DrawSplashIntroLine(DailyIntroLine, DailyIntroBox(s), s);
            DrawTutorOverlay(s);
        }

        // Two lines, width of the longer line, height of that wrap. No spare row under the words.
        Rect DailyIntroBox(float s)
        {
            var band = SplashIntroBand(s);
            int hi = CaptionPx(Mathf.Max(18, Mathf.RoundToInt(34f * s)));
            // b131: never wider than the safe text width, so narrow iPhones keep the plate off the glass edge.
            float maxW = AdoptResume.DailyCaptionMaxWidth(band.width > 48f ? band.width : Mathf.Min(PhoneArea.W * 0.72f, 420f * s), PhoneArea.W, PhoneArea.H);
            // Floor 16 is in the key; the 32*s fallback height only matters on a miss.
            if (!CaptionFitHit(CapFitDaily, DailyIntroLine, maxW, hi, 16, out var size))
            {
                size = MeasureDailyIntro(maxW, hi, s);
                CaptionFitStore(CapFitDaily, DailyIntroLine, maxW, hi, 16, size);
            }
            float w = size.x;
            float h = size.y;
            float x = band.center.x - w * 0.5f;
            float y = band.center.y - h * 0.5f;
            if (x < 4f) x = 4f;
            return PlaceCaption(s, w, h, y - 8f * s);
        }

        Vector2 MeasureDailyIntro(float maxW, int hi, float s)
        {
            var st = CoachLineStyle();
            int br = DailyIntroLine.IndexOf('\n');
            string top = br > 0 ? DailyIntroLine.Substring(0, br) : DailyIntroLine;
            string bot = br > 0 ? DailyIntroLine.Substring(br + 1) : DailyIntroLine;
            float w = maxW;
            float h = 32f * s;
            for (int fs = hi; fs >= 16; fs--)
            {
                st.fontSize = fs;
                BindFit(st, top, false);
                _fitScratch.fontSize = fs;
                float wa = _fitScratch.CalcSize(_fitContent).x;
                BindFit(st, bot, false);
                _fitScratch.fontSize = fs;
                float wb = _fitScratch.CalcSize(_fitContent).x;
                float need = (wa > wb ? wa : wb) + 8f;
                if (need > maxW && fs > 16) continue;
                float useW = need > maxW ? maxW : need;
                if (useW < 8f) useW = 8f;
                BindFit(st, DailyIntroLine, true);
                _fitScratch.fontSize = fs;
                float th = _fitScratch.CalcHeight(_fitContent, useW);
                w = useW;
                h = th > 1f ? th : 1f;
                break;
            }
            return new Vector2(w, h);
        }

        // Claim sentence, under the whole pop-up so it misses the title and the
        // $10 tile. PlacePopupTutorCaption is the shared seat. The latch holds it.
        void DrawDailyClaimLine(float s)
        {
            // The pay and the exit own the screen. A full-alpha claim line would sit on the fade.
            if (DailyBonus.ClaimedToday || !_dailyIntroLive || !_dailyOpen || _dailyAskOpen || _dailyPayHold || _dailyCloseAt >= 0f) return;
            DailyLayout(s, out var card, out var flower, out var board, out float band);
            var frame = DailyFrameOuter(card, board, band);
            float x0 = Mathf.Min(frame.x, flower.x);
            float y0 = Mathf.Min(frame.y, flower.y);
            float x1 = Mathf.Max(frame.xMax, flower.xMax);
            float y1 = Mathf.Max(frame.yMax, flower.yMax);
            var block = new Rect(x0, y0, x1 - x0, y1 - y0);
            const string line = DailyClaimLine;
            float w = Mathf.Min(StandardPopupWidth(s) * 0.72f, 280f * s);
            float h = 48f * s;
            var r = PlacePopupTutorCaption(s, w, h, block.yMax, block);
            var play = FlowerPlayRect();
            if (play.width > 2f && r.Overlaps(play))
            {
                float gap = 10f * s;
                float y = block.y - gap - h;
                float floorY = CaptionFloorY(s);
                if (y < floorY) y = floorY;
                if (y + h <= block.y - 4f)
                    r = PlaceCaption(s, w, h, y - 8f * s);
            }
            CapSpot("daily.claim");
            DrawSplashIntroLine(line, r, s);
        }

        int FirstLeaf()
        {
            if (_board == null) return -1;
            for (int i = 0; i < _board.Branches.Count; i++)
            {
                var br = _board.Branches[i];
                if (br.Broken || br.Count == 0 || !br.TipLocked) continue;
                return i;
            }
            return -1;
        }

        // The caption is up. A reset parade is not a tap, and the restart button
        // suspends the step instead of finishing it.
        bool LeafCaptionLive()
        {
            if (!_leafIntro || _restarting || _splash || _won) return false;
            if (CoachResetHolds()) return false;
            return _cueLine == LeafIntroLine;
        }

        bool LeafRestartTap(Event e)
        {
            if (e == null) return false;
            if (e.type != EventType.MouseDown && e.type != EventType.MouseUp && e.type != EventType.MouseDrag)
                return false;
            return RestartGui(PlayPointer.Gui(e));
        }

        bool RestartGui(Vector2 gui)
        {
            HudShaken(out var restart, out _);
            GardenCornerHits(restart, out _, out _, out var restartHit);
            return restartHit.width > 2f && restartHit.Contains(gui);
        }

        // Input System press (board, hud, stamp, a frozen board). Same decision as
        // the any-tap gate. The restart button is the parade, not a dismiss.
        // True when the caller must not also play the tap.
        bool NoteLeafTap(Vector2 screen)
        {
            if (!LeafCaptionLive()) return false;
            var gui = new Vector2(screen.x, PhoneArea.H - screen.y);
            if (RestartGui(gui)) return false;
            return FinishLessonTap(CoachStep.Leaf, false, false, DismissLeafIntro);
        }

        // Leaf and pest lessons share this. A tap already eaten this frame, or one
        // that just dismissed the lesson, does not also move a bird or pulse a stamp.
        bool EatGardenLessonTap(Vector2 screen)
        {
            if (CoachAteThisFrame()) return true;
            if (NoteLeafTap(screen)) return true;
            if (_pestCue != 0 && PestIntroTap(screen)) return true;
            if (_ruleTip != RuleTip.None && RuleTipTap(screen)) return true;
            return false;
        }

        // Leaves pop on after the garden is built. Hold the line until a cover is actually up,
        // so a reset landing cannot flash the plate before the foliage is there.
        bool LeafCoverReady(int b)
        {
            var branches = _garden.Branches;
            if (branches == null || (uint)b >= (uint)branches.Length || branches[b] == null || !branches[b].LeavesOn)
            {
                _leafSeen = 0f;
                return false;
            }
            _leafSeen += PlayClock.Delta;
            return _leafSeen >= 0.35f;
        }

        void ArmLeafIntro()
        {
            _leafIntro = false;
            if (_coach) return;
            if (PlayerPrefs.GetInt(CoachLeafKey, 0) != 0) return;
            if (FirstLeaf() < 0) return;
            _leafIntro = true;
            _leafSeen = 0f;
            _leafKeepOn = false;
            _leafSeatOn = false;
            _coachFade = 0f;
            _gloveReady = false;
            _gloveWiggle = 0f;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            HideLeafGlove();
        }

        // Tap, or a collect while the line is up. Marks the lesson seen.
        // The caller eats an informational tap. This only clears the lesson.
        void DismissLeafIntro()
        {
            if (!_leafIntro) return;
            _leafIntro = false;
            PestSchedule.SetTutorialPause(false);
            _leafSeen = 0f;
            _leafKeepOn = false;
            _leafSeatOn = false;
            if (PlayerPrefs.GetInt(CoachLeafKey, 0) == 0)
            {
                PlayerPrefs.SetInt(CoachLeafKey, 1);
                PlayerPrefs.Save();
            }
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueLine = null;
            _cueSpoken = null;
            _cueBranch = -1;
            _tutorSeatOn = false;
            _gloveVis = false;
            _gloveReady = false;
            HideLeafGlove();
            CoachHideGlow();
            CoachHideRipples();
            NoteLessonDismiss(CoachStep.Leaf);
        }

        void LeafIntroAdvance()
        {
            if (SeasonReveal.HoldsPlay) return;
            if (_won || _restarting || _gift != GiftFace.None || _levelHive)
            {
                _cueHand = false;
                _gloveVis = false;
                DropGlovePress();
                _leafKeepOn = false;
                CoachHideGlow();
                return;
            }
            int b = FirstLeaf();
            if (b < 0)
            {
                DismissLeafIntro();
                return;
            }
            if (!LeafCoverReady(b))
            {
                // No plate until the foliage is up, and no latched seat from the parade.
                _cueHand = false;
                _cueLine = null;
                _coachFade = 0f;
                _tutorSeatOn = false;
                _leafSeatOn = false;
                _gloveVis = false;
                DropGlovePress();
                _cueBranch = b;
                _leafKeepOn = false;
                HideLeafGlove();
                CoachHideGlow();
                return;
            }
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueBranch = b;
            CueLine(LeafIntroLine);
            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
        }

        void HideLeafGlove()
        {
            if (_gloveVis || _gloveAlpha > 0.03f
                || _gloveAct == TutorGloveAct.Live
                || _gloveAct == TutorGloveAct.Reappear
                || _gloveAct == TutorGloveAct.FadeOutOnTap)
                GloveVeilReset();
            _gloveVis = false;
            DropGlovePress();
            _cueHolePx = 0f;
        }

        // Glow on the first leafy branch. No hand, no ripple, no dim hole.
        void PlaceLeafGlow()
        {
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueHolePx = 0f;
            if (_cueLine != LeafIntroLine)
            {
                HideLeafGlove();
                _leafKeepOn = false;
                CoachHideGlow();
                return;
            }
            if (!CoachView(out var view) || _garden.Cam == null)
            {
                HideLeafGlove();
                _leafKeepOn = false;
                CoachHideGlow();
                return;
            }
            CoachFocus(view, out var aim, out var glow, out float dx, out float dy);
            var cam = _garden.Cam;
            _cueAimWorld = aim;
            var screen = cam.WorldToScreenPoint(aim);
            if (screen.z >= 0f)
                _cueAimGui = new Vector2(screen.x, PhoneArea.H - screen.y);
            NoteLeafKeep(cam);
            ShowCoachGlow(glow, dx, dy);
            // b87: the first leaves intro also shows the glove on the leafy branch
            // (it was caption + glow only, so a fresh stage never showed a hand).
            if (screen.z >= 0f)
                GardenGlove(_cueAimGui, PlayClock.Delta, DeviceFit.Ui(), null);
        }

        // Union of every leafy branch (wood, birds, and the leaf curtain), in GUI space.
        void NoteLeafKeep(Camera cam)
        {
            _leafKeepOn = false;
            if (cam == null || _board == null || _garden.Branches == null) return;
            bool any = false;
            Bounds world = default;
            int n = _board.Branches.Count;
            if (n > _garden.Branches.Length) n = _garden.Branches.Length;
            for (int i = 0; i < n; i++)
            {
                var st = _board.Branches[i];
                if (st.Broken || st.Count == 0 || !st.TipLocked) continue;
                var view = _garden.Branches[i];
                if (view == null) continue;
                if (view.Wood != null && view.Wood.enabled && view.Wood.gameObject.activeInHierarchy)
                    TakeLeafBounds(view.Wood.bounds, ref any, ref world);
                var birds = view.Birds;
                for (int b = 0; b < birds.Length; b++)
                {
                    var sr = birds[b];
                    if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                    TakeLeafBounds(sr.bounds, ref any, ref world);
                }
                _leafMark.Clear();
                view.AppendLeaves(_leafMark);
                for (int k = 0; k < _leafMark.Count; k++)
                {
                    var sr = _leafMark[k];
                    if (sr == null || !sr.enabled) continue;
                    TakeLeafBounds(sr.bounds, ref any, ref world);
                }
            }
            if (!any) return;
            if (!ProjectGui(cam, world, 18f, out var box)) return;
            _leafKeep = box;
            _leafKeepOn = true;
        }

        static void TakeLeafBounds(Bounds b, ref bool any, ref Bounds world)
        {
            if (b.size.sqrMagnitude < 0.0001f) return;
            if (!any)
            {
                world = b;
                any = true;
                return;
            }
            world.Encapsulate(b);
        }

        // Level-1 coach, hive lesson, poker lesson, leaf lesson, gift, and ads keep the stage.
        bool PestStageFree()
        {
            if (SeasonReveal.HoldsPlay) return false;
            if (_splash || _board == null || _garden.Cam == null) return false;
            if (_restarting || _won || _frozen || _gift != GiftFace.None) return false;
            if (_coach || _leafIntro || _adHand || _levelHive) return false;
            if (_hiveIntro || _hiveIntroLive || _hiveLevelLive || _pokerIntro || _pokerIntroLive) return false;
            if (_dailyIntro || _dailyIntroLive) return false;
            if (PlayClock.Now < _coachGiftUntil) return false;
            return true;
        }

        void PestIntroHide()
        {
            ReleaseTutorPause();
            if (_pestCue == 0) return;
            _pestCue = 0;
            _pestCueUntil = 0f;
            _firePlateUntil = -1f;
            _pestSlot = -1;
            _cueHand = false;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueLine = null;
            _cueBranch = -1;
            _gloveVis = false;
            DropGlovePress();
            _gloveReady = false;
            _cueHolePx = 0f;
            CoachHideGlow();
            CoachHideRipples();
        }

        // True while a pest line is up. Caller skips CoachRelease so the tap ripples stay.
        bool PestIntroAdvance()
        {
            if (_pestCue == PestCueSparrow || _pestCue == PestCueOstrich)
            {
                if (!PestCueAlive())
                {
                    PestIntroHide();
                    return false;
                }
                ApplyPestCue();
                return true;
            }
            if (_pestCue == PestCueFire && !PestCueAlive())
            {
                // The garden changed under the lesson. Not seen: it re-arms at the next strike.
                PestIntroHide();
                return false;
            }
            if (_pestCue != 0)
            {
                if (!PestCueAlive() || PlayClock.Now >= _pestCueUntil || FirePlateTimedOut())
                {
                    DismissPestIntro();
                    return false;
                }
                ApplyPestCue();
                return true;
            }
            if (PlayClock.Now < _pestNext) return false;
            if (FireDue())
            {
                BeginPestCue(PestCueFire);
                return true;
            }
            if (OstrichDue())
            {
                BeginPestCue(PestCueOstrich);
                return true;
            }
            if (SparrowDue())
            {
                BeginPestCue(PestCueSparrow);
                return true;
            }
            if (HawkDue())
            {
                BeginPestCue(PestCueHawk);
                return true;
            }
            if (BeeDue())
            {
                BeginPestCue(PestCueBee);
                return true;
            }
            return false;
        }

        // First garden that still has bees. Not a level number: Dawn Garden can
        // strip same-color hides, so the board is the check.
        bool BeeDue()
        {
            if (PlayerPrefs.GetInt(CoachBeeKey, 0) != 0) return false;
            if (SparrowDue() || HawkDue()) return false;
            if (PlayerPrefs.GetInt(CoachSparrowKey, 0) == 0 && SparrowView.Live != null) return false;
            var hawk = HawkView.Live;
            if (PlayerPrefs.GetInt(CoachHawkKey, 0) == 0 && hawk != null && hawk.IsBlocking && !hawk.InScrap) return false;
            return BoardHasBees();
        }

        bool SparrowDue()
        {
            if (PlayerPrefs.GetInt(CoachSparrowKey, 0) != 0) return false;
            var s = SparrowView.Live;
            return s != null && s.IsBlocking && s.Settled && !s.InScrap;
        }

        // Hold the hawk while an unseen sparrow is still in the garden, and while
        // the sparrow line's gap has not elapsed. One line at a time.
        bool HawkDue()
        {
            if (PlayerPrefs.GetInt(CoachHawkKey, 0) != 0) return false;
            if (PlayClock.Now < _pestNext) return false;
            if (PlayerPrefs.GetInt(CoachSparrowKey, 0) == 0 && SparrowView.Live != null) return false;
            if (SparrowDue()) return false;
            var h = HawkView.Live;
            return h != null && h.IsBlocking && h.Settled && !h.InScrap;
        }

        bool OstrichDue()
        {
            if (PlayerPrefs.GetInt(CoachOstrichKey, 0) != 0) return false;
            var mark = _garden.Ostrich;
            if (mark == null || !mark.Settled || !mark.OnStage) return false;
            return _board != null && _board.Ostrich != null && _board.Ostrich.Alive;
        }

        bool PestCueAlive()
        {
            if (_pestCue == PestCueSparrow) return SparrowView.Live != null;
            if (_pestCue == PestCueHawk) return HawkView.Live != null;
            if (_pestCue == PestCueBee) return BoardHasBees();
            if (_pestCue == PestCueOstrich) return OstrichDue() || (_garden.Ostrich != null && _garden.Ostrich.OnStage);
            if (_pestCue == PestCueFire) return FireCueAlive();
            return false;
        }

        float _pestHeld;
        const float PestHoldMax = 30f;

        void BeginPestCue(int kind)
        {
            _pestHeld = 0f;
            _pestCue = kind;
            // Sparrow and ostrich wait on their subject. Bee and lightning start
            // BeePlateSeconds on GateNow here, when the plate is shown. PlayClock
            // still records that span for the unpaused tick, but it drops hitch
            // frames and the paused tick never reads it.
            _pestCueUntil = (kind == PestCueSparrow || kind == PestCueOstrich)
                ? float.PositiveInfinity
                : PlayClock.Now + (kind == PestCueBee || kind == PestCueFire ? BeePlateSeconds : PestCueSeconds);
            if (kind == PestCueBee || kind == PestCueFire)
                _firePlateUntil = GateNow + BeePlateSeconds;
            else
                _firePlateUntil = -1f;
            // The bee lesson does not freeze the garden. Sparrow and lightning do.
            // The ostrich lesson stays live and the shared veil gates the tap.
            if (kind == PestCueSparrow || kind == PestCueFire) HoldTutorPause(true);
            _coachFade = 0f;
            _gloveReady = false;
            _gloveWiggle = 0f;
            _glovePhase = 0f;
            _gloveDip = 0f;
            _tapSent = false;
            _gloveBranch = -1;
            _restVis = false;
            _coachGlowKick = 0f;
            _coachLineHeld = false;
            _pestSlot = -1;
            if (kind == PestCueSparrow && SparrowView.Live != null)
                _pestSlot = SparrowView.Live.BlockingSlot;
            else if (kind == PestCueHawk && HawkView.Live != null)
                _pestSlot = HawkView.Live.BlockingSlot;
            else if (kind == PestCueOstrich && _board != null && _board.Ostrich != null)
                _pestSlot = _board.Ostrich.BlockSlot;
            ApplyPestCue();
        }

        // True once the bee or lightning plate has been up for BeePlateSeconds of GateNow.
        // A rule tip shares the caption and the pause. Dismissing under it would clear
        // that line and unfreeze the garden. The 8s still elapses; the plate leaves
        // on the first tick after the tip closes.
        bool FirePlateTimedOut() =>
            _ruleTip == RuleTip.None
            && (_pestCue == PestCueBee || _pestCue == PestCueFire)
            && _firePlateUntil >= 0f && GateNow >= _firePlateUntil;

        void ApplyPestCue()
        {
            _cueHand = true;
            _cueForce = false;
            _cueFreeze = false;
            _cueGift = false;
            _cueBranch = -1;
            _cueHolePx = 0f;
            string pestLine = SparrowIntroLine;
            if (_pestCue == PestCueHawk) pestLine = HawkIntroLine;
            else if (_pestCue == PestCueBee) pestLine = BeeIntroLine;
            else if (_pestCue == PestCueOstrich) pestLine = OstrichIntroLine;
            else if (_pestCue == PestCueFire) pestLine = FireIntroLine;
            CueLine(pestLine);
            // Plate and type share one fade. Bee used to snap to full so a hitch
            // could not show bare type before the wash. The pill paints both together.
            _coachFade = Mathf.Min(1f, _coachFade + PlayClock.Delta / TipPill.FadeIn);
        }

        void DismissPestIntro()
        {
            if (_pestCue == 0) return;
            if (_pestCue == PestCueSparrow) PlayerPrefs.SetInt(CoachSparrowKey, 1);
            else if (_pestCue == PestCueBee) PlayerPrefs.SetInt(CoachBeeKey, 1);
            else if (_pestCue == PestCueOstrich) PlayerPrefs.SetInt(CoachOstrichKey, 1);
            else if (_pestCue == PestCueFire) { PlayerPrefs.SetInt(CoachFireKey, 1); _fireArmed = false; }
            else PlayerPrefs.SetInt(CoachHawkKey, 1);
            PlayerPrefs.Save();
            var step = PestCoachStep();
            _pestNext = PlayClock.Now + PestCueGap;
            PestIntroHide();
            NoteLessonDismiss(step);
        }

        // True when this tap completed the lesson and must not also reach the board.
        // Informational pest lines advance on any tap immediately. The restart button
        // is exempt. A required pest would still need a hit on the animal.
        bool PestIntroTap(Vector2 screen)
        {
            if (_pestCue == 0) return false;
            var step = PestCoachStep();
            if (CoachTap.AnyTap(step))
            {
                var gui = new Vector2(screen.x, PhoneArea.H - screen.y);
                if (RestartGui(gui)) return false;
                return FinishLessonTap(step, false, false, DismissPestIntro);
            }
            var cam = _garden.Cam != null ? _garden.Cam : Camera.main;
            if (cam == null) return false;
            var world = (Vector2)cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            bool hit = false;
            if (_pestCue == PestCueSparrow && SparrowView.Live != null)
                hit = PestHit(SparrowView.Live.transform, world);
            else if (_pestCue == PestCueHawk && HawkView.Live != null)
                hit = PestHit(HawkView.Live.transform, world);
            else if (_pestCue == PestCueOstrich && _garden.Ostrich != null)
                hit = PestHit(_garden.Ostrich.Aim, world);
            else if (_pestCue == PestCueBee)
                hit = BeeTap(world);
            if (!hit) return FinishLessonTap(step, false, false, null);
            return FinishLessonTap(step, true, false, DismissPestIntro);
        }

        bool BeeAim(out Vector3 world)
        {
            world = default;
            var branches = _garden.Branches;
            if (branches == null) return false;
            for (int i = 0; i < branches.Length; i++)
            {
                if (branches[i] == null) continue;
                var swarm = branches[i].GetComponent<BeeSwarm>();
                if (swarm != null && swarm.TryAim(out world)) return true;
            }
            return false;
        }

        bool BeeTap(Vector2 world)
        {
            var branches = _garden.Branches;
            if (branches == null) return false;
            for (int i = 0; i < branches.Length; i++)
            {
                if (branches[i] == null) continue;
                var swarm = branches[i].GetComponent<BeeSwarm>();
                if (swarm != null && swarm.TryAim(out var aim) && PestHitAt(aim, world)) return true;
            }
            return false;
        }

        static bool PestHitAt(Vector3 aim, Vector2 world)
        {
            var p = (Vector2)aim;
            return (p - world).sqrMagnitude <= 1.35f * 1.35f;
        }

        static bool PestHit(Transform t, Vector2 world)
        {
            if (t == null) return false;
            if (((Vector2)t.position - world).sqrMagnitude <= 1.35f * 1.35f) return true;
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null || !sr.enabled || sr.sprite == null) return false;
            var b = sr.bounds;
            b.Expand(0.45f);
            return b.Contains(new Vector3(world.x, world.y, b.center.z));
        }

        Vector2 _fireArrowGui;
        bool _fireArrowOn;
        Vector2 _fireArrowTip;
        float _fireArrowH;

        // Painted with the tutorial overlay. CoachArrowAt tips the arrow at 35% of the
        // box height, so the box is seated to land that tip on the burned limb's center.
        void DrawFireArrow(float s)
        {
            if (!_fireArrowOn || _pestCue != PestCueFire) return;
            float k = Mathf.Clamp(s, 1f, 2f);
            float h = 100f * k;
            float tipDrop = Mathf.Min(h * 0.35f, 60f * k);
            var target = new Rect(_fireArrowGui.x - 40f * k, _fireArrowGui.y - tipDrop, 80f * k, h);
            float fieldW = PhoneArea.W > 2f ? PhoneArea.W : 402f;
            float fieldH = PhoneArea.H > 2f ? PhoneArea.H : 874f;
            var plate = FireLessonPlate(fieldW, fieldH, PhoneArea.Safe);
            var scorch = BurnMark.GuiRect(fieldW, fieldH, _fireAim);
            float scorchTop = scorch.height > 2f ? scorch.yMin : _fireArrowGui.y - 6f;
            FireLessonArrowPose(fieldW, fieldH, plate, _fireArrowGui, scorchTop, k, out _fireArrowTip, out _fireArrowH);
            CoachArrowAt(target, s);
        }

        // Tip stops short of the scorch. Height shrinks so the full arrow stays below the plate.
        public static void FireLessonArrowPose(float fieldW, float fieldH, Rect plate, Vector2 scorchCenter, float scorchTop, float k, out Vector2 tip, out float height)
        {
            if (k < 1f) k = 1f;
            float topMin = plate.yMax + 3f;
            float botMax = scorchTop - 4f;
            float span = Mathf.Max(16f, botMax - topMin);
            float bob = Mathf.Min(CoachArrowBobAmp * k, span * 0.12f);
            height = Mathf.Min(CoachArrowHeight * k, Mathf.Max(16f, span - bob * 2f));
            tip = new Vector2(scorchCenter.x, botMax - bob);
        }

        public static Rect FireLessonArrowRect(float fieldW, float fieldH, Rect safe, Vector2 scorchCenter, float scorchTop)
        {
            var plate = FireLessonPlate(fieldW, fieldH, safe);
            float k = Mathf.Clamp(DeviceFit.Ui(fieldW, fieldH), 1f, 2f);
            FireLessonArrowPose(fieldW, fieldH, plate, scorchCenter, scorchTop, k, out var tip, out float h);
            float span = Mathf.Max(16f, (scorchTop - 4f) - (plate.yMax + 3f));
            float bob = Mathf.Min(CoachArrowBobAmp * k, span * 0.12f);
            float hw = CoachArrowWidth * (h / CoachArrowHeight) * 0.5f + 3f;
            float top = tip.y - bob - h;
            float bot = tip.y + bob;
            return new Rect(tip.x - hw, top, hw * 2f, bot - top);
        }

        // Fire lesson only. Other pest cues keep the shared halo.
        public static bool FireCueUsesHalo => false;

        void PlacePestGlove(float dt)
        {
            _fireArrowOn = false;
            // Halo only. Hole stays under the dim threshold so the rest of the garden still takes taps.
            _cueHolePx = 0f;
            if (!PestAim(out var gui, out var world))
            {
                _gloveVis = false;
                DropGlovePress();
                CoachHideGlow();
                return;
            }
            // b113: the fire lesson uses the shared look-at ARROW (CoachArrowAt), never the glove. The glove state
            // stays hidden, so no hand is drawn and no focus-target tap leaks; any tap still just continues.
            // The shared pale halo stays off here so the scorch reads as burned wood, not a glow.
            if (_pestCue == PestCueFire)
            {
                _gloveVis = false;
                CoachHideGlow();
                _fireArrowGui = gui;
                _fireArrowOn = true;
                return;
            }
            CoachEnsureGlow();
            float pulse = 0.5f + 0.5f * Mathf.Sin(AdPause.Unscaled * (Mathf.PI * 2f / 1.35f));
            float breathe = 0.94f + 0.08f * pulse;
            float a = (0.40f + 0.28f * pulse) * _coachFade;
            if (a > 1f) a = 1f;
            _coachGlow.enabled = true;
            _coachGlow.transform.position = world;
            _coachGlow.transform.localScale = new Vector3(2.3f * breathe, 2.3f * breathe, 1f);
            _coachGlow.color = new Color(1f, 0.91f, 0.46f, a);
            float handS = DeviceFit.Ui();
            _glovePestKind = _pestCue;
            if (GardenGlove(gui, dt, handS, FnPestTap()))
            {
                _coachGlowKick = 1f;
                CoachSpawnRipple(world);
                _coachGlow.color = new Color(1f, 0.91f, 0.46f, Mathf.Min(1f, a + 0.35f * _coachFade));
            }
        }

        bool PestAim(out Vector2 gui, out Vector3 world)
        {
            gui = default;
            world = default;
            Transform body = null;
            int slot = _pestSlot;
            float perch = 0.35f;
            if (_pestCue == PestCueFire)
            {
                // The scorched limb. The point is stored, so it holds while the limb falls away.
                var camFire = _garden.Cam;
                if (camFire == null || !_fireArmed) return false;
                world = _fireAim;
                var spFire = camFire.WorldToScreenPoint(world);
                if (spFire.z < 0f) return false;
                gui = new Vector2(spFire.x, PhoneArea.H - spFire.y);
                return true;
            }
            if (_pestCue == PestCueSparrow && SparrowView.Live != null)
            {
                body = SparrowView.Live.transform;
                if (SparrowView.Live.BlockingSlot >= 0) slot = SparrowView.Live.BlockingSlot;
            }
            else if (_pestCue == PestCueHawk && HawkView.Live != null)
            {
                body = HawkView.Live.transform;
                if (HawkView.Live.BlockingSlot >= 0) slot = HawkView.Live.BlockingSlot;
                perch = 0.42f;
            }
            else if (_pestCue == PestCueOstrich && _garden.Ostrich != null && _garden.Ostrich.OnStage)
            {
                body = _garden.Ostrich.Aim;
                perch = 0.2f;
            }
            else if (_pestCue == PestCueBee && BeeAim(out var beeWorld))
            {
                world = beeWorld;
                var camBee = _garden.Cam;
                if (camBee == null) return false;
                var spBee = camBee.WorldToScreenPoint(world);
                if (spBee.z < 0f) return false;
                gui = new Vector2(spBee.x, PhoneArea.H - spBee.y);
                return true;
            }
            if (body != null)
            {
                world = body.position;
                var sr = body.GetComponent<SpriteRenderer>();
                if (sr != null && sr.enabled && sr.sprite != null)
                {
                    var b = sr.bounds;
                    // Body center. The hand sits off to the side and points in, so the palm stays off the pest.
                    world = new Vector3(b.center.x, b.center.y, b.center.z);
                }
            }
            else if (_garden.Feeders != null && (uint)slot < (uint)_garden.Feeders.Length && _garden.Feeders[slot] != null)
                world = _garden.Feeders[slot].Mouth + new Vector3(0f, perch, 0f);
            else
                return false;
            var cam = _garden.Cam;
            if (cam == null) return false;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return false;
            gui = new Vector2(sp.x, PhoneArea.H - sp.y);
            return true;
        }

        void AddPestBlock(float pad)
        {
            if (_pestCue == 0 || _blockN >= _blocks.Length) return;
            Transform body = null;
            if (_pestCue == PestCueSparrow && SparrowView.Live != null) body = SparrowView.Live.transform;
            else if (_pestCue == PestCueHawk && HawkView.Live != null) body = HawkView.Live.transform;
            else if (_pestCue == PestCueOstrich && _garden.Ostrich != null) body = _garden.Ostrich.Aim;
            if (body == null) return;
            var sr = body.GetComponent<SpriteRenderer>();
            var cam = _garden.Cam;
            if (sr == null || cam == null || sr.sprite == null) return;
            var b = sr.bounds;
            var a = cam.WorldToScreenPoint(new Vector3(b.min.x, b.max.y, 0f));
            var c = cam.WorldToScreenPoint(new Vector3(b.max.x, b.min.y, 0f));
            if (a.z < 0f && c.z < 0f) return;
            float x0 = (a.x < c.x ? a.x : c.x) - pad;
            float x1 = (a.x > c.x ? a.x : c.x) + pad;
            float y0 = PhoneArea.H - (a.y > c.y ? a.y : c.y) - pad;
            float y1 = PhoneArea.H - (a.y < c.y ? a.y : c.y) + pad;
            _blocks[_blockN].X0 = x0;
            _blocks[_blockN].Y0 = y0;
            _blocks[_blockN].X1 = x1;
            _blocks[_blockN].Y1 = y1;
            _blockN++;
        }

        // A COMBO wordmark already up is a keepout band for a caption seated now (the pest
        // intro freeze holds the wordmark on screen). Full safe width: the word is centred.
        void AddComboBlock(float pad)
        {
            if (_blocks == null || ComboLanes.Count == 0) return;
            var cam = _garden.Cam;
            if (cam == null) return;
            for (int i = 0; i < ComboLanes.Count && _blockN < _blocks.Length; i++)
            {
                var lane = ComboLanes[i];
                if (lane == null || !lane.Live) continue;
                var a = cam.WorldToScreenPoint(new Vector3(0f, lane.Max, 0f));
                var c = cam.WorldToScreenPoint(new Vector3(0f, lane.Min, 0f));
                if (a.z < 0f && c.z < 0f) continue;
                _blocks[_blockN].X0 = 0f;
                _blocks[_blockN].Y0 = PhoneArea.H - Mathf.Max(a.y, c.y) - pad;
                _blocks[_blockN].X1 = PhoneArea.W;
                _blocks[_blockN].Y1 = PhoneArea.H - Mathf.Min(a.y, c.y) + pad;
                _blockN++;
            }
        }

        void CoachEnsureRipples()
        {
            if (_ripples != null) return;
            _ripples = new SpriteRenderer[RipplePool];
            _rippleAge = new float[RipplePool];
            var spr = CoachRippleSprite();
            for (int i = 0; i < RipplePool; i++)
            {
                var go = new GameObject("CoachRipple");
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spr;
                sr.sortingOrder = 46;
                sr.enabled = false;
                _ripples[i] = sr;
            }
        }

        void CoachSpawnRipple(Vector3 world)
        {
            CoachEnsureRipples();
            int slot = -1;
            int oldest = 0;
            float oldestAge = -1f;
            for (int i = 0; i < _ripples.Length; i++)
            {
                var sr = _ripples[i];
                if (sr == null || !sr.enabled)
                {
                    slot = i;
                    break;
                }
                if (_rippleAge[i] > oldestAge)
                {
                    oldestAge = _rippleAge[i];
                    oldest = i;
                }
            }
            if (slot < 0) slot = oldest;
            var ripple = _ripples[slot];
            if (ripple == null) return;
            ripple.enabled = true;
            ripple.transform.position = new Vector3(world.x, world.y, 0f);
            ripple.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
            ripple.color = new Color(1f, 0.95f, 0.75f, 0.75f * Mathf.Clamp01(_coachFade));
            _rippleAge[slot] = 0f;
        }

        void CoachTickRipples(float dt)
        {
            if (_ripples == null) return;
            float fade = Mathf.Clamp01(_coachFade);
            for (int i = 0; i < _ripples.Length; i++)
            {
                var sr = _ripples[i];
                if (sr == null || !sr.enabled) continue;
                _rippleAge[i] += dt;
                float u = _rippleAge[i] / RippleLife;
                if (u >= 1f)
                {
                    sr.enabled = false;
                    continue;
                }
                float grow = 1f - (1f - u) * (1f - u);
                float span = Mathf.Lerp(0.28f, 1.20f, grow);
                sr.transform.localScale = new Vector3(span, span, 1f);
                float a = (1f - u) * (1f - u) * fade * 0.75f;
                sr.color = new Color(1f, 0.95f, 0.75f, a);
            }
        }

        void CoachHideRipples()
        {
            if (_ripples == null) return;
            for (int i = 0; i < _ripples.Length; i++)
                if (_ripples[i] != null) _ripples[i].enabled = false;
        }

        void CoachDestroyRipples()
        {
            if (_ripples == null) return;
            for (int i = 0; i < _ripples.Length; i++)
            {
                if (_ripples[i] != null)
                    Destroy(_ripples[i].gameObject);
            }
            _ripples = null;
            _rippleAge = null;
        }

        const int GloveW = 220;
        const int GloveH = 300;
        // Rest curl, then three presses. The step is about one screen pixel, so the bend eases.
        const int GloveCurlSteps = 4;
        const float GloveIndexBowRest = -14f;
        const float GloveIndexBowPress = -20f;

        static Texture2D[] _gloveCurls;
        static float[] _gloveBodyDist;
        static Color32[] _gloveRestPx;
        static float _gloveIndexBow = GloveIndexBowRest;
        static Texture2D _coachDim;
        static Sprite _coachGlowSpr;
        static Sprite _coachRipple;
        static float _gloveTipU = 0.39f, _gloveTipV = 0.87f;

        // Outer silhouette. Ends and radii stay put, so the index tip (GloveTip reach 24),
        // the pivot, and the texture span stay put. Bow is the peak sagitta in pixels, to
        // the left of base→tip. The index bow is negative so it arches over the other
        // fingers, flat at the tip. A press deepens that bow. The thumb arches inward.
        // The pinky root overlaps the palm and sits against the ring.
        struct CoachCap
        {
            public float X0, Y0, X1, Y1, R0, R1, Bow, Curl;
            public CoachCap(float x0, float y0, float x1, float y1, float r0, float r1, float bow = 0f, float curl = 0f)
            {
                X0 = x0;
                Y0 = y0;
                X1 = x1;
                Y1 = y1;
                R0 = r0;
                R1 = r1;
                Bow = bow;
                Curl = curl;
            }
        }

        static readonly CoachCap[] _coachCaps =
        {
            new CoachCap(68f, 38f, 152f, 38f, 38f, 38f),
            new CoachCap(88f, 66f, 138f, 104f, 42f, 42f),
            new CoachCap(116f, 94f, 116f, 94f, 40f, 40f),
            new CoachCap(78f, 100f, 26f, 158f, 26f, 27f, -7f, -1f),
            new CoachCap(176f, 104f, 204f, 164f, 17f, 14f, -2.4f, 1f),
            new CoachCap(156f, 110f, 166f, 158f, 21f, 20f, -6f, 1f),
            new CoachCap(128f, 114f, 134f, 180f, 23f, 22f, -8f, 1f),
            new CoachCap(98f, 116f, 88f, 236f, 26f, 24f, -14f, 2f)
        };

        static Texture2D CoachGloveTex()
        {
            var rest = CoachGloveCurl(0f);
            if (_gloveCurls == null) return rest;
            for (int i = 1; i < GloveCurlSteps; i++)
            {
                if (_gloveCurls[i] == null)
                    CoachGloveCurl(i / (float)(GloveCurlSteps - 1));
            }
            return rest;
        }

        // dip 0 is the resting point. dip 1 curls the index a little further over the other fingers.
        static Texture2D CoachGloveCurl(float dip)
        {
            if (_gloveCurls == null) _gloveCurls = new Texture2D[GloveCurlSteps];
            int step = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(dip) * (GloveCurlSteps - 1)), 0, GloveCurlSteps - 1);
            var cached = _gloveCurls[step];
            if (cached != null) return cached;
            if (step != 0 && _gloveRestPx == null)
            {
                CoachGloveCurl(0f);
                return CoachGloveCurl(dip);
            }
            EnsureGloveBody();
            _gloveIndexBow = Mathf.Lerp(GloveIndexBowRest, GloveIndexBowPress, step / (float)(GloveCurlSteps - 1));
            var tex = RasterCoachGlove(step == 0);
            _gloveCurls[step] = tex;
            GloveTip(98f, 116f, 88f, 236f, 13f, 11f, GloveW, GloveH);
            return tex;
        }

        static void EnsureGloveBody()
        {
            if (_gloveBodyDist != null) return;
            _gloveWarmBody = null;
            var body = new float[GloveW * GloveH];
            for (int y = 0; y < GloveH; y++)
            {
                int row = y * GloveW;
                float fy = y + 0.5f;
                for (int x = 0; x < GloveW; x++)
                    body[row + x] = GloveBodyRaw(x + 0.5f, fy);
            }
            _gloveBodyDist = body;
        }

        static Texture2D RasterCoachGlove(bool rest)
        {
            var px = new Color32[GloveW * GloveH];
            RasterGloveRows(px, rest, 0, GloveH);
            return FinishGloveTex(px, rest);
        }

        // Rows [y0, y1) of one glove pose. The whole-texture raster and the splash
        // warm-up both go through here, so a warmed glove is the same pixels.
        static void RasterGloveRows(Color32[] px, bool rest, int y0, int y1)
        {
            for (int y = y0; y < y1; y++)
            {
                int row = y * GloveW;
                float fy = y + 0.5f;
                for (int x = 0; x < GloveW; x++)
                {
                    if (!rest && GloveIndexFar(x + 0.5f, fy))
                        px[row + x] = _gloveRestPx[row + x];
                    else
                        px[row + x] = GlovePixel(x + 0.5f, fy);
                }
            }
        }

        static Texture2D FinishGloveTex(Color32[] px, bool rest)
        {
            var tex = new Texture2D(GloveW, GloveH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = rest ? "CoachGlove" : "CoachGloveCurl"
            };
            tex.SetPixels32(px);
            tex.Apply(false, false);
            if (rest) _gloveRestPx = px;
            return tex;
        }

        // ---- splash warm-up for the shared glove ----
        // The first glove used to raster the body field plus all four curl poses
        // (5 x 66k pixels) on the frame the hand first showed. The splash now does
        // it a band of rows per frame, in the same order and with the same functions.
        // A tutorial that starts first still gets the glove synchronously, as before.
        static float[] _gloveWarmBody;
        static Color32[] _gloveWarmPx;
        static int _gloveWarmFor = -1;
        static int _gloveWarmRow;

        public static bool GloveWarmDone
        {
            get
            {
                if (_gloveBodyDist == null || _gloveCurls == null) return false;
                for (int i = 0; i < GloveCurlSteps; i++)
                    if (_gloveCurls[i] == null) return false;
                return true;
            }
        }

        // Rasters up to `rows` rows of whatever the glove still needs. True while work remains.
        static bool GloveWarmRows(int rows)
        {
            if (rows < 1) rows = 1;
            if (_gloveBodyDist == null)
            {
                if (_gloveWarmBody == null)
                {
                    _gloveWarmBody = new float[GloveW * GloveH];
                    _gloveWarmRow = 0;
                }
                int end = Mathf.Min(GloveH, _gloveWarmRow + rows);
                for (int y = _gloveWarmRow; y < end; y++)
                {
                    int row = y * GloveW;
                    float fy = y + 0.5f;
                    for (int x = 0; x < GloveW; x++)
                        _gloveWarmBody[row + x] = GloveBodyRaw(x + 0.5f, fy);
                }
                _gloveWarmRow = end;
                if (end >= GloveH)
                {
                    _gloveBodyDist = _gloveWarmBody;
                    _gloveWarmBody = null;
                    _gloveWarmRow = 0;
                }
                return true;
            }
            if (_gloveCurls == null) _gloveCurls = new Texture2D[GloveCurlSteps];
            int step = -1;
            for (int i = 0; i < GloveCurlSteps; i++)
            {
                if (_gloveCurls[i] != null) continue;
                step = i;
                break;
            }
            if (step < 0)
            {
                _gloveWarmPx = null;
                _gloveWarmFor = -1;
                return false;
            }
            if (step != 0 && _gloveRestPx == null) step = 0;
            if (_gloveWarmPx == null || _gloveWarmFor != step)
            {
                _gloveWarmPx = new Color32[GloveW * GloveH];
                _gloveWarmFor = step;
                _gloveWarmRow = 0;
            }
            _gloveIndexBow = Mathf.Lerp(GloveIndexBowRest, GloveIndexBowPress, step / (float)(GloveCurlSteps - 1));
            int stop = Mathf.Min(GloveH, _gloveWarmRow + rows);
            RasterGloveRows(_gloveWarmPx, step == 0, _gloveWarmRow, stop);
            _gloveWarmRow = stop;
            if (stop >= GloveH)
            {
                _gloveCurls[step] = FinishGloveTex(_gloveWarmPx, step == 0);
                GloveTip(98f, 116f, 88f, 236f, 13f, 11f, GloveW, GloveH);
                _gloveWarmPx = null;
                _gloveWarmFor = -1;
                _gloveWarmRow = 0;
            }
            return true;
        }

        // A pixel the index never reaches, at rest or at full press, keeps the resting color.
        static bool GloveIndexFar(float x, float y)
        {
            float saved = _gloveIndexBow;
            bool far = GloveIndexDist(x, y, GloveIndexBowRest) > 24f
                && GloveIndexDist(x, y, GloveIndexBowPress) > 24f;
            _gloveIndexBow = saved;
            return far;
        }

        static float GloveIndexDist(float x, float y, float bow)
        {
            _gloveIndexBow = bow;
            return GloveCapDist(x, y, _coachCaps[7]);
        }

        static void GloveTip(float x0, float y0, float x1, float y1, float rad, float outline, float w, float h)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;
            float reach = rad + outline;
            _gloveTipU = (x1 + dx / len * reach) / w;
            _gloveTipV = (y1 + dy / len * reach) / h;
        }

        static Color32 GlovePixel(float x, float y)
        {
            float dist = GloveField(x, y);
            const float aa = 1.25f;
            float alpha = Mathf.Clamp01(0.5f - dist / aa);
            if (alpha <= 0f)
            {
                float sd = GloveField(x - 6f, y + 8f);
                if (sd >= -0.4f) return default;
                float sa = Mathf.Clamp01((-sd) / 14f);
                sa = sa * sa;
                if (sa < 0.04f) return default;
                return new Color32(48, 32, 22, GloveByte(sa * 78f));
            }
            float ow = Mathf.Lerp(5.6f, 4.0f, Mathf.SmoothStep(30f, 250f, y));
            float fillT = Mathf.Clamp01((-dist - ow) / aa + 0.5f);
            GloveFill(x, y, dist, out float fr, out float fg, out float fb);
            float rib = GloveRib(x, y, dist);
            if (rib > 0f)
            {
                fr = Mathf.Lerp(fr, 132f, rib);
                fg = Mathf.Lerp(fg, 86f, rib);
                fb = Mathf.Lerp(fb, 58f, rib);
            }
            return new Color32(
                GloveByte(Mathf.Lerp(90f, fr, fillT)),
                GloveByte(Mathf.Lerp(68f, fg, fillT)),
                GloveByte(Mathf.Lerp(52f, fb, fillT)),
                GloveByte(alpha * 255f));
        }

        static void GloveFill(float x, float y, float dist, out float r, out float g, out float b)
        {
            const float e = 1.35f;
            float nx = GloveField(x + e, y) - GloveField(x - e, y);
            float ny = GloveField(x, y + e) - GloveField(x, y - e);
            float mag = Mathf.Sqrt(nx * nx + ny * ny);
            if (mag < 1e-4f) mag = 1f;
            nx /= mag;
            ny /= mag;
            // Lower-right of each puff. The middle stays bright so it reads as round.
            float down = Mathf.Clamp01(-ny * 0.55f + nx * 0.85f);
            float depth = dist < 0f ? -dist : 0f;
            float rim = Mathf.Clamp01((18f - depth) / 13f);
            float puff = 0f;
            var caps = _coachCaps;
            for (int i = 3; i <= 7; i++)
            {
                GloveAxis(x, y, caps[i], out float cx, out float cy, out float rad);
                float rx = x - cx;
                float ry = y - cy;
                float side = Mathf.Sqrt(rx * rx + ry * ry);
                if (side > rad || side < 0.4f || rad < 0.5f) continue;
                float edge = side / rad;
                edge *= edge;
                float face = Mathf.Clamp01((-ry / side) * 0.70f + (rx / side) * 0.62f);
                float here = face * edge;
                if (here > puff) puff = here;
            }
            float shade = Mathf.Clamp01(down * rim * 0.85f + puff * 0.55f);
            float soft = 1f - shade * 0.62f;
            float warm = Mathf.SmoothStep(36f, 220f, y);
            r = Mathf.Lerp(168f, 228f, soft);
            g = Mathf.Lerp(118f, 196f, soft);
            b = Mathf.Lerp(86f, 158f, soft);
            r = Mathf.Lerp(r * 0.92f, r, warm);
            g = Mathf.Lerp(g * 0.78f, g, warm);
            b = Mathf.Lerp(b * 0.62f, b, warm);
            float hi = 0f;
            const float lx = -0.30f, ly = 0.95f;
            for (int i = 3; i <= 7; i++)
            {
                var tip = caps[i];
                float rad = tip.R1;
                float hx = tip.X1 + lx * rad * 0.26f;
                float hy = tip.Y1 + ly * rad * 0.20f;
                float dx = x - hx;
                float dy = y - hy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float spot = Mathf.Clamp01(1f - d / (rad * 0.50f));
                float core = Mathf.Clamp01(1f - d / (rad * 0.26f));
                spot = spot * 0.55f + core * core * 0.95f;
                if (spot > hi) hi = spot;
            }
            float px = (x - 104f) / 16f;
            float py = (y - 114f) / 11f;
            float palm = Mathf.Sqrt(px * px + py * py);
            float pad = Mathf.Clamp01(1f - palm);
            pad = pad * 0.5f + pad * pad * 0.7f;
            if (pad > hi) hi = pad;
            hi = Mathf.Clamp01(hi);
            r = Mathf.Lerp(r, 242f, hi * 0.42f);
            g = Mathf.Lerp(g, 220f, hi * 0.34f);
            b = Mathf.Lerp(b, 186f, hi * 0.22f);
        }

        static float GloveRib(float x, float y, float dist)
        {
            if (y > 68f || dist > -12f) return 0f;
            if (GloveCapDist(x, y, _coachCaps[0]) > -4f) return 0f;
            float best = 0f;
            float arc = (x - 110f) * (x - 110f) * 0.00085f;
            best = GloveBand(y, 30f - arc, 0.78f);
            float upper = GloveBand(y, 46f - arc, 0.62f);
            if (upper > best) best = upper;
            float lip = GloveBand(y, 64f - arc * 0.35f, 0.70f);
            if (lip > best) best = lip;
            return best;
        }

        static float GloveBand(float y, float ry, float amp)
        {
            float d = y - ry;
            if (d < 0f) d = -d;
            float band = Mathf.Clamp01(1f - d / 4.2f);
            band = band * band * (3f - 2f * band);
            return band * amp;
        }

        // Cuff, palm, and thumb blend together. Ring, middle, and pinky join that
        // mass; the pinky root overlaps it so the fill stays one piece. The index
        // joins last, and its bow is the press curl.
        static float GloveField(float x, float y)
        {
            return GloveSmin(SampleGloveBody(x, y), GloveCapDist(x, y, _coachCaps[7]), 11f);
        }

        static float GloveBodyRaw(float x, float y)
        {
            var c = _coachCaps;
            float body = GloveCapDist(x, y, c[0]);
            body = GloveSmin(body, GloveCapDist(x, y, c[1]), 16f);
            body = GloveSmin(body, GloveCapDist(x, y, c[2]), 14f);
            body = GloveSmin(body, GloveCapDist(x, y, c[3]), 13f);
            body = GloveSmin(body, GloveCapDist(x, y, c[4]), 11f);
            body = GloveSmin(body, GloveCapDist(x, y, c[5]), 11f);
            body = GloveSmin(body, GloveCapDist(x, y, c[6]), 11f);
            return body;
        }

        static float SampleGloveBody(float x, float y)
        {
            var body = _gloveBodyDist;
            if (body == null) return GloveBodyRaw(x, y);
            float fx = x - 0.5f;
            float fy = y - 0.5f;
            if (fx <= 0f || fy <= 0f || fx >= GloveW - 1f || fy >= GloveH - 1f)
                return GloveBodyRaw(x, y);
            int x0 = (int)fx;
            int y0 = (int)fy;
            float tx = fx - x0;
            float ty = fy - y0;
            int x1 = x0 + 1;
            int y1 = y0 + 1;
            float d00 = body[y0 * GloveW + x0];
            float d10 = body[y0 * GloveW + x1];
            float d01 = body[y1 * GloveW + x0];
            float d11 = body[y1 * GloveW + x1];
            return (d00 + (d10 - d00) * tx) * (1f - ty) + (d01 + (d11 - d01) * tx) * ty;
        }

        static float GloveSmin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static float GloveCapDist(float x, float y, CoachCap c)
        {
            GloveAxis(x, y, c, out float cx, out float cy, out float rad);
            float dx = x - cx;
            float dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - rad;
        }

        static void GloveAxis(float x, float y, CoachCap c, out float cx, out float cy, out float rad)
        {
            // Curl > 1.5 is the index. Its bow follows the press.
            if (c.Curl > 1.5f) c.Bow = _gloveIndexBow;
            float ax = c.X1 - c.X0;
            float ay = c.Y1 - c.Y0;
            float den = ax * ax + ay * ay;
            if (Mathf.Abs(c.Bow) < 0.01f || den < 0.0001f)
            {
                float t = den < 0.0001f ? 0f : ((x - c.X0) * ax + (y - c.Y0) * ay) / den;
                if (t < 0f) t = 0f;
                else if (t > 1f) t = 1f;
                rad = c.R0 + (c.R1 - c.R0) * t;
                cx = c.X0 + ax * t;
                cy = c.Y0 + ay * t;
                return;
            }
            float best = 0f;
            float bestD = 1e30f;
            for (int i = 0; i <= 8; i++)
            {
                float sample = i / 8f;
                GloveBowPoint(c, sample, out float sx, out float sy);
                float ddx = x - sx;
                float ddy = y - sy;
                float d = ddx * ddx + ddy * ddy;
                if (d < bestD)
                {
                    bestD = d;
                    best = sample;
                }
            }
            float t0 = best - 0.125f;
            float t1 = best + 0.125f;
            if (t0 < 0f) t0 = 0f;
            if (t1 > 1f) t1 = 1f;
            for (int i = 0; i < 8; i++)
            {
                float m0 = (2f * t0 + t1) / 3f;
                float m1 = (t0 + 2f * t1) / 3f;
                GloveBowPoint(c, m0, out float ax0, out float ay0);
                GloveBowPoint(c, m1, out float bx, out float by);
                float d0 = (x - ax0) * (x - ax0) + (y - ay0) * (y - ay0);
                float d1 = (x - bx) * (x - bx) + (y - by) * (y - by);
                if (d0 < d1) t1 = m1;
                else t0 = m0;
            }
            float tf = (t0 + t1) * 0.5f;
            GloveBowPoint(c, tf, out cx, out cy);
            rad = c.R0 + (c.R1 - c.R0) * tf;
        }

        // Curl > 1 arches over the top and is flat at the tip, so the fingertip keeps
        // aiming along the finger instead of kinking back. Curl > 0 hooks toward the
        // tip. Curl < 0 peaks mid-shaft and is flat at the tip.
        static void GloveBowPoint(CoachCap c, float t, out float x, out float y)
        {
            float ax = c.X1 - c.X0;
            float ay = c.Y1 - c.Y0;
            float len = Mathf.Sqrt(ax * ax + ay * ay);
            float px = 0f;
            float py = 0f;
            if (len > 0.001f)
            {
                px = -ay / len;
                py = ax / len;
            }
            float u = 1f - t;
            float amt;
            if (c.Curl > 1.5f)
            {
                // t^6 (1-t)^2 peaks at t=0.75 and has zero slope at the tip.
                float f = t * t * t * t * t * t * u * u;
                const float peak = 0.0111236572f;
                amt = f / peak;
            }
            else if (c.Curl > 0.5f) amt = 6.75f * t * t * u;
            else if (c.Curl < -0.5f) amt = 16f * t * t * u * u;
            else amt = 4f * t * u;
            float b = c.Bow * amt;
            x = c.X0 + ax * t + px * b;
            y = c.Y0 + ay * t + py * b;
        }

        static byte GloveByte(float v)
        {
            return (byte)Mathf.Clamp(v + 0.5f, 0f, 255f);
        }

        static Texture2D CoachDimTex()
        {
            if (_coachDim != null) return _coachDim;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = "CoachDim"
            };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0.28f, 0.62f, d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _coachDim = tex;
            return tex;
        }

        static Sprite CoachGlowSprite()
        {
            if (_coachGlowSpr != null) return _coachGlowSpr;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = "CoachGlow"
            };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Mathf.SmoothStep(0.12f, 1f, d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _coachGlowSpr = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
            _coachGlowSpr.name = "CoachGlow";
            _coachGlowSpr.hideFlags = HideFlags.HideAndDontSave;
            return _coachGlowSpr;
        }

        static Sprite CoachRippleSprite()
        {
            if (_coachRipple != null) return _coachRipple;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = "CoachRipple"
            };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.SmoothStep(0.34f, 0.48f, d) * (1f - Mathf.SmoothStep(0.56f, 0.78f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(ring) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _coachRipple = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
            _coachRipple.name = "CoachRipple";
            _coachRipple.hideFlags = HideFlags.HideAndDontSave;
            return _coachRipple;
        }
    }
}
