using System.Collections;
using UnityEngine;

namespace FlockFive
{
    public sealed partial class FlockFiveApp
    {
        // Build 83 items 10d-10i. The home REWARD popup plays, then holds until a tap.
        // Critique gate Dec 31 (Magi 2-of-3): the wide top button is the wood Collect, and the
        // smaller bright-green 2X COINS (rewarded ad, the same prize again) sits beneath it,
        // labeled with the doubled amount. Daily Bonus keeps the old shared order.
        // No ad available (not loaded, cooldown, grace): one wood Collect only.
        public const string RewardDoubleWord = "2X";
        public const string RewardCollectWord = "Collect";
        // Stage-clear 2X pays the coin prize again. Cards on that board are not doubled.
        // Daily keeps the shorter RewardDoubleWord.
        public const string RewardCoinsDoubleWord = "2X COINS";

        public static bool DoublesCoinsOnly(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            bool coins = word.IndexOf("COIN", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool cards = word.IndexOf("CARD", System.StringComparison.OrdinalIgnoreCase) >= 0;
            return coins && !cards;
        }

        // 0 waiting, 1 ad running, 2 chosen.
        int _rewardChoice;
        int _rewardRepeatAmt;
        int _rewardHasAd = -1; // b85: decided once, before the buttons show
        bool _rewardAtHold;
        Rect _rewardFace;
        float _rewardChoiceBorn = -1f;
        static GUIStyle _choiceWord;
#if UNITY_EDITOR
        // Captures and tests: -1 live, 0 force no-ad, 1 force ad.
        public static int ShotRewardAd = -1;
        public static bool RewardAutoCollect;
#endif

        public struct OfferButtonsLayout
        {
            public Rect Primary;
            public Rect Secondary;
            public bool HasSecondary;
        }

        // Shared primary/secondary sizing for every offer popup: the primary is the wide
        // button; the secondary is smaller and centered beneath it.
        public static OfferButtonsLayout OfferButtons(float centerX, float top, float width, float s, bool secondary)
        {
            float bh = Mathf.Max(78f * s, 68f);
            var primary = new Rect(centerX - width * 0.5f, top, width, bh);
            var lay = new OfferButtonsLayout { Primary = primary, HasSecondary = secondary };
            if (secondary)
            {
                float sw = width * 0.62f;
                float sh = Mathf.Max(bh * 0.80f, 54f);
                lay.Secondary = new Rect(centerX - sw * 0.5f, primary.yMax + 14f * s, sw, sh);
            }
            return lay;
        }

        public static OfferButtonsLayout LayoutRewardChoice(Rect face, float screenW, float screenH, bool hasAd)
        {
            float s = screenH > 2f ? DeviceFit.UiH(screenH) : 1f;
            if (s < 1f) s = 1f;
            float w = Mathf.Min(face.width * 0.86f, screenW * 0.78f);
            if (w < 160f) w = Mathf.Min(screenW * 0.78f, 160f);
            var lay = OfferButtons(face.center.x, face.yMax + 26f * s, w, s, hasAd);
            // Win screen only. Same rows, heights and gap as the shared offer, but the lower
            // button is wider (still narrower than Collect) so "2X COINS $25 → $50" stays readable.
            if (lay.HasSecondary)
            {
                float sw = w * WinDoubleWidthFrac;
                lay.Secondary = new Rect(face.center.x - sw * 0.5f, lay.Secondary.y, sw, lay.Secondary.height);
            }
            return lay;
        }

        // Lower 2X width as a share of the wide Collect. Shared OfferButtons uses 0.62.
        public const float WinDoubleWidthFrac = 0.86f;
        public const float WinMinTapPt = 48f;
        public const float WinMinGapPt = 12f;

        // "2X COINS $25 → $50": the prize Collect pays, then the prize after the 2X ad.
        // basePay is the owed stage prize (_rewardRepeatAmt), the same amount the 2X ad repeats.
        public static string WinDoubleLabel(string coinsWord, int basePay)
        {
            if (basePay <= 0) return coinsWord;
            return coinsWord + " " + Money.Format(basePay) + " \u2192 " + Money.Format(basePay * 2);
        }

        bool RewardAdNow()
        {
#if UNITY_EDITOR
            if (ShotRewardAd >= 0) return ShotRewardAd == 1;
#endif
            return Ads.RewardRepeatReady;
        }

        float _rewardAdT0 = -1f;
        float _rewardAdIdle = -1f;
        int _rewardWatchGen;
        bool _rewardWatchBusy;
        bool _rewardAdMiss;
        GUIStyle _rewardMissWord;

        // If the show never calls back, do not hang. An earn still pays 2x and
        // may skip the interstitial. A miss pays 2x as a courtesy, stays on the
        // card with the "this one's on me" line, and does not skip the interstitial.
        void RewardAdWatchdog()
        {
            if (_rewardChoice != 1) { _rewardAdIdle = -1f; return; }
            float now = AdPause.Unscaled;
            if (Ads.IsShowing) { _rewardAdIdle = -1f; return; }
            if (_rewardAdIdle < 0f) _rewardAdIdle = now;
            float since = _rewardAdT0 < 0f ? 0f : now - _rewardAdT0;
            var end = RewardChoiceInput.Watchdog(false, now - _rewardAdIdle, since, RewardedGrant.Earned);
            if (end.Waiting) return;
            ApplyWatchEnd(_rewardWatchGen, end);
        }

        // gen is the attempt that finished. A newer tap wins over a late miss.
        // A late earn still pays, unless that newer tap is already in flight.
        void ApplyWatchEnd(int gen, RewardChoiceInput.WatchEnd end)
        {
            if (end.Waiting) return;
            if (gen != _rewardWatchGen)
            {
                if (end.PayDouble && _rewardChoice == 0 && RewardedGrant.Earned)
                {
                    WinChoiceMetrics.NoteDoubleEarned();
                    RewardedGrant.Flush();
                    _rewardTookDouble = true;
                    _rewardAdMiss = false;
                    _rewardChoice = 2;
                }
                return;
            }
            if (end.PayDouble)
            {
                if (RewardedGrant.Earned)
                {
                    WinChoiceMetrics.NoteDoubleEarned();
                    RewardedGrant.Flush();
                }
                else CourtesyRepeatPay();
                if (end.Stay)
                {
                    // Courtesy miss: 2x is already in the owed pay. Hide Watch so
                    // Collect is the only button, show the line, do not skip the ad.
                    _rewardTookDouble = false;
                    _rewardAdMiss = end.Unavailable;
                    _rewardHasAd = 0;
                    _rewardChoice = 0;
                    IdleRewardPress();
                }
                else
                {
                    _rewardTookDouble = end.SkipInterstitial;
                    _rewardAdMiss = false;
                    _rewardChoice = 2;
                }
            }
            else
            {
                _rewardTookDouble = false;
                _rewardAdMiss = end.Unavailable;
                _rewardChoice = 0;
                IdleRewardPress();
            }
            _rewardWatchGen++;
        }

        // Same top-up as a watched Repeat grant (ApplyRepeatTicket), without an earn.
        void CourtesyRepeatPay()
        {
            int amt = _rewardRepeatAmt > 0 ? _rewardRepeatAmt : Purse.OwedPay;
            if (amt <= 0) return;
            if (Purse.AddOwed(amt)) return;
            Purse.Credit(amt);
            BeginRewardPay(amt);
        }

        bool RewardChoicePending()
        {
            RewardAdWatchdog();
#if UNITY_EDITOR
            if (RewardAutoCollect && _rewardChoice == 0) _rewardChoice = 2;
#endif
            return _rewardChoice != 2;
        }

        public bool RewardChoiceUp => _rewardAtHold && _streakSlide >= 0f && _rewardChoice == 0;

        // Stable press for the two buttons. HitPad's control id moved while the
        // clear's juice was still settling, so the first click never matched.
        readonly SplashPress.Gesture _rewardWatchPress = new SplashPress.Gesture();
        readonly SplashPress.Gesture _rewardCollectPress = new SplashPress.Gesture();

        // Buttons are on screen: past the intro, not paying out, not inside an ad.
        bool RewardChoiceButtonsDue()
        {
            if (Ads.IsShowing) return false;
            if (!_splash || _home != HomeFace.Splash) return false;
            if (_clearReward || _streakSlide < 0f || _rewardChoice != 0) return false;
            if (_rewardFace.width < 4f) return false;
            int streak;
            int fromPay;
            int toPay;
            RewardPays(out streak, out fromPay, out toPay);
            var beat = RewardBeats(RewardMulOn(streak, fromPay, toPay));
            float dur = beat.SeqDur > 0.05f ? beat.SeqDur : 0.05f;
            float t = _streakSlide * dur;
            return t >= beat.ChoiceAt - 0.001f && !RewardPayBusy();
        }

        RewardChoiceInput.Leftovers RewardChoiceLeftovers()
        {
            return new RewardChoiceInput.Leftovers
            {
                FightHold = _ostrichFight || _turnGate.Busy,
                PestHold = _pestCue != 0,
                RuleEat = _ruleEatGesture || _ruleTip != RuleTip.None,
                LessonGuard = LessonGuardUp(),
            };
        }

        void ApplyRewardChoiceLeftovers(RewardChoiceInput.Leftovers g)
        {
            if (!g.FightHold)
            {
                _ostrichFight = false;
                if (_turnGate.Busy) _turnGate.Reset();
            }
            if (!g.PestHold && _pestCue != 0) PestIntroHide();
            if (!g.RuleEat)
            {
                _ruleEatGesture = false;
                if (_ruleTip != RuleTip.None)
                {
                    if (RuleTips.IsLine(_cueLine)) _cueLine = null;
                    _ruleTip = RuleTip.None;
                    _ruleHeld = 0f;
                    ReleaseTutorPause();
                }
            }
            if (!g.LessonGuard) _lessonGuardUntil = 0f;
        }

        // Called at the top of OnGUI, before any swallow. Ostrich clears were leaving
        // a rule-eat (no timeout) and, on the first ostrich, a pest hold. Those ate
        // every tap until a later poke happened to clear them.
        void ReleaseRewardChoiceGates()
        {
            if (!RewardChoiceButtonsDue()) return;
            var held = RewardChoiceLeftovers();
            var after = RewardChoiceInput.Drop(true, held);
            ApplyRewardChoiceLeftovers(after);
        }

        void IdleRewardPress()
        {
            RewardChoiceInput.Resolve(false, false, false, false, default, default,
                _rewardWatchPress, _rewardCollectPress, null, false, false, Time.frameCount);
        }

        // Drawn last, over the LEVEL flower and the badger, as a modal: the home dims
        // around the REWARD card and only the choice buttons take taps.
        void DrawRewardChoiceTop()
        {
            if (!_splash || _home != HomeFace.Splash) { _rewardAtHold = false; IdleRewardPress(); return; }
            DrawRewardChoice(DeviceFit.Ui());
        }

        void PaintChoiceScrim(float a)
        {
            var c = new Color(0.05f, 0.04f, 0.03f, 0.58f * a);
            var keep = GUI.color;
            GUI.color = c;
            var f = _rewardFace;
            float W = PhoneArea.W, H = PhoneArea.H;
            var tex = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(0f, 0f, W, Mathf.Max(0f, f.y)), tex);
            GUI.DrawTexture(new Rect(0f, f.yMax, W, Mathf.Max(0f, H - f.yMax)), tex);
            GUI.DrawTexture(new Rect(0f, f.y, Mathf.Max(0f, f.x), f.height), tex);
            GUI.DrawTexture(new Rect(f.xMax, f.y, Mathf.Max(0f, W - f.xMax), f.height), tex);
            GUI.color = keep;
        }

        void DrawRewardChoice(float s)
        {
            _rewardAtHold = false;
            if (Ads.IsShowing) { IdleRewardPress(); return; }
            if (_clearReward || _streakSlide < 0f || _rewardChoice != 0) { _rewardChoiceBorn = -1f; IdleRewardPress(); return; }
            if (_rewardFace.width < 4f) { IdleRewardPress(); return; }
            int streak; int fromPay; int toPay;
            RewardPays(out streak, out fromPay, out toPay);
            var beat = RewardBeats(RewardMulOn(streak, fromPay, toPay));
            float t = _streakSlide * (beat.SeqDur > 0.05f ? beat.SeqDur : 0.05f);
            if (t < beat.ChoiceAt - 0.001f || RewardPayBusy()) { _rewardChoiceBorn = -1f; IdleRewardPress(); return; }
            _rewardAtHold = true;
            if (_rewardChoiceBorn < 0f)
            {
                _rewardChoiceBorn = AdPause.Unscaled;
                WinChoiceMetrics.NoteShow();
            }
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((AdPause.Unscaled - _rewardChoiceBorn) / 0.22f));

            // Decide 2X vs Collect first (the owed pay is the 2X prize), then show, then wait.
            if (_rewardHasAd < 0)
            {
                if (_rewardRepeatAmt <= 0) _rewardRepeatAmt = Purse.OwedPay;
                _rewardHasAd = RewardAdNow() && _rewardRepeatAmt > 0 ? 1 : 0;
            }
            bool hasAd = _rewardHasAd == 1;
            var lay = LayoutRewardChoice(_rewardFace, PhoneArea.W, PhoneArea.H, hasAd);
            if (_choiceWord == null)
                _choiceWord = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };

            if (GuiPaint())
            {
                PaintChoiceScrim(a);
                // b86 (Brandon, iPad): the x2 badge sticks out past the REWARD card; the scrim
                // washed its outer half. Repaint the whole badge over the scrim, full color.
                if (_stampFrame == Time.frameCount)
                {
                    _stampRepaint = true;
                    DrawRewardStamp(_stampR, _stampMul, _stampA, _stampAge, _stampSpark, false);
                    _stampRepaint = false;
                }
                DrawRewardAdMiss(_rewardFace, a);
            }
            // As soon as the buttons are drawn. The old half-fade discard threw away
            // the tap that landed while they were already visibly on screen, and
            // HitPad lost the rest whenever a garden swallow had Used the event.
            ReadHomePointers(_homeSamples, out bool pointerLive);
            var ev = Event.current;
            var evType = ev != null ? ev.type : EventType.Ignore;
            int evButton = ev != null ? ev.button : -1;
            bool canBegin = SplashPress.CanBegin(evType, evButton, _homeSamples);
            bool resumeHold = GateNow < _resumeInputUntil;
            var press = RewardChoiceInput.Resolve(
                true, hasAd, resumeHold, StartupInputHeld,
                lay.Primary, lay.Secondary,
                _rewardWatchPress, _rewardCollectPress,
                _homeSamples, canBegin, pointerLive, Time.frameCount);
            var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            DrawWinOfferChoice(lay, hasAd, press.PrimaryHeld, press.SecondaryHeld, a, s, WinDoubleLabel(RewardCoinsDoubleWord, _rewardRepeatAmt));
            GUI.color = keep;
            if (press.Action == RewardChoiceInput.Tap.Watch && !_rewardWatchBusy)
            {
                WinChoiceMetrics.NoteDoubleTap();
                StartCoroutine(WatchRewardRepeat());
            }
            else if (press.Action == RewardChoiceInput.Tap.Collect) _rewardChoice = 2;
        }

        // Shared 2X / Collect choice painter. The REWARD popup and the DAILY popup both
        // use it, so the film mark, the single line, the pulse and the sheen stay matched.
        // Primary = green film-strip 2X (or lone green Collect when no ad); Secondary = wood Collect.
        // `doubleWord` is the big line. Reward passes "2X COINS"; daily leaves it null and gets "2X".
        // Caller owns hit testing and alpha (GUI.color); `a` only scales the sheen.
        void DrawOfferChoice(OfferButtonsLayout lay, bool hasAd, bool priHeld, bool secHeld, float a, float s, string collectWord, string doubleWord = null)
        {
            if (string.IsNullOrEmpty(doubleWord)) doubleWord = RewardDoubleWord;
            if (_choiceWord == null)
                _choiceWord = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            // Gentle breathe and the shared PushButton sheen at half speed.
            var priR = lay.Primary;
            float pk = 1f;
            if (hasAd && !priHeld)
            {
                pk = PushButton.PulseK(AdPause.Unscaled, WatchAdPulse, WatchAdPulsePeriod);
                priR = PushButton.Scaled(priR, pk);
            }
            var face = DrawPopupButton(priR, priHeld, PopupTint.Green);
            if (hasAd)
            {
                // b110: gloss follows the rounded plate, not an oval.
                PushButton.DrawRectSheen(LastPlateRect, PushButton.SheenU(AdPause.Unscaled * 0.5f), 0.55f * a, PopupCornerPx);
                // b110: label is laid out and fitted at rest size, then scaled with the plate by the same pulse value.
                var m0 = PushButton.BeginPulse(priR.center, pk);
                face = PushButton.ScaledAbout(face, priR.center, 1f / pk);
                // Film strip + one line, one group, inside the same padding as Collect / Pay Double.
                var full = LayoutFilmOffer(face, 0f);
                float textW = FitDoubleWord(full.Label, s, doubleWord);
                var mark = LayoutFilmOffer(face, textW);
                DrawFilmPlayMark(mark.Icon);
                int ink = Mathf.Clamp(Mathf.RoundToInt(_choiceWord.fontSize * 0.16f), 2, 8);
                StampOutlined(mark.Label, doubleWord, _choiceWord, Color.white, 0, ink);
                PushButton.EndPulse(m0);
                var sf = DrawPopupButton(lay.Secondary, secHeld, PopupTint.Wood);
                DrawPopupWord(sf, collectWord, _choiceWord, s);
            }
            else DrawPopupWord(face, collectWord, _choiceWord, s);
        }

        // Stage-clear REWARD choice only (critique gate Dec 31, Magi 2-of-3). Collect is the wide
        // wood button on top; 2X COINS is the smaller bright-green button below,
        // labeled with the doubled amount. No ad: the single wide wood Collect. Daily Bonus still paints
        // through DrawOfferChoice above, unchanged.
        // priHeld / secHeld are the held states of the top and bottom slots.
        void DrawWinOfferChoice(OfferButtonsLayout lay, bool hasAd, bool priHeld, bool secHeld, float a, float s, string doubleLabel)
        {
            if (_choiceWord == null)
                _choiceWord = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            var top = DrawPopupButton(lay.Primary, priHeld, PopupTint.Wood);
            DrawPopupWord(top, RewardCollectWord, _choiceWord, s);
            if (!hasAd) return;

            var secR = lay.Secondary;
            float pk = 1f;
            if (!secHeld)
            {
                pk = PushButton.PulseK(AdPause.Unscaled, WatchAdPulse, WatchAdPulsePeriod);
                secR = PushButton.Scaled(secR, pk);
            }
            var face = DrawPopupButton(secR, secHeld, PopupTint.Green);
            PushButton.DrawRectSheen(LastPlateRect, PushButton.SheenU(AdPause.Unscaled * 0.5f), 0.55f * a, PopupCornerPx);
            var m0 = PushButton.BeginPulse(secR.center, pk);
            face = PushButton.ScaledAbout(face, secR.center, 1f / pk);
            // The lower button is narrower than the old wide 2X, and the film mark would take
            // about 40% of it, so the doubled amount gets the whole padded face on one line.
            var lab = new Rect(face.x + face.width * PopupWordPadX, face.y + face.height * PopupWordPadY,
                face.width * (1f - 2f * PopupWordPadX), face.height * (1f - 2f * PopupWordPadY));
            int cap = Mathf.Max(18, Mathf.RoundToInt(34f * s));
            _choiceWord.wordWrap = false;
            _choiceWord.alignment = TextAnchor.MiddleCenter;
            _choiceWord.fontStyle = FontStyle.Bold;
            _choiceWord.fontSize = FitFont(_choiceWord, doubleLabel, lab.width, lab.height, 14, cap);
            int ink = Mathf.Clamp(Mathf.RoundToInt(_choiceWord.fontSize * 0.16f), 2, 8);
            StampOutlined(lab, doubleLabel, _choiceWord, Color.white, 0, ink);
            PushButton.EndPulse(m0);
        }

        public const float WatchAdPulse = 0.03f;
        public const float WatchAdPulsePeriod = 1.6f;
        // Film height as a fraction of the button face, and film width as a fraction of the padded row.
        // The width cap is what keeps "2X COINS" readable on the 402 / 412 glass.
        public const float FilmOfferHeightFrac = 0.70f;
        public const float FilmOfferWidthFrac = 0.42f;
        // Gap between the film mark and the 2X line. 12 px / 16% of the face
        // stays clear of the outlined word; the old 4 px / 6% gap sat under that rim.
        public const float FilmOfferGapMin = 12f;
        public const float FilmOfferGapFrac = 0.16f;

        public struct FilmOfferLayout
        {
            public Rect Icon;
            public Rect Label;
        }

        // `textW` <= 0 uses the whole remaining slot (the fit pass). A measured width
        // recenters the film + word as one group. The rect is the button face DrawPopupButton returns.
        public static FilmOfferLayout LayoutFilmOffer(Rect face, float textW)
        {
            float padX = face.width * PopupWordPadX;
            float innerW = Mathf.Max(8f, face.width - 2f * padX);
            float innerH = Mathf.Max(8f, face.height * (1f - 2f * PopupWordPadY));
            float gap = Mathf.Max(FilmOfferGapMin, face.height * FilmOfferGapFrac);
            float filmH = face.height * FilmOfferHeightFrac;
            float filmW = filmH * FilmPlayMark.Aspect;
            float capW = innerW * FilmOfferWidthFrac;
            if (filmW > capW)
            {
                filmW = capW;
                filmH = filmW / FilmPlayMark.Aspect;
            }
            float labelW = Mathf.Max(8f, innerW - filmW - gap);
            if (textW > 0f && textW < labelW) labelW = textW;
            float groupW = filmW + gap + labelW;
            float gx = face.center.x - groupW * 0.5f;
            var lay = new FilmOfferLayout();
            lay.Icon = new Rect(gx, face.center.y - filmH * 0.5f, filmW, filmH);
            lay.Label = new Rect(gx + filmW + gap, face.center.y - innerH * 0.5f, labelW, innerH);
            return lay;
        }

        // Fits the one line to the slot (same FitFont / outline rule as DrawPopupWord) and returns its width.
        float FitDoubleWord(Rect slot, float s, string word)
        {
            _choiceWord.wordWrap = false;
            _choiceWord.alignment = TextAnchor.MiddleCenter;
            _choiceWord.fontStyle = FontStyle.Bold;
            int cap = Mathf.Max(18, Mathf.RoundToInt(34f * s));
            _choiceWord.fontSize = FitFont(_choiceWord, word, slot.width, slot.height, 14, cap);
            float w = _choiceWord.CalcSize(new GUIContent(word)).x;
            return Mathf.Min(slot.width, Mathf.Max(8f, w));
        }

        static void DrawFilmPlayMark(Rect r)
        {
            if (r.width < 4f || r.height < 4f) return;
            var tex = FilmPlayMark.Texture();
            if (tex == null) return;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
        }

        // One line of type on the card. No plate, no finger, no second popup.
        void DrawRewardAdMiss(Rect face, float a)
        {
            if (!_rewardAdMiss || a < 0.35f) return;
            var line = RewardChoiceInput.UnavailableLine(face);
            if (line.width < 8f || line.height < 8f) return;
            if (_rewardMissWord == null)
                _rewardMissWord = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
            // Canonical copy stays RewardChoiceInput.AdUnavailableLine. Phones
            // paint the explicit two-line break so word spaces stay open.
            string words = RewardChoiceInput.AdUnavailablePaint(face.width);
            _rewardMissWord.alignment = TextAnchor.MiddleCenter;
            _rewardMissWord.fontStyle = FontStyle.Bold;
            _rewardMissWord.wordWrap = true;
            _rewardMissWord.fontSize = FitFont(_rewardMissWord, words, line.width, line.height * 0.92f, 14, 22);
            var ink = RewardCream;
            ink.a = a;
            // No outline rim: the thick StampOutlined pass closed the word gaps
            // on the wrapped phone line ("thisone'sonme").
            StampOutlined(line, words, _rewardMissWord, ink, 0, 0);
        }

        IEnumerator WatchRewardRepeat()
        {
            if (_rewardWatchBusy || _rewardChoice == 1) yield break;
            _rewardWatchBusy = true;
            int gen = ++_rewardWatchGen;
            _rewardChoice = 1;
            // Not marked watched until the show actually earns. A courtesy miss must not skip the interstitial.
            _rewardTookDouble = false;
            _rewardAdMiss = false;
            _rewardAdT0 = AdPause.Unscaled;
            _rewardAdIdle = -1f;
            int amt = _rewardRepeatAmt;
            yield return Ads.Rewarded(Ads.PlacementRewardRepeat, amt, false);
            _rewardWatchBusy = false;
            ApplyWatchEnd(gen, RewardChoiceInput.FinishWatch(RewardedGrant.Earned));
        }
    }

    // Local win-screen counters for the Dec 31 critique gate. The repo has no analytics
    // pipeline (no Unity Analytics service, no custom events), so these go to AdLog (the
    // on-device 60-line ring shown in the ad test suite) and to PlayerPrefs counters.
    // No SDK and no network.
    public static class WinChoiceMetrics
    {
        public const string ShowsKey = "flockfive.metric.winshows";
        public const string TapsKey = "flockfive.metric.win2xtaps";
        public const string EarnedKey = "flockfive.metric.win2xearned";
        public const string InstallKey = "flockfive.metric.installday";
        public const string Day1Key = "flockfive.metric.d1";
        const string LoginDayKey = "flockfive.login.day";
        const string DayFmt = "yyyyMMdd";

        public static int Shows => PlayerPrefs.GetInt(ShowsKey, 0);
        public static int DoubleTaps => PlayerPrefs.GetInt(TapsKey, 0);
        public static int DoubleEarned => PlayerPrefs.GetInt(EarnedKey, 0);
        // -1 not decided yet, 0 no day-1 return, 1 first open on the next calendar day after install.
        public static int Day1 => PlayerPrefs.GetInt(Day1Key, -1);

        static void Bump(string key)
        {
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            PlayerPrefs.Save();
        }

        static string Rates()
        {
            int shows = Shows, taps = DoubleTaps, earned = DoubleEarned;
            string tapRate = shows > 0 ? ((float)taps / shows).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "-";
            string doneRate = taps > 0 ? ((float)earned / taps).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "-";
            return "shows=" + shows + " 2xtaps=" + taps + " 2xearned=" + earned
                + " taps/show=" + tapRate + " earned/tap=" + doneRate + " d1=" + Day1;
        }

        public static void NoteShow()
        {
            Bump(ShowsKey);
            AdLog.Add("win choice shown  " + Rates());
        }

        public static void NoteDoubleTap()
        {
            Bump(TapsKey);
            AdLog.Add("win 2X tapped  " + Rates());
        }

        public static void NoteDoubleEarned()
        {
            Bump(EarnedKey);
            AdLog.Add("win 2X ad completed  " + Rates());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BootOpen()
        {
            NoteOpen(System.DateTime.Now, PlayerPrefs.HasKey(LoginDayKey));
        }

        // First launch of a build with this counter stamps the install day. A device that
        // already had a login day before that is an older install, so its day-1 is unknown (-1).
        public static void NoteOpen(System.DateTime now, bool hadLoginDay)
        {
            string today = now.ToString(DayFmt, System.Globalization.CultureInfo.InvariantCulture);
            string install = PlayerPrefs.GetString(InstallKey, "");
            if (string.IsNullOrEmpty(install))
            {
                PlayerPrefs.SetString(InstallKey, hadLoginDay ? "prior" : today);
                PlayerPrefs.Save();
                AdLog.Add("win metrics install day " + (hadLoginDay ? "prior" : today) + "  " + Rates());
                return;
            }
            if (install == "prior" || Day1 >= 0) { AdLog.Add("win metrics open  " + Rates()); return; }
            System.DateTime day0;
            if (!System.DateTime.TryParseExact(install, DayFmt, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out day0))
                return;
            double gap = (now.Date - day0.Date).TotalDays;
            if (gap < 0.5) { AdLog.Add("win metrics open  " + Rates()); return; }
            bool d1 = gap < 1.5;
            PlayerPrefs.SetInt(Day1Key, d1 ? 1 : 0);
            PlayerPrefs.Save();
            AdLog.Add("day-1 return " + (d1 ? "yes" : "no") + "  " + Rates());
        }
    }
}
