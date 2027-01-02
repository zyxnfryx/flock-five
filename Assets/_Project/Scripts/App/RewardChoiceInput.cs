using System.Collections.Generic;
using UnityEngine;

namespace FlockFive
{
    // Stage-clear REWARD buttons (green Watch Ad 2X, brown Collect).
    // Once those buttons are on screen, a leftover from the garden that just
    // cleared must not eat the first tap. An ostrich clear and a plain clear
    // share this rule. A resume swallow and the startup cover still hold:
    // those are a finger the app did not ask for, not a finished fight.
    public static class RewardChoiceInput
    {
        public enum Tap { None, Watch, Collect }

        // Garden state that can still be set when the home card appears.
        public struct Leftovers
        {
            public bool FightHold;
            public bool PestHold;
            public bool RuleEat;
            public bool LessonGuard;
        }

        public struct Press
        {
            public Tap Action;
            public bool PrimaryHeld;
            public bool SecondaryHeld;
        }

        // Buttons are up, and this is not a resume or cover hold.
        public static bool Live(bool cardUp, bool resumeHold, bool startupHold)
        {
            return cardUp && !resumeHold && !startupHold;
        }

        // The card is the modal. Fight, pest, rule-eat and the dismiss guard drop.
        // They stay while the buttons are not up yet (the intro is still playing).
        public static Leftovers Drop(bool cardUp, Leftovers held)
        {
            if (!cardUp) return held;
            return default;
        }

        // One press for the two buttons. Critique gate Dec 31: Collect is the wide
        // primary (top) and Watch 2X is the smaller secondary beneath it when an ad is
        // offered; with no ad the primary is the lone Collect. A blocked control that
        // overlaps the button (the LEVEL flower under the card) does not own the
        // finger: this gesture is the one that claims it.
        public static Press Resolve(
            bool cardUp,
            bool hasAd,
            bool resumeHold,
            bool startupHold,
            Rect primary,
            Rect secondary,
            SplashPress.Gesture watch,
            SplashPress.Gesture collect,
            IList<SplashPress.Sample> samples,
            bool canBegin,
            bool pointerLive,
            int frame)
        {
            var press = new Press();
            if (watch == null || collect == null) return press;
            if (!Live(cardUp, resumeHold, startupHold))
            {
                Block(watch, frame);
                Block(collect, frame);
                return press;
            }
            var watchHit = new SplashPress.Hit { Rect = hasAd ? secondary : default };
            var collectHit = new SplashPress.Hit { Rect = primary };
            var w = watch.Apply(watchHit, !hasAd, samples, canBegin, pointerLive, frame);
            var c = collect.Apply(collectHit, false, samples, canBegin, pointerLive, frame);
            // Held flags follow the slots: primary is the top button, secondary the lower one.
            press.PrimaryHeld = c.Pressed;
            press.SecondaryHeld = hasAd && w.Pressed;
            if (hasAd && w.Launch) press.Action = Tap.Watch;
            else if (c.Launch) press.Action = Tap.Collect;
            return press;
        }

        static void Block(SplashPress.Gesture g, int frame)
        {
            g.Apply(new SplashPress.Hit(), true, null, false, false, frame);
        }

        // One line on the reward card. Not a dialog, and not a tap-to-continue.
        public const string AdUnavailableLine = "Ad not available, this one's on me";
        // Phones wrap the courtesy line. An explicit break keeps normal word
        // spaces on "this one's on me" instead of a tight wrap that reads
        // "thisone'sonme". iPad 820 still fits the single line.
        public const string AdUnavailablePaintNarrow = "Ad not available,\nthis one's on me";
        public const float AdUnavailableNarrowW = 300f;

        public static string AdUnavailablePaint(float faceWidth)
        {
            return faceWidth > 0f && faceWidth < AdUnavailableNarrowW
                ? AdUnavailablePaintNarrow
                : AdUnavailableLine;
        }

        // How long a watch may sit with no ad on screen before it counts as a miss.
        public const float WatchIdleSec = 1.5f;
        public const float WatchMinSec = 2f;

        public struct WatchEnd
        {
            public bool Waiting;
            public bool PayDouble;
            public bool SkipInterstitial;
            public bool Stay;
            public bool Unavailable;
        }

        // The show finished. Earned pays 2x and may skip this clear's interstitial.
        // A miss (no fill, timeout, cancel) also pays 2x, as a courtesy (Brandon,
        // 2026-12-02: "Ad not available, this one's on me"), stays on the card so
        // the line can be read, and does not skip the interstitial.
        public static WatchEnd FinishWatch(bool earned)
        {
            if (earned)
                return new WatchEnd { PayDouble = true, SkipInterstitial = true };
            return new WatchEnd { PayDouble = true, Stay = true, Unavailable = true };
        }

        // Backup for a show that never calls back. Still showing, or still inside
        // the wait: keep holding. After that, the same earned / not-earned rule.
        public static WatchEnd Watchdog(bool adShowing, float idleSec, float sinceStart, bool earned)
        {
            if (adShowing || idleSec < WatchIdleSec || sinceStart < WatchMinSec)
                return new WatchEnd { Waiting = true };
            return FinishWatch(earned);
        }

        // Bottom band inside the card face, clear of the buttons that sit under it.
        public static Rect UnavailableLine(Rect face)
        {
            if (face.width < 8f || face.height < 8f) return default;
            // Two-line room for "Ad not available, this one's on me" on a 360-wide phone.
            float h = Mathf.Clamp(face.height * 0.28f, 28f, 56f);
            float insetX = face.width * 0.06f;
            float insetB = Mathf.Max(6f, face.height * 0.04f);
            return new Rect(face.x + insetX, face.yMax - insetB - h, Mathf.Max(8f, face.width - insetX * 2f), h);
        }
    }
}
