using System.Collections;
using UnityEngine;

namespace FlockFive
{
    public sealed partial class FlockFiveApp
    {
        // The card opens only when the player taps the rail button. The lesson glove
        // keeps tapping that button and does not open it. Welcome does not open it either.
        // The ask card is the in-game reminder prompt after a claim.
        bool _dailyOpen;
        bool _dailyAdBusy;
        bool _dailyClaimFollowUp;
        bool _dailyClaimFirst;
        bool _dailyTutorSpin;
        // Tutorial Claim tap: the flower and the glove stay until the press fade ends.
        // The spin clock stays unarmed (_dailySpinAt < 0) so the disc does not turn
        // out from under the fingertip.
        bool _dailyGloveThroughTap;
        enum DailyWheelPhase { Ready, Spin, Landed }
        DailyWheelPhase _dailyPhase;
        float _dailyAngle;
        float _dailySpinFrom;
        float _dailySpinTo;
        float _dailySpinAt = -1f;
        const float DailySpinDur = 3.15f;
        // 2 while the landed spin is showing its doubled result. 1 otherwise.
        int _wheelPayMul = 1;
        // One flick of the single pointer sprite. Age is unscaled time at the click.
        float _wheelFlickAt = -1f;
        float _wheelFlickSign = -1f;
        // Shared stamp age. Armed when the x2 first draws, reset when the double lands.
        float _wheelX2At = -1f;
        static GUIStyle _dailyWatch;
#if UNITY_EDITOR
        Rect _shotPointerGui;
        Rect _shotWheelGui;
#endif
        const string DailyDoubleLabel = "Watch Ad: x2";
        const string DailyCollectLabel = "Collect";
        bool _dailyAskOpen;
        float _dailyPopAt = -1f;
        float _dailyAskAt = -1f;
        Rect _dailyAskNoHit;
        bool _dailyAskNoHitOn;
        // Pay stays up until the coins have landed and the balance has counted.
        // Then the card eases out. -1 means the card is not on its exit beat.
        bool _dailyPayHold;
        float _dailyCloseAt = -1f;
        public const float DailyCloseDur = 0.48f;
        // Multiplies IMGUI stamp and frame alpha while the daily card exits.
        static float _imGuiFade = 1f;
#if UNITY_EDITOR
        bool _dailyShotQuiet;
#endif

        static GUIStyle _dailyTitle;
        static GUIStyle _dailyClaim;
        static GUIStyle _dailyTile;
        static GUIStyle _dailyLine;
        static int _dailyFitKey = int.MinValue;
        static int _dailyClaimPx = 22;
        static int _dailyTilePx = 12;
        static int _dailyJackpotPx = 16;
        static int _dailyLinePx = 12;
        static int _dailyBonusPx = 12;
        static int _railDigitPx;
        static int _railDigitKey = int.MinValue;
        // b129 countdown fits. Each is fitted once on the widest sample ("Ready in 24:00:00"), so the per-second digits never refit; the keys clear on a Daily state change.
        static int _dailyCountPx = 10;
        static int _dailyClaimSmallPx = 14;
        static GUIStyle _dailyAsk;
        static GUIStyle _dailyAskBtn;
        static int _dailyAskFit = int.MinValue;
        static int _dailyAskBodyPx = 18;
        static int _dailyAskYesPx = 16;
        static int _dailyAskNoPx = 16;
        static Texture2D _dailyMedal;

        public const string DailyAskCopy = "Want a reminder so you never miss your streak?";
        const string DailyAskYes = "Yes please";
        const string DailyAskNo = "Not now";

        const string WelcomeBonusKey = "flockfive.welcome.bonus";
        const string WelcomePendingKey = "flockfive.welcome.pending";
        const int WelcomeBonusCoins = 1000;
        const string WelcomeTitle = "Welcome bonus!";
        static string WelcomeAmountText() => Money.Format(WelcomeBonusCoins);
        const string WelcomeLine = CaptionLayout.VipPitchLine;
        const string WelcomeThanks = "Thanks!";

        // Screw lip of fx_ad_bulb: metal ends and the glass starts about 28% down the art.
        const float DailyBulbPin = 0.28f;
        // Shared marquee glass, about 27% smaller (inside the 25–30% shrink).
        const float DailyBulbShrink = 0.73f;

        bool _welcomeOpen;
        // Coins are in flight and the welcome card has not opened yet.
        bool _welcomeQueued;
        float _welcomeAt = -1f;
        bool _welcomeGlove;
        float _welcomeGloveUntil;
        static int _welcomeFit = int.MinValue;
        static int _welcomeAmtPx = 34;
        static int _welcomeLinePx = 16;
        static int _welcomeBtnPx = 18;

        void ArmDailyBonus()
        {
#if UNITY_EDITOR
            if (DailyShotSentinel()) _dailyShotQuiet = true;
#endif
            DailyBonus.Boot();
            SyncDailyDay();
            RescheduleDailyReminder();
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun)
            {
                _dailyOpen = false;
                _dailyAskOpen = false;
                _welcomeOpen = false;
                _welcomeGlove = false;
                _welcomeQueued = false;
                return;
            }
#endif
            if (!_dailyAskOpen && PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0)
                OfferWelcome();
        }

        void TickDailyBonus()
        {
            DailyReminder.Tick();
            TickDailyOsRequest();
            SyncDailyDay();
            TickDailyWheel();
            TickDailyDismiss();
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive)
            {
                _dailyOpen = false;
                _dailyAskOpen = false;
                _welcomeOpen = false;
                _welcomeGlove = false;
                _welcomeQueued = false;
                return;
            }
#endif
            if (_splash && _home == HomeFace.Splash)
            {
                // The reminder card opens only after a claim (FinishDailyClaim).
                // This tick still lets that due card hold the queue so Welcome
                // cannot slip in front of it, and it does not open the card itself.
                var step = HomePopupChain.Next(DailyReminder.PromptDue(), _dailyAskOpen,
                    PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0, _welcomeOpen || _welcomeQueued, false);
                if (step == HomePopupChain.Card.Welcome)
                    OfferWelcome();
            }
        }

        // ONE "idle after reward" gate. True only when no reward is in flight and none is
        // about to start: no coin flight/tick/payout sound, no streak board or breath after
        // it, no welcome card/coin pass/pending grant, no ask card, no Daily card. Anything
        // that must not talk over reward audio (the OS notification dialog today) waits on
        // this. Add new reward states here, not at the call sites.
        // The reminder stays queued until the reward card and its pay are gone.
        public static bool ReminderOpensNow(bool idleAfterReward) => idleAfterReward;

        bool IdleAfterReward()
        {
            if (RewardPayBusy() || RewardLessonHold() || Sfx.PayoutBusy) return false;
            if (_welcomeQueued || _welcomeOpen || _welcomeGlove || _dailyAskOpen || _dailyOpen) return false;
            if (PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0 && PlayerPrefs.GetInt(WelcomeBonusKey, 0) == 0) return false;
            return true;
        }

        float _osIdleSince = -1f;

        // Shows the OS notification dialog after the player said yes, but only once the
        // game has been reward-idle for a short beat on the home screen. The beat covers
        // the tail of the coin sound and the frame between one reward and the next.
        void TickDailyOsRequest()
        {
            if (!DailyReminder.OsRequestOwed)
            {
                _osIdleSince = -1f;
                return;
            }
            if (!_splash || _home != HomeFace.Splash || !IdleAfterReward() || HoldLiveLesson())
            {
                _osIdleSince = -1f;
                return;
            }
            if (_osIdleSince < 0f) _osIdleSince = PlayClock.Now;
            if (PlayClock.Now - _osIdleSince < 0.75f) return;
            _osIdleSince = -1f;
            DailyReminder.RequestOsNow();
        }

        static void RescheduleDailyReminder()
        {
            DailyReminder.Reschedule(DailyBonus.Streak, DailyBonus.ClaimedToday, DailyBonus.AtRisk, DailyBonus.LastClaimUnix);
        }

        static void ClearDailyTextCaches()
        {
            // Text caches key on string length only; "1 day streak" -> "2 day streak" must refit.
            _dailyFitKey = int.MinValue;
            _railDigitKey = int.MinValue;
        }

        // The ONE place the 24h-window state change is applied to the UI. Called every frame
        // (before the GamePause early return), on resume and on focus, so the streak line,
        // medal badge, Daily button and reminder plan all flip the instant the countdown ends
        // (or the grace lapses). Cheap: RefreshDay does nothing until the wall-clock second
        // changes and returns true only on a state change; the per-second countdown text is
        // read lazily from DailyBonus.CountdownLine by the card painter (the splash medal shows no timer).
        // The shown streak is DailyBonus.OfferStreak (the preview), never the saved streak.
        bool SyncDailyDay()
        {
            if (!DailyBonus.RefreshDay()) return false;
            ClearDailyTextCaches();
            // An open card that was showing yesterday's landed wheel offers a fresh spin.
            if (_dailyOpen && _dailyPhase != DailyWheelPhase.Spin && !_dailyPayHold
                && _dailyCloseAt < 0f && !_dailyAdBusy)
            {
                _dailyPhase = DailyWheelPhase.Ready;
                _dailyAngle = 0f;
            }
            RescheduleDailyReminder();
            return true;
        }

        void ResumeDailyReminder()
        {
            DailyBonus.Boot();
            SyncDailyDay();
            RescheduleDailyReminder();
        }

        void OpenDailyCard()
        {
            if (_dailyOpen || _dailyAskOpen || _welcomeOpen) return;
            // The Daily lesson owns this open: its glove points here. Never gate it on itself.
            if (HomeStepRail() != RailDaily && !GatePopup(PopupKind.Daily, true)) return;
#if UNITY_EDITOR
            if (_dailyShotQuiet || EditorShotLive) return;
#endif
            DailyBonus.Boot();
            _dailyOpen = true;
            _dailyPopAt = AdPause.Unscaled;
            _dailyTutorSpin = false;
            _dailyAdBusy = false;
            _wheelPayMul = 1;
            _wheelX2At = -1f;
            _wheelFlickAt = -1f;
            if (DailyBonus.ClaimedToday)
            {
                _dailyPhase = DailyWheelPhase.Landed;
                int wedge = DailyBonus.SpinWedge;
                _dailyAngle = wedge >= 0 ? DailyBonus.PointerAngle(wedge) : 0f;
            }
            else
            {
                _dailyPhase = DailyWheelPhase.Ready;
                _dailyAngle = 0f;
            }
            Sfx.CardTap();
        }

        void DrawDailyRail(Rect r, float s, bool held)
        {
            if (r.width < 2f) return;
            DailyBonus.Boot();
            float sink = held ? r.height * 0.045f : 0f;
            var plate = new Rect(r.x, r.y + sink, r.width, r.height);
            var tex = DailyMedalTex();
            var icon = DailyBonus.IconState;
            if (icon == DailyBonusIconState.Badge)
            {
                var glow = GlowTex();
                float breathe = 0.5f + 0.5f * Mathf.Sin(AdPause.Unscaled * 2.6f);
                float bloom = plate.width * (0.05f + 0.025f * breathe);
                GUI.color = new Color(0.90f, 0.18f, 0.12f, 0.16f + 0.14f * breathe);
                GUI.DrawTexture(new Rect(plate.x - bloom, plate.y - bloom, plate.width + bloom * 2f, plate.height + bloom * 2f), glow, ScaleMode.ScaleToFit, true);
            }
            GUI.color = new Color(0.08f, 0.05f, 0.02f, 0.34f);
            GUI.DrawTexture(new Rect(plate.x + 3f, plate.y + 5f, plate.width, plate.height), tex, ScaleMode.ScaleToFit, true);
            GUI.color = held ? new Color(0.90f, 0.88f, 0.82f, 1f) : Color.white;
            GUI.DrawTexture(plate, tex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            // One ornament. IconState already excludes the other, and this branch does too.
            if (icon == DailyBonusIconState.Flame)
                DrawDailyStreakFlame(plate);
            else if (icon == DailyBonusIconState.Badge)
            {
                float cx = plate.xMax - plate.width * 0.22f;
                float cy = plate.yMax - plate.width * 0.22f;
                DrawReadyBadge(cx, cy, plate.width);
            }
        }

        // Where the flame art is drawn for a given plate. DrawDailyStreakFlame paints it and
        // RailTapRect covers it, so the tap rect and the picture cannot drift.
        static Rect DailyFlameRect(Rect plate)
        {
            float fh = plate.width * 0.92f;
            float fw = fh * (289f / 672f);
            const float belly = 0.65f;
            float markX = plate.xMax - plate.width * 0.20f;
            float markY = plate.y + plate.width * 0.18f;
            float lift = plate.width * 0.06f;
            return new Rect(markX - fw * 0.5f, markY - fh * belly - lift, fw, fh);
        }

        // Top-right of the round medal. Art is 289×672, so a square letterboxes the fire.
        // belly only hangs the graphic. The digit is BadgeBodyCenter (the belly, not the tip).
        void DrawDailyStreakFlame(Rect plate)
        {
            float fh = plate.width * 0.92f;
            float fw = fh * (289f / 672f);
            var flame = DailyFlameRect(plate);
            int frame = (int)(AdPause.Unscaled * 8f) % FlameFrames;
            if (frame < 0) frame = 0;
            var spr = SpriteCatalog.Flame(frame);
            var tex = spr != null ? spr.texture : null;
            if (tex != null)
                GUI.DrawTexture(flame, tex, ScaleMode.ScaleToFit, true);
            EnsureDailyStyles();
            float numH = fh * 0.32f;
            float numW = Mathf.Max(fw * 2.2f, plate.width * 0.55f);
            _dailyLine.fontSize = RailDigitPx(numW, numH);
            DrawBadgeNumber(FlameRestCenter(flame), DailyBonus.StreakDigits, _dailyLine, new Color(1f, 0.97f, 0.86f), numW, numH, 2);
        }

        static int RailDigitPx(float w, float h)
        {
            int key = Mathf.RoundToInt(w) * 397 ^ Mathf.RoundToInt(h) * 17 ^ DailyBonus.StreakDigits.Length * 13;
            if (key == _railDigitKey) return _railDigitPx;
            _railDigitKey = key;
            EnsureDailyStyles();
            _railDigitPx = FitFont(_dailyLine, DailyBonus.StreakDigits, w * 0.92f, h * 0.92f, 10, 36);
            return _railDigitPx;
        }

        static Texture2D DailyMedalTex()
        {
            if (_dailyMedal != null) return _dailyMedal;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = "DailyMedal"
            };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            float rad = c - 1.2f;
            for (int y = 0; y < n; y++)
            {
                float ny = (y + 0.5f - c) / rad;
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f - c) / rad;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01((1.02f - dist) * rad * 0.45f);
                    if (edge <= 0f) continue;
                    Color col = DailyMedalPixel(nx, ny, dist);
                    col.a *= edge;
                    px[y * n + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _dailyMedal = tex;
            return tex;
        }

        // Gold ring, cream gift, red ribbon. nx/ny are radius units, +y up.
        static Color DailyMedalPixel(float nx, float ny, float dist)
        {
            float up = Mathf.Clamp01(0.5f + ny * 0.5f);
            if (dist > 0.80f)
            {
                float k = Mathf.Clamp01((dist - 0.80f) / 0.20f);
                Color rim = Color.Lerp(new Color(1f, 0.90f, 0.55f, 1f), new Color(0.55f, 0.30f, 0.08f, 1f), k);
                rim = Color.Lerp(rim, new Color(1f, 0.96f, 0.78f, 1f), (1f - k) * up * 0.45f);
                return rim;
            }
            Color face = Color.Lerp(new Color(0.42f, 0.18f, 0.07f, 1f), new Color(0.28f, 0.12f, 0.05f, 1f), ny * 0.5f + 0.5f);
            bool box = nx > -0.36f && nx < 0.36f && ny > -0.42f && ny < 0.28f;
            if (box)
            {
                float shade = Mathf.Clamp01((0.28f - ny) / 0.70f);
                face = Color.Lerp(new Color(1f, 0.96f, 0.84f, 1f), new Color(0.90f, 0.78f, 0.52f, 1f), shade);
                bool ribbon = Mathf.Abs(nx) < 0.09f || Mathf.Abs(ny + 0.04f) < 0.075f;
                if (ribbon)
                    face = Color.Lerp(new Color(0.55f, 0.08f, 0.10f, 1f), new Color(0.86f, 0.18f, 0.16f, 1f), up);
            }
            float bowL = (nx + 0.16f) * (nx + 0.16f) + (ny - 0.40f) * (ny - 0.40f);
            float bowR = (nx - 0.16f) * (nx - 0.16f) + (ny - 0.40f) * (ny - 0.40f);
            float knot = nx * nx * 1.8f + (ny - 0.28f) * (ny - 0.28f);
            if (bowL < 0.018f || bowR < 0.018f || knot < 0.012f)
                face = new Color(0.78f, 0.12f, 0.14f, 1f);
            if ((bowL > 0.010f && bowL < 0.016f) || (bowR > 0.010f && bowR < 0.016f))
                face = Color.Lerp(face, new Color(1f, 0.55f, 0.52f, 1f), 0.65f);
            return face;
        }

        void DrawDailyBonus(float s)
        {
            if (!_dailyOpen) return;
#if UNITY_EDITOR
            if ((_dailyShotQuiet || EditorShotLive) && ShotDailyWheel == 0) return;
#endif
            int chrome = DailyChrome();
            DailyLayout(s, chrome, out var card, out var flower, out var board, out float band, out var collect, out var watch);
            var xBtn = DailyCloseInFrame(card, s);
            bool flowerOn = chrome == 0 && flower.width > 2f;
            var disc = flowerOn ? FlowerDisc(flower, 0f) : flower;
            var claimHit = flowerOn ? FlowerHit(flower, s) : flower;

            float x0 = card.x;
            float y0 = card.y;
            float x1 = card.xMax;
            float y1 = card.yMax;
            if (flowerOn)
            {
                x0 = Mathf.Min(x0, flower.x);
                y0 = Mathf.Min(y0, flower.y);
                x1 = Mathf.Max(x1, flower.xMax);
                y1 = Mathf.Max(y1, flower.yMax);
            }
            if (chrome == 2 || chrome == 3)
            {
                x0 = Mathf.Min(x0, collect.x);
                x1 = Mathf.Max(x1, collect.xMax);
                y1 = Mathf.Max(y1, collect.yMax);
            }
            if (chrome == 3)
            {
                x0 = Mathf.Min(x0, watch.x);
                x1 = Mathf.Max(x1, watch.xMax);
                y1 = Mathf.Max(y1, watch.yMax);
            }
            var swallow = new Rect(x0 - 12f, y0 - 12f, (x1 - x0) + 24f, (y1 - y0) + 24f);

            bool xHit = HitPad(CloseTapRect(xBtn), out bool xHeld);
            bool watchHit = false;
            bool watchHeld = false;
            bool collectHit = false;
            bool collectHeld = false;
            if (chrome == 3 && _wheelPayMul < 2 && !_dailyAdBusy)
                watchHit = HitPad(watch, out watchHeld);
            if ((chrome == 2 || chrome == 3) && !_dailyAdBusy)
                collectHit = HitPad(chrome == 3 && _wheelPayMul >= 2 ? watch : collect, out collectHeld);
            bool claim = false;
            // The tutorial press fade still owns the flower. Keep it sunk under the glove.
            bool claimHeld = _dailyGloveThroughTap;
            if (flowerOn && _dailyPhase != DailyWheelPhase.Spin)
                claim = HitPad(claimHit, out claimHeld);
            HitPad(swallow, out _);
            bool outside = HitPad(new Rect(0f, 0f, PhoneArea.W, PhoneArea.H), out _);
            if (outside && swallow.Contains(PlayPointer.Gui(Event.current))) outside = false;

            float t = AdPause.Unscaled;
            bool closing = _dailyCloseAt >= 0f;
            float closeT = closing ? DailyExitNow() - _dailyCloseAt : 0f;
            float k = 1f;
            float fade = 1f;
            if (closing) DailyExitMotion(closeT, out k, out fade);
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 2.05f);
            var glow = GlowTex();
            // White LEVEL type still reads through a 0.72 scrim in the slot between
            // Collect and Watch Ad. Cover the home behind the daily popup.
            // The exit beat fades this same scrim with the card.
            ModalBlock.Paint(ModalBlock.Id.Daily, new Color(0.04f, 0.03f, 0.02f, 0.98f * fade));

            // Build 86 (Brandon): the wheel appears fully assembled from frame 1. The scale pop
            // scaled the disc and rim, but the outlined labels, star and pointer snap to the
            // pixel grid outside that matrix, so they slid into place: it looked built piece by
            // piece. No per-piece motion now; the wheel art is baked during preload.
            // The close beat is the shared exit: a small ease-in shrink plus a fade.
            _imGuiFade = fade;
            var pivot = flowerOn ? DailyPivot(card, flower) : card.center;
            var prev = GUI.matrix;
            if (k < 0.999f || k > 1.001f)
                PhoneArea.ScaleAround(new Vector2(k, k), pivot);

            DrawDailyFrame(card, board, band, s, breathe, glow);
            EnsureDailyStyles();
            DailyRows(s, board, chrome == 0, out var titleR, out var streakR, out var wheelR);
            EnsureDailyFit(s, titleR, streakR, disc, wheelR.width);
            DrawDailyCopy(titleR, streakR, default, s, breathe, glow);
            DrawDailyWheel(wheelR, s, breathe, glow);
            if (_wheelPayMul >= 2
                && _dailyPhase == DailyWheelPhase.Landed
                && (DailyBonus.Landed || DailyBonus.ClaimedToday))
                DrawWheelX2(wheelR, 0.48f, titleR);
            if (flowerOn)
                DrawDailyClaim(flower, claimHeld, s, t);
            if (chrome == 2 || chrome == 3)
            {
                // Same shared painter as the streak REWARD choice. After the ad doubled the pay only
                // Collect remains, in the wide primary slot.
                bool adOn = chrome == 3 && _wheelPayMul < 2;
                var lay = new OfferButtonsLayout { HasSecondary = adOn };
                if (adOn) { lay.Primary = watch; lay.Secondary = collect; }
                else lay.Primary = chrome == 3 ? watch : collect;
                DrawOfferChoice(lay, adOn, adOn ? watchHeld : collectHeld, collectHeld, fade, s, DailyCollectLabel);
            }
            if (!closing && !_dailyPayHold)
                DrawGiftCloseX(xBtn, xHeld, s);
            GUI.matrix = prev;
            _imGuiFade = 1f;
            GUI.color = Color.white;
            // Coins and the balance sit under the scrim unless they are painted again here.
            DrawDailyPayOverScrim(s);

            if (closing || _dailyPayHold) return;

            if (watchHit)
            {
                StartCoroutine(WatchDailyDouble());
                return;
            }
            if (collectHit)
            {
                ResolveDailyGrant(false);
                return;
            }
            if (claim)
            {
                if (!DailyBonus.OfferReady && DailyBonus.ClaimedToday) ClunkClaimed();
                else StartDailySpin();
                return;
            }
            // The Daily lesson stays on Claim. A miss must not send the glove back to the rail.
            // The X is the explicit escape (DismissDaily keeps the lesson alive until Claim).
            if (xHit || (outside && !_dailyIntroLive)) DismissDaily();
        }

        // 0 claim flower, 1 wheel only, 2 collect bar, 3 collect plus the x2 ad.
        int DailyChrome()
        {
            // The tutorial press is still on Claim. Spin is armed but the flower
            // stays until that fade ends, so the hand is not pointing at empty air.
            if (_dailyGloveThroughTap) return 0;
            if (_dailyPayHold || _dailyCloseAt >= 0f) return 1;
            if (_dailyPhase == DailyWheelPhase.Spin) return 1;
            bool fresh = _dailyPhase == DailyWheelPhase.Landed && DailyBonus.Landed && !DailyBonus.Resolved;
            if (!fresh) return 0;
            if (_dailyTutorSpin || _dailyIntroLive) return 1;
            if (DailyBonus.ShowDouble(Ads.RewardedReady, false)) return 3;
            return 2;
        }

        void TickDailyWheel()
        {
#if UNITY_EDITOR
            if (ShotDailyWheel != 0) return;
#endif
            if (_dailyPhase != DailyWheelPhase.Spin || !_dailyOpen) return;
            // Claim is still under the glove. Starting the clock here would spin the
            // disc before the tap fade finishes.
            if (_dailyGloveThroughTap || _dailySpinAt < 0f) return;
            float dur = DailySpinDur;
            if (dur < 0.2f) dur = 0.2f;
            float u = (AdPause.Unscaled - _dailySpinAt) / dur;
            if (u < 0f) u = 0f;
            if (u >= 1f)
            {
                TickWheelClicks(_dailyAngle, _dailySpinTo);
                _dailyAngle = _dailySpinTo;
                LandDailyWheel();
                return;
            }
            float inv = 1f - u;
            float eased = 1f - inv * inv * inv;
            float angle = Mathf.Lerp(_dailySpinFrom, _dailySpinTo, eased);
            TickWheelClicks(_dailyAngle, angle);
            _dailyAngle = angle;
        }

        // One existing tick per boundary the pointer crosses, and one flick of
        // the same pointer sprite. The count is BoundaryCrossings, so a spin of
        // N wedge-angles clicks N times and the clicks slow with the wheel.
        void TickWheelClicks(float fromDeg, float toDeg)
        {
            int ticks = DailyBonus.BoundaryCrossings(fromDeg, toDeg);
            if (ticks <= 0) return;
            _wheelFlickSign = toDeg >= fromDeg ? -1f : 1f;
            _wheelFlickAt = AdPause.Unscaled;
            for (int n = 0; n < ticks; n++)
                SfxLibrary.Play("tick", 0.22f, 0f);
        }

        void StartDailySpin()
        {
            if (_dailyPhase == DailyWheelPhase.Spin || _dailyAdBusy) return;
            bool tutorial = _dailyIntroLive;
            if (!DailyBonus.TryBeginSpin(tutorial, out int wedge, out _, out bool firstEver))
            {
                if (DailyBonus.ClaimedToday) ClunkClaimed();
                return;
            }
            _wheelPayMul = 1;
            _wheelX2At = -1f;
            _wheelFlickAt = -1f;
            _dailyTutorSpin = tutorial;
            _dailyClaimFirst = firstEver;
            _dailyClaimFollowUp = true;
            _dailyPhase = DailyWheelPhase.Spin;
            _dailySpinFrom = 0f;
            _dailySpinTo = DailyBonus.PointerAngle(wedge) + 360f * 5f;
            _dailyAngle = 0f;
            Sfx.CardTap();
            RescheduleDailyReminder();
            // Fresh-player lesson: the hand is on Claim. Hold the button and the
            // fingertip through the press fade, then start the spin. A glove that
            // never armed still dismisses with the spin, as before.
            if (tutorial && HoldGloveOnClaimTap())
                return;
            _dailySpinAt = AdPause.Unscaled;
            if (tutorial) DismissDailyIntro();
        }

        // Press fade only. The idle cue keeps looping. This pins the fingertip
        // on the seat (beside the word) and fades it there. False when there
        // is no hand to hold, so the caller starts the spin immediately.
        bool HoldGloveOnClaimTap()
        {
            bool live = _gloveAct == TutorGloveAct.Live
                || _gloveAct == TutorGloveAct.Reappear
                || _gloveAct == TutorGloveAct.FadeOutOnTap
                || _gloveAlpha > 0.03f;
            if (!_gloveLockOn || !live) return false;
            _dailyGloveThroughTap = true;
            _dailySpinAt = -1f;
            _gloveShown = _gloveLockAim;
            _gloveDip = 1f;
            _gloveHoldDip = 1f;
            _glovePhase = TapHover + TapPress;
            if (_gloveAct != TutorGloveAct.FadeOutOnTap)
                GloveStartFadeOut();
            if (_gloveAct == TutorGloveAct.FadeOutOnTap)
                return true;
            _dailyGloveThroughTap = false;
            return false;
        }

        // The press fade finished (or the card is leaving). The spin may turn now.
        void FinishClaimGloveTap()
        {
            if (!_dailyGloveThroughTap) return;
            _dailyGloveThroughTap = false;
            if (_dailyOpen && _dailyPhase == DailyWheelPhase.Spin && _dailySpinAt < 0f)
                _dailySpinAt = AdPause.Unscaled;
            DismissDailyIntro();
        }

        void LandDailyWheel()
        {
            _dailyPhase = DailyWheelPhase.Landed;
            _dailyAngle = _dailySpinTo;
            DailyBonus.MarkLanded();
            Sfx.Clink();
            Haptics.Play(Haptics.Tier.Light);
            if (_dailyTutorSpin)
                StartCoroutine(ResolveDailySoon(false, 0.55f));
        }

        IEnumerator ResolveDailySoon(bool doubled, float wait)
        {
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            if (!_dailyOpen || DailyBonus.Resolved) yield break;
            ResolveDailyGrant(doubled);
        }

        IEnumerator WatchDailyDouble()
        {
            if (_dailyAdBusy || _dailyTutorSpin || _dailyIntroLive) yield break;
            if (!DailyBonus.ShowDouble(Ads.RewardedReady, false)) yield break;
            _dailyAdBusy = true;
            try
            {
                int coins = DailyBonus.SpinCoins;
                yield return Ads.Rewarded(Ads.PlacementDailyDouble, coins, false);
                // Ads.LastEarned mirrors the callback. The pay is RewardedGrant.
                if (RewardedGrant.Earned)
                {
                    if (_dailyOpen && RewardedGrant.HasUnapplied)
                    {
                        _wheelPayMul = 2;
                        _wheelX2At = AdPause.Unscaled;
                        float shown = 0f;
                        while (shown < 0.70f && _dailyOpen && RewardedGrant.HasUnapplied)
                        {
                            shown += AdPause.UnscaledDelta;
                            yield return null;
                        }
                    }
                    RewardedGrant.Flush();
                }
                else if (!DailyBonus.Resolved)
                {
                    // Skip or failure pays the documented 1x, even if the popup already closed.
                    if (_dailyOpen) ResolveDailyGrant(false);
                    else if (DailyBonus.TryResolve(false, out int paid) && paid > 0)
                        BeginRewardPay(paid);
                }
            }
            finally
            {
                _dailyAdBusy = false;
            }
        }

        void ResolveDailyGrant(bool doubled)
        {
            if (!_dailyOpen || _dailyPayHold || _dailyCloseAt >= 0f) return;
            if (_wheelPayMul >= 2) doubled = true;
            _wheelPayMul = 1;
            if (_dailyPhase == DailyWheelPhase.Spin)
            {
                _dailyPhase = DailyWheelPhase.Landed;
                _dailyAngle = _dailySpinTo;
            }
            if (!DailyBonus.TryResolve(doubled, out int coins) || coins <= 0)
            {
                EndDailyPopup();
                return;
            }
            BeginRewardPay(coins);
            // The card stays. TickDailyDismiss eases it out after the pay.
            _dailyPayHold = true;
            _dailyTutorSpin = false;
            // Edit-mode suites have no audio host. A clink must not skip the pay.
            if (Application.isPlaying)
            {
                Sfx.Clink();
                Haptics.Play(Haptics.Tier.Medium);
            }
        }

        // Shared exit. closeT 0 is still fully open. The beat is ExitScale / ExitAlpha.
        public static void DailyExitMotion(float closeT, out float scale, out float alpha)
        {
            float span = DailyCloseDur - 0.08f;
            if (span < 0.05f) span = 0.05f;
            float u = PopupMotion.Beat(closeT, 0.08f, span);
            scale = PopupMotion.ExitScale(u);
            alpha = PopupMotion.ExitAlpha(u);
        }

        static Color PopFade(Color c)
        {
            if (_imGuiFade < 0.999f) c.a *= _imGuiFade;
            return c;
        }

        // Screenshot encode hitches Time.unscaledTime. A clip steps captureDeltaTime,
        // so the exit beat follows PlayClock and stays one frame per captured frame.
        float DailyExitNow()
        {
            if (Time.captureDeltaTime > 0f) return PlayClock.Now;
            return AdPause.Unscaled;
        }

        void TickDailyDismiss()
        {
            if (!_dailyOpen) return;
            if (_dailyPayHold)
            {
                if (RewardPayBusy()) return;
                _dailyPayHold = false;
                _dailyCloseAt = DailyExitNow();
            }
            if (_dailyCloseAt < 0f) return;
            if (DailyExitNow() - _dailyCloseAt >= DailyCloseDur)
                EndDailyPopup();
        }

        void EndDailyPopup()
        {
            bool first = _dailyClaimFirst;
            bool follow = _dailyClaimFollowUp;
            _dailyClaimFollowUp = false;
            _dailyGloveThroughTap = false;
            _dailyOpen = false;
            _dailyPopAt = -1f;
            _dailyCloseAt = -1f;
            _dailyPayHold = false;
            _dailyTutorSpin = false;
            _dailyPhase = DailyWheelPhase.Ready;
            _wheelPayMul = 1;
            RescheduleDailyReminder();
            if (follow) StartCoroutine(FinishDailyClaim(first));
        }

        // Pig, balance, and the coin flight, painted after the 0.98 scrim.
        void DrawDailyPayOverScrim(float s)
        {
            if (!_dailyPayHold && _dailyCloseAt < 0f && !_rewardPayLive && _flies.Count == 0) return;
            var icon = HomeCoinIconRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            var prev = GUI.matrix;
            var prevC = GUI.color;
            GUI.matrix = PhoneArea.GuiBase;
            GUI.color = Color.white;
            DrawCoinBalance(s, icon.xMax, icon.center.y, HomeCoinTextLeft(PhoneArea.W, PhoneArea.H, PhoneArea.Safe));
            DrawCoinFly(icon);
            GUI.color = prevC;
            GUI.matrix = prev;
        }

        // Ask card or welcome only after the claim coins, balance, and clink are done.
        IEnumerator FinishDailyClaim(bool firstEver)
        {
            yield return WaitRewardPay();
            if (_restarting) yield break;
            if (DailyReminder.PromptDue())
            {
                if (GatePopup(PopupKind.Ask, false))
                {
                    _dailyAskOpen = true;
                    _dailyAskAt = AdPause.Unscaled;
                }
                NoteWelcomeClaim(firstEver);
                yield break;
            }
            NoteWelcomeClaim(firstEver);
        }

        // First claim only. The ask card, when it is due, is answered before this award.
        void NoteWelcomeClaim(bool firstEver)
        {
            if (!firstEver) return;
            if (PlayerPrefs.GetInt(WelcomeBonusKey, 0) != 0) return;
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive) return;
#endif
            if (_dailyAskOpen)
            {
                PlayerPrefs.SetInt(WelcomePendingKey, 1);
                PlayerPrefs.Save();
                return;
            }
            OfferWelcome();
        }

        // True while the welcome card, its glove, its coin flight, or a deferred
        // grant owns the next home turn. Adoption and the streak board go first.
        bool WelcomeOwnsTurn()
        {
            if (_welcomeOpen || _welcomeGlove || _welcomeQueued) return true;
            if (RewardLessonHold() || AdoptHoldsQueue() || _dailyAskOpen) return false;
            if (PlayerPrefs.GetInt(WelcomeBonusKey, 0) != 0) return false;
            return PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0;
        }

        void OfferWelcome()
        {
            if (PlayerPrefs.GetInt(WelcomeBonusKey, 0) != 0) return;
            if (_welcomeOpen || _welcomeQueued) return;
#if UNITY_EDITOR
            if (_dailyShotQuiet || _pokerPlayrun || EditorShotLive) return;
#endif
            if (!GatePopup(PopupKind.Welcome, false)) return;
            if (DailyReminder.PromptDue() || RewardLessonHold() || AdoptHoldsQueue() || _dailyAskOpen)
            {
                if (PlayerPrefs.GetInt(WelcomePendingKey, 0) == 0)
                {
                    PlayerPrefs.SetInt(WelcomePendingKey, 1);
                    PlayerPrefs.Save();
                }
                return;
            }
            PlayerPrefs.SetInt(WelcomeBonusKey, 1);
            PlayerPrefs.SetInt(WelcomePendingKey, 0);
            PlayerPrefs.Save();
            _welcomeQueued = true;
            Purse.Credit(WelcomeBonusCoins);
            Sfx.Clink();
            Haptics.Play(Haptics.Tier.Medium);
            BeginRewardPay(WelcomeBonusCoins);
            StartCoroutine(OpenWelcomeWhenPaid());
        }

        IEnumerator OpenWelcomeWhenPaid()
        {
            yield return WaitRewardPay();
            if (_restarting)
            {
                _welcomeQueued = false;
                yield break;
            }
#if UNITY_EDITOR
            if (_dailyShotQuiet || EditorShotLive)
            {
                _welcomeQueued = false;
                yield break;
            }
#endif
            _welcomeQueued = false;
            if (!GatePopup(PopupKind.Welcome, false)) yield break;
            _welcomeOpen = true;
            _welcomeAt = AdPause.Unscaled;
            _welcomeGlove = false;
        }

        // Ask card remembered while a lesson owned the screen.
        void OpenAskPopup()
        {
            if (!GatePopup(PopupKind.Ask, false)) return;
            if (_dailyAskOpen || _welcomeOpen) return;
            _dailyAskOpen = true;
            _dailyAskAt = AdPause.Unscaled;
        }

        // Welcome card remembered while a lesson owned the screen.
        // Coins are credited once, inside OfferWelcome, before the card opens.
        void OpenDeferredWelcome()
        {
            if (PlayerPrefs.GetInt(WelcomeBonusKey, 0) != 0)
            {
                if (!GatePopup(PopupKind.Welcome, false)) return;
                if (_welcomeOpen || _restarting) return;
#if UNITY_EDITOR
                if (_dailyShotQuiet || EditorShotLive) return;
#endif
                _welcomeQueued = false;
                _welcomeOpen = true;
                _welcomeAt = AdPause.Unscaled;
                _welcomeGlove = false;
                return;
            }
            OfferWelcome();
        }

        void CloseWelcome()
        {
            _welcomeQueued = false;
            if (!_welcomeOpen) return;
            _welcomeOpen = false;
            _welcomeAt = -1f;
            Sfx.CardTap();
            // Build 51: no glove points at the VIP button after the welcome card. Players
            // find it themselves. The next splash lesson takes its turn right away.
            _welcomeGlove = false;
        }

        // Claimed-state tap: the one cowbell clunk every time, nothing else (no second
        // claim, no reward, no dismissal). b124: no squish and no sparkle burst on the claimed button.
        void ClunkClaimed()
        {
            SfxLibrary.Cowbell();
        }

        // The release sparkle burst belongs to the unclaimed Daily button only.
        public static bool DailyClaimBursts(bool offerReady, bool claimedToday) => offerReady || !claimedToday;

        void DismissDaily()
        {
            if (!_dailyOpen || _dailyPayHold || _dailyCloseAt >= 0f) return;
            // The claim tap already committed the spin. Let the hand finish, then
            // the spin-dismiss path below pays if they leave on the X.
            if (_dailyGloveThroughTap) FinishClaimGloveTap();
            // Leaving after the spin has been picked still pays 1x. The lesson
            // stays until Claim, so an X before the spin does not finish it.
            if (_dailyPhase == DailyWheelPhase.Spin || (DailyBonus.Landed && !DailyBonus.Resolved))
            {
                ResolveDailyGrant(false);
                return;
            }
            Sfx.CardTap();
            EndDailyPopup();
        }

        // Claim flower, same pad DrawDailyBonus hits. Not today's tile.
        static Rect DailyClaimTapRect(float s)
        {
            DailyLayout(s, out _, out var flower, out _, out _);
            return FlowerHit(flower, s);
        }

        // Ease-out cubic, 0.88 → 1. Resting scale is 1, so an already-open card does not drift.
        // Hit rect of a button while its card is still scaling open. k is the
        // open tween (DailyPop), already above 0 on the first frame.
        public static Rect PopupHitDuringOpen(Rect button, Vector2 pivot, float k)
        {
            if (k >= 0.999f || button.width < 2f) return button;
            var c = button.center;
            var sc = pivot + (c - pivot) * k;
            float w = button.width * k;
            float h = button.height * k;
            return new Rect(sc.x - w * 0.5f, sc.y - h * 0.5f, w, h);
        }

        static float DailyPop(float at)
        {
            if (at < 0f) return 1f;
            float u = (AdPause.Unscaled - at) / 0.34f;
            if (u >= 1f) return 1f;
            if (u < 0f) u = 0f;
            float inv = 1f - u;
            return Mathf.Lerp(0.88f, 1f, 1f - inv * inv * inv);
        }

        static Vector2 DailyPivot(Rect card, Rect flower)
        {
            float x0 = Mathf.Min(card.x, flower.x);
            float y0 = Mathf.Min(card.y, flower.y);
            float x1 = Mathf.Max(card.xMax, flower.xMax);
            float y1 = Mathf.Max(card.yMax, flower.yMax);
            return new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        }

        static Rect DailyScaleRect(Rect r, Vector2 pivot, float k)
        {
            if (k >= 0.999f) return r;
            return new Rect(
                pivot.x + (r.x - pivot.x) * k,
                pivot.y + (r.y - pivot.y) * k,
                r.width * k,
                r.height * k);
        }

        // Outermost pixels of the pop-up frame. The wood card, unless the brass band sticks past it.
        static Rect DailyFrameOuter(Rect card, Rect board, float frameBand)
        {
            float x0 = Mathf.Min(card.x, board.x - frameBand);
            float y0 = Mathf.Min(card.y, board.y - frameBand);
            float x1 = Mathf.Max(card.xMax, board.xMax + frameBand);
            float y1 = Mathf.Max(card.yMax, board.yMax + frameBand);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        // Where the avatar looks. Same contact the claim glove taps.
        Vector2 DailyClaimAim(float s)
        {
            DailyClaimGlove(s, out var aim, out _, out _);
            return aim;
        }

        // Centroid of the "Claim" word. Same seat DrawDailyClaim paints.
        public static Vector2 DailyClaimWordCenter(Rect disc)
        {
            float y = disc.y + disc.height * 0.22f;
            float h = disc.height * 0.56f;
            return new Vector2(disc.center.x, y + h * 0.5f);
        }

        // "Claimed" is what the fitter sizes into this fraction of the cap.
        // "Claim" is five of those seven letters, so this is the widest half
        // the drawn word can reach on either side of DailyClaimWordCenter.
        public const float DailyClaimWordFit = 0.72f;
        public const float DailyClaimWordHalfFrac = DailyClaimWordFit * (5f / 7f) * 0.5f;

        // Left of the word center, in cap-widths. The hand comes from the left
        // and the finger trails back that way, so the tip has to clear the
        // glyphs or it covers "Cl". 0.36 is past DailyClaimWordHalfFrac and
        // still on the face (0.14 in from the cap's left edge).
        public const float DailyClaimGloveBeside = 0.36f;

        // Fingertip seat while the Claim cue is up. Same height as the word,
        // far enough left that the finger sits beside the label.
        public static Vector2 DailyClaimGloveSeat(Rect disc)
        {
            float w = Mathf.Max(disc.xMax + 160f, 402f);
            float h = Mathf.Max(disc.yMax + 180f, 874f);
            return GloveOutside(disc, null, w, h, DeviceFit.Ui(w, h));
        }

        // Claim step. Fingertip is beside the word, on the pedestal face.
        // The hand still comes from the left. Never a reward box.
        // _gloveKeepOff holds the wind-up off the face.
        void DailyClaimGlove(float s, out Vector2 aim, out float perchLift, out bool fromLeft)
        {
            DailyLayout(s, out var card, out var flower, out _, out _);
            float k = 1f; // b86: no pop scale (the wheel appears assembled)
            var pivot = DailyPivot(card, flower);
            var disc = DailyScaleRect(FlowerDisc(flower, 0f), pivot, k);
            aim = DailyClaimGloveSeat(disc);
            perchLift = float.NaN;
            fromLeft = true;
            _gloveKeepOff = disc;
        }

        // Claim flower for the glove. The live card passes a chrome so the wheel
        // can sit above two bars instead of the pedestal.
        static void DailyLayout(float s, out Rect card, out Rect flower, out Rect board, out float band)
        {
            DailyLayout(s, 0, out card, out flower, out board, out band, out _, out _);
        }

        // chrome: 0 claim flower, 1 wheel only, 2 collect bar, 3 collect plus x2.
        static void DailyLayout(float s, int chrome, out Rect card, out Rect flower, out Rect board, out float band, out Rect collect, out Rect watch)
        {
            float cardW = StandardPopupWidth(s);
            band = Mathf.Clamp(cardW * 0.05f, 11f * s, 20f * s);
            float boardW = cardW - band * 2f;
            bool flowerOn = chrome == 0;
            float flowerSz = flowerOn ? PopupButtonSize(s, cardW) : 0f;
            float overlap = flowerOn ? PopupCtaOverlap(flowerSz, band + 8f * s) : 0f;
            float reserve = flowerOn ? Mathf.Max(0f, overlap - band) : 0f;
            DailyWheelBoard(s, boardW, reserve, out float boardH, out _, out _, out _);
            float lip = band;
            float cardH = lip + boardH + lip;
            float barH = 0f;
            float barGap = 0f;
            int bars = 0;
            if (chrome == 2 || chrome == 3)
            {
                barGap = 10f * s;
                barH = DailyOfferStackH(s, chrome == 3);
                bars = 1;
            }
            float stack = cardH + (flowerOn ? flowerSz - overlap : 0f) + barGap + barH;
            // b95 (Brandon): the popup used to recenter after the first spin, because the claim
            // flower (chrome 0) gives way to the Collect / Watch bars (chrome 2, 3) and each
            // stack height centered differently. The card is seated once, for the tallest stack
            // any chrome can reach, so its top edge is the final position from the first frame.
            float finalStack = Mathf.Max(stack, DailyTallestStack(s, cardW, band));
            var placed = PlacePopup(s, cardW, finalStack, 0.34f);
            card = new Rect(placed.x, placed.y, cardW, cardH);
            board = new Rect(card.x + (cardW - boardW) * 0.5f, card.y + lip, boardW, boardH);
            flower = flowerOn
                ? new Rect(card.center.x - flowerSz * 0.5f, card.yMax - overlap, flowerSz, flowerSz)
                : default;
            // b110: Daily uses the shared offer layout (same as the streak REWARD choice):
            // the wide primary (Watch Ad 2X, or lone Collect) with the smaller Collect beneath.
            float y = card.yMax + 10f * s;
            collect = default;
            watch = default;
            if (chrome == 2 || chrome == 3)
            {
                var lay = OfferButtons(card.center.x, y, cardW * 0.86f, s, chrome == 3);
                if (chrome == 3) { watch = lay.Primary; collect = lay.Secondary; }
                else collect = lay.Primary;
            }
        }

        // Height of the shared offer buttons stack (primary, plus the secondary when `ad`).
        public static float DailyOfferStackH(float s, bool ad)
        {
            var lay = OfferButtons(0f, 0f, 100f, s, ad);
            return (ad ? lay.Secondary.yMax : lay.Primary.yMax);
        }

        // Tallest stack (card, claim flower or bars) over every chrome 0..3. Chrome independent.
        public static float DailyTallestStack(float s, float cardW, float band)
        {
            float boardW = cardW - band * 2f;
            float best = 0f;
            for (int c = 0; c <= 3; c++)
            {
                bool flowerOn = c == 0;
                float flowerSz = flowerOn ? PopupButtonSize(s, cardW) : 0f;
                float overlap = flowerOn ? PopupCtaOverlap(flowerSz, band + 8f * s) : 0f;
                float reserve = flowerOn ? Mathf.Max(0f, overlap - band) : 0f;
                DailyWheelBoard(s, boardW, reserve, out float boardH, out _, out _, out _);
                float cardH = band + boardH + band;
                float barH = 0f, barGap = 0f;
                int bars = 0;
                if (c == 2 || c == 3) { barH = DailyOfferStackH(s, c == 3); barGap = 10f * s; bars = 1; }
                float stack = cardH + (flowerOn ? flowerSz - overlap : 0f) + barGap + barH;
                if (stack > best) best = stack;
            }
            return best;
        }

        // Audit hook: the card for one chrome.
        public static Rect DailyAuditCard(float s, int chrome)
        {
            DailyLayout(s, chrome, out var card, out _, out _, out _, out _, out _);
            return card;
        }

        static void DailyWheelBoard(float s, float boardW, float reserve, out float boardH, out float titleH, out float streakH, out float wheel)
        {
            float pad = 10f * s;
            titleH = Mathf.Clamp(26f * s, 22f, 36f * s);
            streakH = Mathf.Clamp(16f * s, 14f, 22f * s);
            float gap = 6f * s;
            float inner = boardW - pad * 2f;
            if (inner < 40f) inner = 40f;
            wheel = inner;
            float cap = 520f * s;
            if (wheel > cap) wheel = cap;
            if (reserve < 0f) reserve = 0f;
            // Air for the flapper pin, so the cap sits above the rim and under the streak.
            float air = wheel * PointerAirFrac;
            boardH = pad + titleH + gap + streakH + gap + air + wheel + reserve + pad;
        }

        const float PointerAirFrac = 0.08f;

        // Hub radius as a fraction of the wheel radius (0 at the center, 1 at the rim).
        // The inner disc is this minus the gold ring. "$20,000" (10× at the 1000 cap, doubled)
        // fits that disc with WheelHubPadPx on each side.
        public const float WheelHubOuter = 0.36f;
        public const float WheelHubRing = 0.042f;

        static void DailyRows(float s, Rect board, bool flower, out Rect title, out Rect streak, out Rect wheelR)
        {
            float cardW = StandardPopupWidth(s);
            float band = Mathf.Clamp(cardW * 0.05f, 11f * s, 20f * s);
            float reserve = 0f;
            if (flower)
            {
                float flowerSz = PopupButtonSize(s, cardW);
                float overlap = PopupCtaOverlap(flowerSz, band + 8f * s);
                reserve = Mathf.Max(0f, overlap - band);
            }
            DailyWheelBoard(s, board.width, reserve, out _, out float titleH, out float streakH, out float wheel);
            float pad = 10f * s;
            float gap = 6f * s;
            float x = board.x + pad;
            float w = board.width - pad * 2f;
            float y = board.y + pad;
            title = new Rect(x, y, w, titleH);
            y += titleH + gap;
            streak = new Rect(x, y, w, streakH);
            y += streakH + gap + wheel * PointerAirFrac;
            float side = wheel;
            float room = board.yMax - pad - reserve - y;
            if (side > room) side = room;
            if (side < 8f) side = 8f;
            wheelR = new Rect(board.center.x - side * 0.5f, y, side, side);
        }

        // Shared pop-up frame. Bulbs are not drawn here. flatGold is a flat band
        // with no card slab. DrawPopupInset runs for every caller.
        static void DrawDailyFrame(Rect card, Rect board, float band, float s, float breathe, Texture2D glow, bool flatGold = false)
        {
            float aura = card.width * (0.055f + 0.02f * breathe);
            GUI.color = PopFade(new Color(1f, 0.78f, 0.22f, 0.20f + 0.10f * breathe));
            GUI.DrawTexture(new Rect(card.x - aura, card.y - aura * 0.55f, card.width + aura * 2f, card.height + aura), glow, ScaleMode.ScaleToFit, true);

            var wood = SpriteCatalog.Blanket != null ? SpriteCatalog.Blanket.texture : Texture2D.whiteTexture;
            if (!flatGold)
            {
                float sh = 4f * s;
                GUI.color = PopFade(new Color(0.05f, 0.03f, 0.02f, 0.42f));
                // Right only. Shifting down drew a dark band along the bottom of the gold frame.
                GUI.DrawTexture(new Rect(card.x + sh, card.y, card.width, card.height), wood, ScaleMode.StretchToFill, true);
            }
            GUI.color = PopFade(new Color(0.52f, 0.30f, 0.11f, 1f));
            GUI.DrawTexture(card, wood, ScaleMode.StretchToFill, true);

            var outer = new Rect(board.x - band, board.y - band, board.width + band * 2f, board.height + band * 2f);
            if (flatGold)
            {
                GUI.color = PopFade(new Color(0.74f, 0.52f, 0.16f, 1f));
                GUI.DrawTexture(outer, Texture2D.whiteTexture);
            }
            else
            {
                // Brass band. Bulb screw-lips sit on the outer edge of the pop-up, not this midline.
                GUI.color = PopFade(new Color(0.30f, 0.16f, 0.05f, 1f));
                GUI.DrawTexture(outer, Texture2D.whiteTexture);
                GUI.color = PopFade(new Color(0.74f, 0.52f, 0.16f, 1f));
                float face = 2f * s;
                GUI.DrawTexture(new Rect(outer.x + face, outer.y + face, outer.width - face * 2f, outer.height - face * 2f), Texture2D.whiteTexture);
                float edge = Mathf.Max(1f, 1.6f * s);
                GUI.color = PopFade(new Color(1f, 0.88f, 0.50f, 0.90f));
                GUI.DrawTexture(new Rect(outer.x + face, outer.y + face, outer.width - face * 2f, edge), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(outer.x + face, outer.y + face, edge, outer.height - face * 2f), Texture2D.whiteTexture);
                GUI.color = PopFade(new Color(0.18f, 0.09f, 0.03f, 0.92f));
                GUI.DrawTexture(new Rect(outer.x + face, outer.yMax - face - edge, outer.width - face * 2f, edge), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(outer.xMax - face - edge, outer.y + face, edge, outer.height - face * 2f), Texture2D.whiteTexture);
            }

            GUI.color = PopFade(new Color(0.09f, 0.05f, 0.025f, 1f));
            GUI.DrawTexture(board, wood, ScaleMode.StretchToFill, true);
            DrawPopupInset(board, s, breathe);
            GUI.color = PopFade(new Color(0f, 0f, 0f, 0.50f));
            float shade = 2f * s;
            GUI.DrawTexture(new Rect(board.x, board.y, board.width, shade), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(board.x, board.y, shade, board.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // One title cache for every pop-up. The key is the full-open fit box, not
        // the lamp scale, so a ±2% breathe cannot swap the point size.
        const int PopupTitleSlots = 4;
        static readonly string[] _popTitleTx = new string[PopupTitleSlots];
        static readonly int[] _popTitlePx = new int[PopupTitleSlots];
        static readonly int[] _popTitleLo = new int[PopupTitleSlots];
        static readonly int[] _popTitleHi = new int[PopupTitleSlots];
        static readonly int[] _popTitleMark = new int[PopupTitleSlots];
        static readonly int[] _popTitleW = new int[PopupTitleSlots];
        static readonly int[] _popTitleH = new int[PopupTitleSlots];
        static readonly int[] _popTitleUse = new int[PopupTitleSlots];
        static int _popTitleSerial;

        static int PopupTitleSize(GUIStyle st, string text, float fitW, float fitH, int lo, int hi)
        {
            if (lo > hi) lo = hi;
            int w = Mathf.Max(1, Mathf.RoundToInt(fitW));
            int h = Mathf.Max(1, Mathf.RoundToInt(fitH));
            int mark = FitStamp(st, st != null && st.wordWrap);
            int oldest = 0;
            int oldestUse = int.MaxValue;
            for (int i = 0; i < PopupTitleSlots; i++)
            {
                if (_popTitleUse[i] < oldestUse)
                {
                    oldestUse = _popTitleUse[i];
                    oldest = i;
                }
                if (_popTitleTx[i] != text || _popTitleLo[i] != lo || _popTitleHi[i] != hi
                    || _popTitleMark[i] != mark || _popTitleW[i] != w || _popTitleH[i] != h)
                    continue;
                _popTitleSerial++;
                _popTitleUse[i] = _popTitleSerial;
                return _popTitlePx[i];
            }
            int px = FitFont(st, text, w, h, lo, hi);
            _popTitleTx[oldest] = text;
            _popTitleLo[oldest] = lo;
            _popTitleHi[oldest] = hi;
            _popTitleMark[oldest] = mark;
            _popTitleW[oldest] = w;
            _popTitleH[oldest] = h;
            _popTitlePx[oldest] = px;
            _popTitleSerial++;
            _popTitleUse[oldest] = _popTitleSerial;
            return px;
        }

        static Rect SnapPopupRect(Rect r)
        {
            float x = Mathf.Round(r.x);
            float y = Mathf.Round(r.y);
            float w = Mathf.Round(r.width);
            float h = Mathf.Round(r.height);
            if (w < 1f) w = 1f;
            if (h < 1f) h = 1f;
            return new Rect(x, y, w, h);
        }

        // Shared pop-up title. `rest` is the full-open seat (not the lamp scale).
        // The point size is cached from that seat. The seat snaps to whole pixels.
        // openK scales the snapped seat around pivot only while the card is opening
        // or tucking. openK == 1 leaves the matrix alone, so a later breathe cannot
        // walk the glyphs across a pixel. blackPx < 0 derives the outline from inkFrac.
        static void DrawPopupTitle(
            Rect rest, string text, GUIStyle st, Color fill,
            int lo, int hi, float fitWFrac, float fitHFrac,
            int whitePx, int blackPx, float inkFrac, float minA,
            float openK, Vector2 pivot)
        {
            if (st == null || string.IsNullOrEmpty(text)) return;
            if (fill.a < minA) return;
            if (rest.width < 4f || rest.height < 4f) return;
            var seat = SnapPopupRect(rest);
            if (fitWFrac <= 0f) fitWFrac = 0.92f;
            if (fitHFrac <= 0f) fitHFrac = 0.90f;
            int px = PopupTitleSize(st, text, seat.width * fitWFrac, seat.height * fitHFrac, lo, hi);
            st.fontSize = px;
            int dark;
            if (blackPx >= 0)
                dark = blackPx;
            else
            {
                float frac = inkFrac > 0f ? inkFrac : 0.16f;
                dark = Mathf.Max(2, Mathf.RoundToInt(px * frac));
                if (frac >= 0.15f && dark > 7) dark = 7;
            }
            bool move = openK < 0.9995f || openK > 1.0005f;
            var prev = GUI.matrix;
            if (move)
                GUIUtility.ScaleAroundPivot(new Vector2(openK, openK), pivot);
            StampOutlined(seat, text, st, fill, whitePx, dark, minA);
            if (move) GUI.matrix = prev;
        }

        // Thin gold line just inside the band. Shared-frame pop-ups keep it.
        static void DrawPopupInset(Rect board, float s, float breathe)
        {
            GUI.color = PopFade(new Color(1f, 0.78f, 0.22f, 0.50f + 0.16f * breathe));
            float rim = Mathf.Max(2f, 2.5f * s);
            float line = Mathf.Max(1.5f, 2f * s);
            GUI.DrawTexture(new Rect(board.x + rim, board.y + rim, board.width - rim * 2f, line), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(board.x + rim, board.yMax - rim - line, board.width - rim * 2f, line), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(board.x + rim, board.y + rim, line, board.height - rim * 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(board.xMax - rim - line, board.y + rim, line, board.height - rim * 2f), Texture2D.whiteTexture);
        }

        // Orange marquee around a pop-up. Off unless bulbs is set.
        // Daily Bonus is the only frame that sets it. Call outside the pop-scale
        // matrix so the pre-scaled shell keeps bulb spins round.
        static void DrawPopupBulbs(Rect card, Rect board, float band, float s, float t, Vector2 pivot, float pop, bool bulbs = false)
        {
            if (!bulbs) return;
            var shell = DailyFrameOuter(card, board, band);
            var shellDraw = DailyScaleRect(shell, pivot, pop);
            float bulbPx = Mathf.Max(30f * s, DailyScaleRect(board, pivot, pop).width * 0.085f) * DailyBulbShrink;
            DrawGiftMarquee(shellDraw, s, t, 1f, 0f, 0f, 16, 0f, true, DailyBulbPin, bulbPx);
        }

        static void EnsureDailyStyles()
        {
            if (_dailyTitle != null) return;
            // GUI.skin throws outside OnGUI. A batch suite gets the built-in font.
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
            _dailyTitle = proto != null ? new GUIStyle(proto) : new GUIStyle();
            if (_dailyTitle.font == null)
                _dailyTitle.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _dailyTitle.fontStyle = FontStyle.Bold;
            _dailyTitle.alignment = TextAnchor.MiddleCenter;
            _dailyTitle.wordWrap = false;
            _dailyClaim = new GUIStyle(_dailyTitle);
            _dailyTile = new GUIStyle(_dailyTitle);
            _dailyLine = new GUIStyle(_dailyTitle);
        }

        public static float WheelHubInnerDiameter(float wheelWidth)
        {
            float inner = WheelHubOuter - WheelHubRing;
            if (inner < 0.08f) inner = 0.08f;
            return Mathf.Max(8f, wheelWidth) * inner;
        }

        public static float WheelHubPadPx(float wheelWidth)
        {
            return Mathf.Max(8f, Mathf.Max(8f, wheelWidth) * 0.030f);
        }

        public static float WheelHubBudgetW(float wheelWidth)
        {
            return Mathf.Max(8f, WheelHubInnerDiameter(wheelWidth) - WheelHubPadPx(wheelWidth) * 2f);
        }

        // Full dollars. Money.Format turns 20000 into "$20.0K"; the hub keeps "$20,000".
        public static string WheelHubText(int coins)
        {
            if (coins < 0) coins = 0;
            return "$" + coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static int WheelHubFontFloor(float wheelWidth)
        {
            int floor = Mathf.RoundToInt(Mathf.Max(8f, wheelWidth) * 0.036f);
            if (floor < 16) floor = 16;
            if (floor > 40) floor = 40;
            return floor;
        }

        // Largest size that fits the inner disc. Shrinks only as far as the string needs.
        public static int WheelHubFont(string text, float wheelWidth)
        {
            EnsureDailyStyles();
            float budgetW = WheelHubBudgetW(wheelWidth);
            float budgetH = Mathf.Max(8f, WheelHubInnerDiameter(wheelWidth) * 0.70f);
            int hi = Mathf.RoundToInt(Mathf.Max(8f, wheelWidth) * 0.14f);
            if (hi < 18) hi = 18;
            if (hi > 96) hi = 96;
            int lo = WheelHubFontFloor(wheelWidth);
            if (lo > hi) lo = hi;
            int size = FitFont(_dailyLine, text ?? "", budgetW, budgetH, lo, hi);
            int keep = _dailyLine.fontSize;
            bool wrap = _dailyLine.wordWrap;
            _dailyLine.wordWrap = false;
            var content = new GUIContent(text ?? "");
            while (size > 8)
            {
                _dailyLine.fontSize = size;
                var sz = _dailyLine.CalcSize(content);
                if (sz.x <= budgetW + 0.5f && sz.y <= budgetH + 0.5f) break;
                size--;
            }
            _dailyLine.fontSize = keep;
            _dailyLine.wordWrap = wrap;
            return size;
        }

        public static float WheelHubMeasure(string text, float wheelWidth)
        {
            EnsureDailyStyles();
            int font = WheelHubFont(text, wheelWidth);
            int keep = _dailyLine.fontSize;
            bool wrap = _dailyLine.wordWrap;
            _dailyLine.wordWrap = false;
            _dailyLine.fontSize = font;
            float w = _dailyLine.CalcSize(new GUIContent(text ?? "")).x;
            _dailyLine.fontSize = keep;
            _dailyLine.wordWrap = wrap;
            return w;
        }

        // Radial label box. Stays outside the hub and inside the rim. The box
        // shrinks only when the grown hub would otherwise eat the label.
        public static void WheelLabelMetrics(float wheelWidth, bool jackpot, out float radius, out float boxW, out float boxH)
        {
            float w = Mathf.Max(8f, wheelWidth);
            float hubR = w * WheelHubOuter * 0.5f;
            float rim = w * 0.455f;
            float gap = Mathf.Max(4f, w * 0.014f);
            float room = rim - hubR - gap;
            if (room < w * 0.12f) room = w * 0.12f;
            float wantW = w * (jackpot ? 0.30f : 0.26f);
            boxW = wantW < room ? wantW : room;
            boxH = w * (jackpot ? 0.125f : 0.10f);
            float half = boxW * 0.5f;
            float minRad = hubR + gap + half;
            float maxRad = rim - half;
            float rad = w * 0.32f;
            if (rad < minRad) rad = minRad;
            if (rad > maxRad) rad = maxRad;
            if (rad < 1f) rad = 1f;
            radius = rad;
        }

        // Distance from the wheel center to the pointer tip. Same dip as DrawWheelPointer.
        public static float WheelPointerTipRadius(float wheelWidth)
        {
            float w = Mathf.Max(8f, wheelWidth);
            float pw = w * 0.118f;
            float ph = pw * (WheelPointerH / (float)WheelPointerW);
            float dip = ph * 0.60f;
            return w * 0.5f - dip;
        }

        public static Rect WheelWedgeLabelRect(Rect wheel, int wedge, float clockwiseDegrees) => WheelWedgeLabelRect(wheel, wedge, clockwiseDegrees, false);
        // b103 (Brandon): the landed label used to be pulled inward (and shrunk) once the prize was awarded. Labels are
        // now rigid before, during and after the award; pullTip stays only as an explicit opt-in nobody uses.

        // pullTip: only the LANDED wedge pulls its label inside the pointer tip. During a
        // spin every label keeps its fixed radius and size, so none jumps as it passes
        // under the pointer (b86: labels rigid with the disc).
        public static Rect WheelWedgeLabelRect(Rect wheel, int wedge, float clockwiseDegrees, bool pullTip)
        {
            bool jack = wedge == DailyBonus.JackpotWedge;
            WheelLabelMetrics(wheel.width, jack, out float radius, out float lw, out float lh);
            // The landed wedge points straight at the tip. Pull that one label
            // inside the tip so the amount stays readable. The other wedges keep
            // the full box.
            if (pullTip && wedge == DailyBonus.WedgeUnderPointer(clockwiseDegrees))
            {
                float w = Mathf.Max(8f, wheel.width);
                float outer = WheelPointerTipRadius(w) - Mathf.Max(4f, w * 0.010f);
                float hubR = w * WheelHubOuter * 0.5f;
                float gap = Mathf.Max(4f, w * 0.014f);
                float room = outer - hubR - gap;
                if (room < 8f) room = 8f;
                if (lw > room) lw = room;
                float half = lw * 0.5f;
                radius = hubR + gap + half;
                float maxRad = outer - half;
                if (radius > maxRad) radius = maxRad;
                if (radius < 1f) radius = 1f;
            }
            var at = wheel.center + DailyBonus.WedgeOffset(wedge, clockwiseDegrees, radius);
            return new Rect(at.x - lw * 0.5f, at.y - lh * 0.5f, lw, lh);
        }

        // Axis-aligned bounds of the rotated label. Same clockwise sense as RotateAroundPivot.
        public static Rect WheelWedgeLabelAabb(Rect wheel, int wedge, float clockwiseDegrees)
        {
            var lab = WheelWedgeLabelRect(wheel, wedge, clockwiseDegrees);
            float deg = DailyBonus.WedgeLabelDegrees(wedge, clockwiseDegrees);
            var c = lab.center;
            float hw = lab.width * 0.5f;
            float hh = lab.height * 0.5f;
            float x0 = float.PositiveInfinity;
            float y0 = float.PositiveInfinity;
            float x1 = float.NegativeInfinity;
            float y1 = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -hw : hw;
                float sy = (i & 2) == 0 ? -hh : hh;
                var q = c + DailyBonus.RotateClockwise(new Vector2(sx, sy), deg);
                if (q.x < x0) x0 = q.x;
                if (q.y < y0) y0 = q.y;
                if (q.x > x1) x1 = q.x;
                if (q.y > y1) y1 = q.y;
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static void EnsureDailyFit(float s, Rect titleR, Rect streakR, Rect disc, float wheel)
        {
            int key = PhoneArea.W * 73856093 ^ PhoneArea.H * 19349663
                ^ Mathf.RoundToInt(titleR.width) * 83492791
                ^ Mathf.RoundToInt(disc.width) * 50331653
                ^ Mathf.RoundToInt(wheel) * 2718281
                ^ DailyBonus.StreakLine.Length * 97
                ^ DailyBonus.PayLine.Length * 13;
            if (key == _dailyFitKey) return;
            _dailyFitKey = key;
            _dailyLinePx = FitFont(_dailyLine, DailyBonus.StreakLine, streakR.width * 0.88f, streakR.height * 0.90f, 10, Mathf.Max(12, Mathf.RoundToInt(18f * s)));
            float labelW = Mathf.Max(8f, wheel * 0.26f);
            float labelH = Mathf.Max(8f, wheel * 0.10f);
            _dailyTilePx = FitFont(_dailyTile, "$1,000", labelW, labelH, 8, Mathf.Max(12, Mathf.RoundToInt(22f * s)));
            float jackW = Mathf.Max(8f, wheel * 0.30f);
            float jackH = Mathf.Max(8f, wheel * 0.125f);
            _dailyJackpotPx = FitFont(_dailyTile, "$1,000", jackW, jackH, 10, Mathf.Max(16, Mathf.RoundToInt(28f * s)));
            if (_dailyJackpotPx < _dailyTilePx) _dailyJackpotPx = _dailyTilePx;
            float hubW = Mathf.Max(8f, wheel * 0.22f);
            float hubH = Mathf.Max(8f, wheel * 0.12f);
            _dailyBonusPx = FitFont(_dailyLine, "$10,000", hubW, hubH, 10, Mathf.Max(16, Mathf.RoundToInt(28f * s)));
            float claimW = disc.width > 2f ? disc.width * 0.72f : 80f;
            float claimH = disc.height > 2f ? disc.height * 0.52f : 40f;
            _dailyClaimPx = FitFont(_dailyClaim, "Claimed", claimW, claimH, 12, Mathf.Max(16, Mathf.RoundToInt(30f * s)));
            // Claimed with a countdown: "Claimed" on top, "Ready in H:MM:SS" under it (b134: bigger, bold, one line).
            _dailyCount = DailyCountStyle(_dailyLine);
            DailyClaimFit(_dailyClaim, _dailyCount, disc, s, out _dailyClaimSmallPx, out _dailyCountPx);
        }

        // b134 claimed-label-center. Same face centre as the LEVEL stack (#196 FaceMidFrac): the
        // flower cap's top face sits a little below the cap rect's middle.
        public const float ClaimFaceMidFrac = 0.537f;
        public const float ClaimVerbHFrac = 0.34f;
        public const float ClaimCountHFrac = 0.22f;
        public const float ClaimGapFrac = 0.02f;
        public const float ClaimVerbWFrac = 0.74f;
        public const float ClaimCountWFrac = 0.86f;
        public const string ClaimCountSample = "Ready in 24:00:00";
        static GUIStyle _dailyCount;

        // Bold, never wraps, never clips: the countdown shrinks to fit the width instead.
        public static GUIStyle DailyCountStyle(GUIStyle proto)
        {
            var st = proto != null ? new GUIStyle(proto) : new GUIStyle();
            st.wordWrap = false;
            st.clipping = TextClipping.Overflow;
            st.alignment = TextAnchor.MiddleCenter;
            st.fontStyle = FontStyle.Bold;
            return st;
        }

        // Both lines as one stack, centred horizontally on the disc and vertically on the face mid.
        public static void DailyClaimLabelRects(Rect disc, out Rect verbR, out Rect countR)
        {
            float vh = disc.height * ClaimVerbHFrac;
            float ch = disc.height * ClaimCountHFrac;
            float gap = disc.height * ClaimGapFrac;
            float top = disc.y + disc.height * ClaimFaceMidFrac - (vh + gap + ch) * 0.5f;
            float vw = disc.width * ClaimVerbWFrac;
            float cw = disc.width * ClaimCountWFrac;
            verbR = new Rect(disc.center.x - vw * 0.5f, top, vw, vh);
            countR = new Rect(disc.center.x - cw * 0.5f, top + vh + gap, cw, ch);
        }

        // Font sizes fitted once per layout on the widest countdown, single line (wrap off).
        public static void DailyClaimFit(GUIStyle verbStyle, GUIStyle countStyle, Rect disc, float s, out int verbPx, out int countPx)
        {
            DailyClaimLabelRects(disc, out var v, out var c);
            var vs = new GUIStyle(verbStyle ?? new GUIStyle()) { wordWrap = false, fontStyle = FontStyle.Bold };
            verbPx = FitFont(vs, "Claimed", Mathf.Max(8f, v.width), Mathf.Max(8f, v.height), 12, Mathf.Max(20, Mathf.RoundToInt(40f * s)));
            countPx = FitFont(countStyle, ClaimCountSample, Mathf.Max(8f, c.width), Mathf.Max(8f, c.height), 9, Mathf.Max(14, Mathf.RoundToInt(26f * s)));
        }

        static void DrawDailyCopy(Rect titleR, Rect streakR, Rect bonusR, float s, float breathe, Texture2D glow)
        {
            GUI.color = PopFade(new Color(1f, 0.72f, 0.16f, 0.26f + 0.12f * breathe));
            GUI.DrawTexture(new Rect(titleR.x, titleR.y - 2f * s, titleR.width, titleR.height + 4f * s), glow, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            int titleHi = Mathf.Max(18, Mathf.RoundToInt(34f * s));
            DrawPopupTitle(titleR, "Daily Bonus", _dailyTitle, new Color(1f, 0.96f, 0.78f),
                14, titleHi, 0.90f, 0.90f, 1, -1, 0.10f, 0.04f, 1f, titleR.center);
            _dailyLine.fontSize = _dailyLinePx;
            StampOutlined(streakR, DailyBonus.StreakLine, _dailyLine, new Color(1f, 0.90f, 0.55f), 1, 1);
            string bonus = DailyBonus.BonusLine;
            if (bonus.Length == 0) return;
            _dailyLine.fontSize = _dailyBonusPx;
            StampOutlined(bonusR, bonus, _dailyLine, new Color(1f, 0.86f, 0.42f), 1, 1);
        }

        static string DailyVerb()
        {
            if (DailyBonus.OfferReady) return "Claim";
            if (DailyBonus.ClaimedToday) return "Claimed";
            return "Later";
        }

        static Texture2D _wheelDisc;
        static Texture2D _wheelHi;
        static Texture2D _wheelPointer;

        // One wedge amount, rotated about its own center in GUI space. Outline offsets
        // are in the label's local pixels so they turn with the glyphs. No second
        // rotation, so a neighbor's text cannot land on this wedge.
        void DrawRadialWheelLabel(Rect lab, string text, float deg, bool jack)
        {
            if (string.IsNullOrEmpty(text) || lab.width < 2f || lab.height < 2f) return;
            var prev = GUI.matrix;
            var prevC = GUI.color;
            PhoneArea.RotateAround(deg, lab.center);
            GUI.color = Color.white;
            var body = RimContent(text);
            int dark = jack ? 5 : 2;
            int light = jack ? 2 : 1;
            Paint(_dailyTile, PopFade(new Color(0.08f, 0.04f, 0.02f, 1f)));
            int nd = LabelRim.Count(dark);
            for (int i = 0; i < nd; i++)
            {
                LabelRim.At(dark, i, out int dx, out int dy);
                GUI.Label(new Rect(lab.x + dx, lab.y + dy, lab.width, lab.height), body, _dailyTile);
            }
            if (light > 0)
            {
                Paint(_dailyTile, PopFade(new Color(1f, 0.97f, 0.90f, 1f)));
                int nl = LabelRim.Count(light);
                for (int i = 0; i < nl; i++)
                {
                    LabelRim.At(light, i, out int dx, out int dy);
                    GUI.Label(new Rect(lab.x + dx, lab.y + dy, lab.width, lab.height), body, _dailyTile);
                }
            }
            Paint(_dailyTile, PopFade(new Color(1f, 0.97f, 0.88f, 1f)));
            GUI.Label(lab, body, _dailyTile);
            GUI.matrix = prev;
            GUI.color = prevC;
        }

        void DrawDailyWheel(Rect wheel, float s, float breathe, Texture2D glow)
        {
            if (wheel.width < 8f) return;
            EnsureWheelArt();
            GUI.color = PopFade(Color.white);
            // The claim-tap hold keeps phase Spin so the prize is committed, but the
            // disc stays still until the glove fade ends. Ghosts would read as a turn.
            bool spinning = _dailyPhase == DailyWheelPhase.Spin && !_dailyGloveThroughTap && _dailySpinAt >= 0f;
            bool landed = _dailyPhase == DailyWheelPhase.Landed && (DailyBonus.Landed || DailyBonus.ClaimedToday);
            float angle = _dailyAngle;
            var prev = GUI.matrix;
            if (spinning)
            {
                // Ghosts trail the live disc so a frozen frame still reads as a spin.
                PhoneArea.RotateAround(angle - 36f, wheel.center);
                GUI.color = PopFade(new Color(1f, 0.94f, 0.78f, 0.22f));
                GUI.DrawTexture(wheel, _wheelDisc, ScaleMode.ScaleToFit, true);
                GUI.matrix = prev;
                PhoneArea.RotateAround(angle - 18f, wheel.center);
                GUI.color = PopFade(new Color(1f, 0.96f, 0.86f, 0.42f));
                GUI.DrawTexture(wheel, _wheelDisc, ScaleMode.ScaleToFit, true);
                GUI.matrix = prev;
                GUI.color = PopFade(Color.white);
            }
            PhoneArea.RotateAround(angle, wheel.center);
            GUI.DrawTexture(wheel, _wheelDisc, ScaleMode.ScaleToFit, true);
            GUI.matrix = prev;

            EnsureDailyStyles();
            int level = DailyBonus.HighestLevel;
            for (int i = 0; i < DailyBonus.WedgeCount; i++)
            {
                bool jack = i == DailyBonus.JackpotWedge;
                var lab = WheelWedgeLabelRect(wheel, i, angle, false);
                string text = Money.Format(DailyBonus.Prize(level, i));
                // b86: one font size per label kind (fit once on the fixed box), so sizes are
                // consistent and never change frame to frame while the disc turns.
                var fixedLab = WheelWedgeLabelRect(wheel, i, 0f, false);
                _dailyTile.fontSize = WheelLabelPx(text, jack, fixedLab);
                _dailyTile.fontStyle = FontStyle.Bold;
                // StampOutlined re-rotates a pre-rotated matrix around the rect corner
                // (and pre-multiplies the iPad pillar). Idle labels then leave their
                // wedges and stack. Draw under the same center pivot as the disc.
                DrawRadialWheelLabel(lab, text, DailyBonus.WedgeLabelDegrees(i, angle), jack);
                if (!jack) continue;
                var starAt = wheel.center + DailyBonus.WedgeOffset(i, angle + DailyBonus.JackpotStarLean, wheel.width * 0.36f);
                float tw = 0.55f + 0.45f * Mathf.Sin(AdPause.Unscaled * 3.2f);
                if (_imGuiFade > 0.98f)
                    SparkleFx.DrawAt(starAt, wheel.width * 0.05f, 0.40f + 0.45f * tw, DailyBonus.JackpotStar);
            }

            if (landed && DailyBonus.SpinWedge >= 0)
            {
                GUI.color = PopFade(new Color(1f, 0.92f, 0.45f, 0.55f + 0.15f * breathe));
                GUI.DrawTexture(wheel, _wheelHi, ScaleMode.ScaleToFit, true);
                GUI.color = PopFade(Color.white);
                float aura = wheel.width * (0.04f + 0.015f * breathe);
                GUI.color = PopFade(new Color(1f, 0.84f, 0.28f, 0.22f + 0.10f * breathe));
                GUI.DrawTexture(new Rect(wheel.x - aura, wheel.y - aura, wheel.width + aura * 2f, wheel.height + aura * 2f), glow, ScaleMode.ScaleToFit, true);
                GUI.color = PopFade(Color.white);
            }

            int payMul = _wheelPayMul < 1 ? 1 : _wheelPayMul;
            if (landed && DailyBonus.SpinCoins >= 100)
            {
                int target = DailyBonus.SpinCoins * payMul;
                int shown = WheelHubCount(target);
                string won = WheelHubText(shown);
                float budgetW = WheelHubBudgetW(wheel.width);
                float budgetH = Mathf.Max(8f, WheelHubInnerDiameter(wheel.width) * 0.70f);
                _dailyLine.fontSize = WheelHubFont(WheelHubText(target), wheel.width); // sized on the final total
                var hubR = new Rect(wheel.center.x - budgetW * 0.5f, wheel.center.y - budgetH * 0.5f, budgetW, budgetH);
                StampOutlined(hubR, won, _dailyLine, new Color(1f, 0.95f, 0.72f), 1, 2);
            }

            DrawWheelPointer(wheel);
        }

        // One gold triangle and one round pin. Ticks rotate this same sprite
        // around the pin. There is no second pointer and no extra frame.
        // b86: the win total counts up eased on the ad-excluded clock (AdPause.Unscaled),
        // one step per frame, no skipped jumps at the end, and lands exactly on target.
        public const float HubCountSec = 0.70f;
        int _hubFrom, _hubTo = -1; float _hubAt;
        int WheelHubCount(int target)
        {
            if (target != _hubTo)
            {
                _hubFrom = _hubTo < 0 ? 0 : WheelHubEase(_hubFrom, _hubTo, _hubAt);
                _hubTo = target; _hubAt = AdPause.Unscaled;
            }
            return WheelHubEase(_hubFrom, _hubTo, _hubAt);
        }
        static int WheelHubEase(int from, int to, float at)
        {
            float u = Mathf.Clamp01((AdPause.Unscaled - at) / HubCountSec);
            if (u >= 1f) return to;
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            return Mathf.RoundToInt(Mathf.Lerp(from, to, e));
        }
        public static int HubEaseAt(int from, int to, float u)
        {
            u = Mathf.Clamp01(u); if (u >= 1f) return to;
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            return Mathf.RoundToInt(Mathf.Lerp(from, to, e));
        }

        readonly System.Collections.Generic.Dictionary<string, int> _wheelLabelPx = new System.Collections.Generic.Dictionary<string, int>();
        int _wheelLabelKey;
        int WheelLabelPx(string text, bool jack, Rect fixedLab)
        {
            int key = _dailyTilePx * 31 + _dailyJackpotPx * 7 + Mathf.RoundToInt(fixedLab.width);
            if (key != _wheelLabelKey) { _wheelLabelPx.Clear(); _wheelLabelKey = key; }
            // One size per kind (every plain wedge alike, the jackpot its own), fit to the
            // widest amount of that kind on this wheel.
            string k = (jack ? "J" : "T") + DailyBonus.HighestLevel;
            if (_wheelLabelPx.TryGetValue(k, out int px)) return px;
            int cap = jack ? _dailyJackpotPx : _dailyTilePx;
            int lo = 8; if (lo > cap) lo = cap;
            px = cap;
            for (int i = 0; i < DailyBonus.WedgeCount; i++)
            {
                if ((i == DailyBonus.JackpotWedge) != jack) continue;
                string t = Money.Format(DailyBonus.Prize(DailyBonus.HighestLevel, i));
                int p = FitFont(_dailyTile, t, fixedLab.width * 0.94f, fixedLab.height * 0.90f, lo, cap);
                if (p < px) px = p;
            }
            _wheelLabelPx[k] = px;
            return px;
        }

        void DrawWheelPointer(Rect wheel)
        {
            if (_wheelPointer == null || wheel.width < 8f) return;
            float pw = wheel.width * 0.118f;
            float ph = pw * (WheelPointerH / (float)WheelPointerW);
            Vector2 tipAt = wheel.center + DailyBonus.PointerTipDir * WheelPointerTipRadius(wheel.width);
            Vector2 pinAt = tipAt + DailyBonus.PointerTipDir * ph;
            float top = tipAt.y < pinAt.y ? tipAt.y : pinAt.y;
            var pointer = new Rect(tipAt.x - pw * 0.5f, top, pw, ph);
            float pinFrac = WheelPointerPinFrac();
            var pivot = new Vector2(pointer.center.x, pointer.yMax - pointer.height * pinFrac);
            float flick = _wheelFlickAt < 0f
                ? 0f
                : DailyBonus.PointerFlick(AdPause.Unscaled - _wheelFlickAt, _wheelFlickSign);
            var prev = GUI.matrix;
            PhoneArea.RotateAround(flick, pivot);
            GUI.DrawTexture(pointer, _wheelPointer, ScaleMode.ScaleToFit, true);
            GUI.matrix = prev;
#if UNITY_EDITOR
            if (ShotDailyWheel != 0)
            {
                _shotPointerGui = pointer;
                _shotWheelGui = wheel;
            }
#endif
        }

        // Fraction up the pointer texture where the pin center sits. y=0 is the tip.
        public static float WheelPointerPinFrac()
        {
            float w = WheelPointerW;
            float h = WheelPointerH;
            float pinR = w * 0.155f;
            float margin = w * 0.072f;
            float pinCy = h - margin - pinR;
            return pinCy / h;
        }

        // Top-right of the result (the wheel), same stamp the streak slams down.
        // A title rect pushes the seat below that line. thud stays with the
        // reward card so this draw does not steal its bump.
        void DrawWheelX2(Rect panel, float sparkle, Rect title = default)
        {
            if (panel.width < 6f) return;
            if (_wheelX2At < 0f) _wheelX2At = AdPause.Unscaled;
            float age = AdPause.Unscaled - _wheelX2At;
            float s = DeviceFit.Ui();
            var shake = RewardCardShake(age, s);
            var seat = RewardStampRect(panel, 2);
            seat = BadgeBelowTitle(seat, title);
            seat = WheelBadgeInCorner(seat, title, panel);
            seat.x += shake.x;
            seat.y += shake.y;
            DrawRewardStamp(seat, 2, 1f, age, sparkle, false);
        }

        // Resting x2 seat: the shared stamp on the result, clear of the title
        // and of every wedge label, tucked into the panel's top-right corner.
        public static Rect WheelResultBadgeRect(Rect title, Rect result, int mul)
        {
            return WheelBadgeInCorner(BadgeBelowTitle(RewardStampRect(result, mul), title), title, result);
        }

        // An empty title (the Watch Ad bar) keeps the shared stamp. A wheel that
        // sits under the title moves the seat up into the corner, shrunk so it
        // stays below the title and above every rotated wedge label.
        public static Rect WheelBadgeInCorner(Rect seat, Rect title, Rect wheel)
        {
            if (seat.width < 2f || seat.height < 2f) return seat;
            if (title.width < 2f || title.height < 2f) return seat;
            if (wheel.width < 8f || wheel.height < 8f) return seat;
            if (wheel.yMin < title.yMax - 2f) return seat;

            float labelTop = float.PositiveInfinity;
            int n = DailyBonus.WedgeCount;
            for (int land = 0; land < n; land++)
            {
                float ang = DailyBonus.PointerAngle(land);
                for (int w = 0; w < n; w++)
                {
                    float top = WheelWedgeLabelAabb(wheel, w, ang).yMin;
                    if (top < labelTop) labelTop = top;
                }
            }
            if (labelTop > 1e8f) return seat;
            const float gap = 8f;
            float y0 = title.yMax + 6f;
            float y1 = labelTop - gap;
            float pocket = y1 - y0;
            if (pocket < 8f) return seat;
            float size = seat.width < seat.height ? seat.width : seat.height;
            if (size > pocket) size = pocket;
            float right = title.xMax > wheel.xMax ? title.xMax : wheel.xMax;
            float x = right - size;
            float y = y0;
            if (y + size > y1) y = y1 - size;
            return new Rect(x, y, size, size);
        }

        // Drop the seat so its top clears the title. A miss stays put.
        public static Rect BadgeBelowTitle(Rect seat, Rect title)
        {
            if (seat.width < 2f || seat.height < 2f) return seat;
            if (title.width < 2f || title.height < 2f) return seat;
            if (seat.xMax <= title.xMin || title.xMax <= seat.xMin) return seat;
            if (seat.yMax <= title.yMin || title.yMax <= seat.yMin) return seat;
            float y = title.yMax + 6f;
            seat.y += y - seat.yMin;
            return seat;
        }

        public static void WarmWheelArt() => EnsureWheelArt();

        static void EnsureWheelArt()
        {
            if (_wheelDisc != null) return;
            var trace = StartupTrace.Begin("Wheel.Ensure");
            try
            {
                _wheelDisc = BakeWheelDisc(512);
                _wheelHi = BakeWheelHighlight(512);
                _wheelPointer = BakeWheelPointer(WheelPointerW, WheelPointerH);
            }
            finally
            {
                trace.Dispose();
            }
        }

        public const int WheelPointerW = 160;
        public const int WheelPointerH = 220;

        public static Color32[] WheelPointerPixels(out int w, out int h)
        {
            var px = BakeWheelPointerPixels(WheelPointerW, WheelPointerH);
            w = WheelPointerW;
            h = WheelPointerH;
            return px;
        }

        // Tip at texture y=0 (bottom of the rect, down into the wedge). The round
        // cap is at the top. Widest shoulder sits up by the cap, not at the point.
        public static bool PointerPointsDown(Color32[] px, int w, int h)
        {
            if (px == null || w < 16 || h < 16 || px.Length < w * h) return false;
            int ymin = h;
            int ymax = -1;
            for (int y = 0; y < h; y++)
            {
                if (SpanOf(px, w, y) <= 0) continue;
                if (y < ymin) ymin = y;
                if (y > ymax) ymax = y;
            }
            int spanH = ymax - ymin;
            if (spanH < h / 3) return false;
            int maxS = 0;
            int maxY = ymin;
            for (int y = ymin; y <= ymax; y++)
            {
                int s = SpanOf(px, w, y);
                if (s > maxS)
                {
                    maxS = s;
                    maxY = y;
                }
            }
            if (maxS < w / 3) return false;
            float shoulder = (maxY - ymin) / (float)spanH;
            int tip = SpanOf(px, w, ymin + 1);
            int crown = SpanOf(px, w, ymax - 1);
            int equator = SpanOf(px, w, ymax - spanH / 10);
            int midTip = SpanOf(px, w, ymin + spanH / 8);
            bool sharp = tip * 3 < maxS && midTip > tip && midTip * 2 < maxS;
            bool cap = crown < equator && equator < maxS && equator > tip * 2;
            bool highShoulder = shoulder > 0.55f;
            int tipX = OpaqueCenterX(px, w, ymin + 1);
            bool centered = tipX >= 0 && Mathf.Abs(tipX - w * 0.5f) < w * 0.12f;
            return sharp && cap && highShoulder && centered;
        }

        static int SpanOf(Color32[] px, int w, int y)
        {
            if (y < 0) return 0;
            int n = px.Length / w;
            if (y >= n) return 0;
            int lo = -1;
            int hi = -1;
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (px[row + x].a <= 90) continue;
                if (lo < 0) lo = x;
                hi = x;
            }
            return lo < 0 ? 0 : hi - lo + 1;
        }

        static int OpaqueCenterX(Color32[] px, int w, int y)
        {
            int row = y * w;
            int lo = -1;
            int hi = -1;
            for (int x = 0; x < w; x++)
            {
                if (px[row + x].a <= 90) continue;
                if (lo < 0) lo = x;
                hi = x;
            }
            return lo < 0 ? -1 : (lo + hi) / 2;
        }

        static Texture2D WheelTex(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = name
            };
        }

        static Texture2D BakeWheelDisc(int n)
        {
            var tex = WheelTex("DailyWheel", n, n);
            tex.SetPixels32(WheelDiscPixels(n));
            tex.Apply(false, true);
            return tex;
        }

        // Ruby jackpot with gold trim and one small star. Other wedges stay gold and brown.
        public static Color32[] WheelDiscPixels(int n)
        {
            if (n < 32) n = 32;
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            float rad = c - 1f;
            float starAng = DailyBonus.JackpotWedge * DailyBonus.WedgeArc + DailyBonus.JackpotStarLean;
            float starRad = starAng * Mathf.Deg2Rad;
            float starDist = 0.72f;
            float scx = Mathf.Sin(starRad) * starDist;
            float scy = Mathf.Cos(starRad) * starDist;
            float tip = Mathf.Atan2(scy, scx);
            for (int y = 0; y < n; y++)
            {
                float ny = (y + 0.5f - c) / rad;
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f - c) / rad;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01((1.02f - dist) * rad * 0.5f);
                    if (edge <= 0f) continue;
                    float ang = Mathf.Atan2(nx, ny) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    int wedge = Mathf.FloorToInt((ang + 22.5f) / 45f) % 8;
                    bool jackpot = wedge == DailyBonus.JackpotWedge;
                    Color face = DailyBonus.WedgeFace(wedge, dist);
                    float within = Mathf.Repeat(ang + 22.5f, 45f);
                    float spoke = Mathf.Min(within, 45f - within);
                    if (jackpot && spoke < 2.6f)
                        face = Color.Lerp(DailyBonus.JackpotTrim, face, spoke / 2.6f);
                    else if (spoke < 1.15f)
                        face = Color.Lerp(new Color(0.98f, 0.88f, 0.52f, 1f), face, spoke / 1.15f);
                    if (jackpot && dist > 0.80f && dist < 0.92f)
                    {
                        float band = 1f - Mathf.Abs(dist - 0.86f) / 0.06f;
                        face = Color.Lerp(face, DailyBonus.JackpotTrim, Mathf.Clamp01(band) * 0.85f);
                    }
                    if (jackpot)
                    {
                        float glow = Mathf.Clamp01(1f - spoke / 16f) * Mathf.Clamp01((dist - WheelHubOuter) * 2.2f);
                        face = Color.Lerp(face, new Color(1f, 0.42f, 0.40f, 1f), glow * 0.22f);
                        float sdx = nx - scx;
                        float sdy = ny - scy;
                        float sd = Mathf.Sqrt(sdx * sdx + sdy * sdy);
                        if (sd < 0.10f && sd > 0.048f)
                            face = Color.Lerp(face, DailyBonus.JackpotTrim, (1f - (sd - 0.048f) / 0.052f) * 0.45f);
                    }
                    if (dist > 0.90f)
                    {
                        float k = Mathf.InverseLerp(0.90f, 1f, dist);
                        Color rim = Color.Lerp(new Color(1f, 0.90f, 0.55f, 1f), new Color(0.42f, 0.24f, 0.08f, 1f), k);
                        face = Color.Lerp(face, rim, Mathf.Clamp01((dist - 0.90f) / 0.05f));
                    }
                    if (dist < WheelHubOuter)
                    {
                        float ringIn = WheelHubOuter - WheelHubRing;
                        float k = Mathf.Clamp01(Mathf.InverseLerp(WheelHubOuter, ringIn - 0.02f, dist));
                        face = Color.Lerp(face, new Color(0.30f, 0.16f, 0.06f, 1f), k);
                        if (dist > ringIn && dist < WheelHubOuter)
                            face = Color.Lerp(face, new Color(0.95f, 0.80f, 0.36f, 1f), 0.85f);
                    }
                    if (jackpot && InPointStar(nx, ny, scx, scy, 0.046f, 0.018f, tip))
                        face = DailyBonus.JackpotStar;
                    face.a *= edge;
                    px[y * n + x] = face;
                }
            }
            return px;
        }

        // Five-point star. tipAngle is the direction of one point, in radians.
        static bool InPointStar(float x, float y, float cx, float cy, float outer, float inner, float tipAngle)
        {
            float dx = x - cx;
            float dy = y - cy;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > outer || outer <= 0.0001f) return false;
            float a = Mathf.Atan2(dy, dx) - tipAngle;
            const float sector = Mathf.PI * 2f / 5f;
            float u = Mathf.Repeat(a, sector) / sector;
            float k = u < 0.5f ? u * 2f : (1f - u) * 2f;
            return r <= Mathf.Lerp(outer, inner, k);
        }

        static Texture2D BakeWheelHighlight(int n)
        {
            var tex = WheelTex("DailyWheelHi", n, n);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            float rad = c - 1f;
            for (int y = 0; y < n; y++)
            {
                float ny = (y + 0.5f - c) / rad;
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f - c) / rad;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    if (dist > 0.98f || dist < WheelHubOuter) continue;
                    float ang = Mathf.Atan2(nx, ny) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    float fromTop = ang > 180f ? 360f - ang : ang;
                    if (fromTop > 22.5f) continue;
                    float side = 1f - fromTop / 22.5f;
                    float a = Mathf.Clamp01(side * 1.4f) * Mathf.Clamp01((0.98f - dist) * 8f) * Mathf.Clamp01((dist - WheelHubOuter) * 8f);
                    var col = new Color(1f, 0.94f, 0.62f, 0.72f * a);
                    px[y * n + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BakeWheelPointer(int w, int h)
        {
            var tex = WheelTex("DailyWheelPointer", w, h);
            var px = BakeWheelPointerPixels(w, h);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // y=0 is the tip (down into the wedge). The round pin sits at the top.
        static Color32[] BakeWheelPointerPixels(int w, int h)
        {
            var px = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float pinR = w * 0.155f;
            float margin = w * 0.072f;
            float pinCy = h - margin - pinR;
            float tipY = margin;
            float baseY = pinCy - pinR * 0.70f;
            float baseHalf = w * 0.34f;
            float outline = w * 0.090f;
            float halfO = outline * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color acc = Color.clear;
                    const int k = 2;
                    float step = 1f / k;
                    for (int sy = 0; sy < k; sy++)
                    {
                        for (int sx = 0; sx < k; sx++)
                        {
                            float pxX = x + (sx + 0.5f) * step;
                            float pxY = y + (sy + 0.5f) * step;
                            acc += SamplePointer(pxX, pxY, cx, pinCy, pinR, tipY, baseY, baseHalf, halfO);
                        }
                    }
                    acc /= (k * k);
                    px[y * w + x] = (Color32)acc;
                }
            }
            return px;
        }

        static Color SamplePointer(float x, float y, float cx, float pinCy, float pinR, float tipY, float baseY, float baseHalf, float halfO)
        {
            float dPin = Mathf.Sqrt((x - cx) * (x - cx) + (y - pinCy) * (y - pinCy)) - pinR;
            float dTri = SdTriangle(x, y, cx, tipY, cx + baseHalf, baseY, cx - baseHalf, baseY);
            float d = dPin < dTri ? dPin : dTri;
            float aa = 1.15f;
            if (d > halfO + aa) return Color.clear;
            float v = Mathf.Clamp01((y - tipY) / Mathf.Max(1f, (pinCy + pinR) - tipY));
            float light = Mathf.Clamp01(0.28f + (cx - x) / (baseHalf * 2.2f) * 0.85f + v * 0.45f);
            Color gold = Color.Lerp(new Color(0.70f, 0.44f, 0.10f, 1f), new Color(1f, 0.94f, 0.58f, 1f), light);
            if (dPin < 0f && x < cx && y > pinCy)
            {
                float spec = Mathf.Clamp01(1f + dPin / (pinR * 0.75f));
                gold = Color.Lerp(gold, new Color(1f, 0.98f, 0.82f, 1f), spec * 0.55f);
            }
            Color edge = new Color(0.10f, 0.04f, 0.012f, 1f);
            float fillW = Mathf.Clamp01((-halfO - d) / aa + 1f);
            Color rgb = Color.Lerp(edge, gold, fillW);
            rgb.a = Mathf.Clamp01((halfO + aa - d) / (aa * 2f));
            return rgb;
        }

        // Negative inside. Distance to the nearest edge, signed by the barycentric
        // test, so the exterior cones at the vertices stay empty. The old closest-edge
        // sign filled those cones and left a pin and a gold sliver beside the triangle.
        static float SdTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d0 = DistToSeg(px, py, ax, ay, bx, by);
            float d1 = DistToSeg(px, py, bx, by, cx, cy);
            float d2 = DistToSeg(px, py, cx, cy, ax, ay);
            float d = d0 < d1 ? d0 : d1;
            if (d2 < d) d = d2;
            float c0 = (bx - ax) * (py - ay) - (by - ay) * (px - ax);
            float c1 = (cx - bx) * (py - by) - (cy - by) * (px - bx);
            float c2 = (ax - cx) * (py - cy) - (ay - cy) * (px - cx);
            bool inside = (c0 >= 0f && c1 >= 0f && c2 >= 0f) || (c0 <= 0f && c1 <= 0f && c2 <= 0f);
            return inside ? -d : d;
        }

        static float DistToSeg(float px, float py, float ax, float ay, float bx, float by)
        {
            float ex = bx - ax;
            float ey = by - ay;
            float len = ex * ex + ey * ey;
            float t = len <= 1e-8f ? 0f : Mathf.Clamp01(((px - ax) * ex + (py - ay) * ey) / len);
            float qx = px - (ax + ex * t);
            float qy = py - (ay + ey * t);
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        static void DrawDailyClaim(Rect flower, bool held, float s, float t)
        {
            bool ready = DailyBonus.OfferReady;
            var pressed = GUI.matrix;
            var disc = DrawPopupButton(flower, held, ready, 1f, true, DailyClaimBursts(ready, DailyBonus.ClaimedToday));
            bool count = !ready && DailyBonus.CountdownActive;
            if (count)
            {
                // b134: one centred stack on the top face, bold, heavy dark outline, timer on one line.
                DailyClaimLabelRects(disc, out var verbR, out var cdR);
                var verbSt = _dailyClaim.fontStyle;
                bool verbWrap = _dailyClaim.wordWrap;
                _dailyClaim.fontStyle = FontStyle.Bold;
                _dailyClaim.wordWrap = false;
                _dailyClaim.fontSize = _dailyClaimSmallPx;
                StampOutlined(verbR, DailyVerb(), _dailyClaim, new Color(1f, 0.97f, 0.86f), 0, Mathf.Clamp(Mathf.RoundToInt(_dailyClaimSmallPx * 0.14f), 2, 7));
                _dailyClaim.fontStyle = verbSt;
                _dailyClaim.wordWrap = verbWrap;
                if (_dailyCount == null) _dailyCount = DailyCountStyle(_dailyLine);
                _dailyCount.fontSize = _dailyCountPx;
                StampOutlined(cdR, DailyBonus.CountdownLine, _dailyCount, new Color(1f, 0.93f, 0.62f), 0, Mathf.Clamp(Mathf.RoundToInt(_dailyCountPx * 0.16f), 2, 5));
            }
            else
            {
                var labR = new Rect(disc.x, disc.y + disc.height * 0.22f, disc.width, disc.height * 0.56f);
                _dailyClaim.fontSize = _dailyClaimPx;
                int ink = Mathf.Clamp(Mathf.RoundToInt(_dailyClaimPx * 0.12f), 2, 6);
                StampOutlined(labR, DailyVerb(), _dailyClaim, new Color(0.28f, 0.12f, 0.04f), 2, ink);
            }
            if (!ready)
            {
                GUI.matrix = pressed;
                return;
            }

            var spark = SpriteCatalog.Sparkle;
            var tex = spark != null && spark.texture != null ? spark.texture : null;
            if (tex == null)
            {
                GUI.matrix = pressed;
                return;
            }
            float pulse = 0.82f + 0.18f * Mathf.Sin(t * 5.4f);
            float sz = disc.width * 0.28f * pulse;
            var sr = new Rect(disc.xMax - sz * 0.72f, disc.y - sz * 0.12f, sz, sz);
            var prev = GUI.matrix;
            GUIUtility.RotateAroundPivot(t * 40f, sr.center);
            GUI.color = new Color(1f, 0.96f, 0.75f, 0.92f);
            GUI.DrawTexture(sr, tex, ScaleMode.ScaleToFit, true);
            GUI.matrix = prev;
            GUI.color = Color.white;
            GUI.matrix = pressed;
        }

        // True when Not now should take this point. The open tween has started
        // (k > 0) and the point is on the button. No GUI.
        public static bool NotNowAccepts(bool askOpen, float openK, Rect noButton, Vector2 gui)
        {
            if (!askOpen || openK <= 0.01f || noButton.width < 2f || noButton.height < 2f) return false;
            return noButton.Contains(gui);
        }

        // The boot reminder's Not now. The caller passes the button rect and the
        // point. DrawDailyAsk uses the same decision once HitPad reports the release.
        bool TakeDailyAskNotNow(Rect noButton, Vector2 gui)
        {
            if (!NotNowAccepts(_dailyAskOpen, DailyPop(_dailyAskAt), noButton, gui)) return false;
            CloseDailyAsk(false);
            return true;
        }

        void DrawDailyAsk(float s)
        {
            if (!_dailyAskOpen) return;
#if UNITY_EDITOR
            if (_dailyShotQuiet || EditorShotLive) return;
#endif
            DailyAskLayout(s, out var card, out var body, out var yesR, out var noR);
            // Hits use the open-tween scale from the first frame, so Not now
            // accepts the tap that lands on the button while it is still growing.
            float k = DailyPop(_dailyAskAt);
            // The resting button is live from the first frame of the open tween.
            // A tap on Not now is not waiting for the card to finish growing.
            var yesHit = k > 0.01f ? yesR : PopupHitDuringOpen(yesR, card.center, k);
            var noHit = k > 0.01f ? noR : PopupHitDuringOpen(noR, card.center, k);
            _dailyAskNoHit = noHit;
            _dailyAskNoHitOn = true;
            bool yes = HitPad(yesHit, out bool yesHeld);
            bool no = HitPad(noHit, out bool noHeld);
            var e = Event.current;
            bool onButton = e != null && (yesHit.Contains(PlayPointer.Gui(e)) || noHit.Contains(PlayPointer.Gui(e)));
            if (!onButton)
                HitPad(new Rect(0f, 0f, PhoneArea.W, PhoneArea.H), out _);

            float t = AdPause.Unscaled;
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 2.05f);
            var glow = GlowTex();
            ModalBlock.Paint(ModalBlock.Id.DailyAsk, new Color(0.04f, 0.03f, 0.02f, 0.72f));

            var prev = GUI.matrix;
            if (k < 0.999f)
                GUIUtility.ScaleAroundPivot(new Vector2(k, k), card.center);
            DrawAskFrame(card, s, breathe, glow);
            EnsureAskStyles();
            EnsureAskFit(s, body, yesR);
            DrawAskButton(yesR, DailyAskYes, _dailyAskYesPx, true, yesHeld);
            DrawAskButton(noR, DailyAskNo, _dailyAskNoPx, false, noHeld);
            // The question is dialog copy, inside the card, not a garden tip.
            _dailyAsk.fontSize = _dailyAskBodyPx > 0 ? _dailyAskBodyPx : Mathf.Max(14, Mathf.RoundToInt(18f * s));
            int qInk = Mathf.Max(1, Mathf.RoundToInt(_dailyAsk.fontSize * 0.08f));
            StampOutlined(body, DailyAskCopy, _dailyAsk, new Color(1f, 0.96f, 0.86f), 1, qInk);
            GUI.matrix = prev;
            GUI.color = Color.white;

            if (yes) CloseDailyAsk(true);
            else if (no) TakeDailyAskNotNow(noHit, noHit.center);
        }

        void CloseDailyAsk(bool yes)
        {
            if (!_dailyAskOpen) return;
            _dailyAskOpen = false;
            _dailyAskAt = -1f;
            _dailyAskNoHitOn = false;
            if (yes) DailyReminder.Accept();
            else DailyReminder.Decline();
            Sfx.CardTap();
            if (PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0)
                OfferWelcome();
        }

        // b105 (Brandon): the brass band that DrawAskFrame paints, and one equal air gap inside it, so
        // the buttons sit the same distance from the border on the left, right and bottom.
        public static float AskDrawnBand(float cardW, float s) => Mathf.Clamp(cardW * 0.045f, 10f * s, 18f * s);
        public static float AskInnerAir(float s) => 16f * s;
        public static float AskButtonScale => 0.88f;

        // Pure: the two buttons for a card, equal air to the painted border left, right and bottom.
        public static void AskButtonRects(Rect card, float s, float btnH, out Rect yesR, out Rect noR)
        {
            float band = AskDrawnBand(card.width, s);
            float air = AskInnerAir(s);
            float edge = band + air;
            float gap = 10f * s;
            float btnW = (card.width - edge * 2f - gap) * 0.5f;
            if (btnW < 8f) btnW = 8f;
            float btnY = card.yMax - edge - btnH;
            if (btnY < card.y + edge) btnY = card.y + edge;
            yesR = new Rect(card.x + edge, btnY, btnW, btnH);
            noR = new Rect(yesR.xMax + gap, btnY, btnW, btnH);
        }

        public static void DailyAskLayout(float s, out Rect card, out Rect body, out Rect yesR, out Rect noR)
        {
            EnsureAskStyles();
            float w = StandardPopupWidth(s);
            float band = AskDrawnBand(w, s);
            float pad = band + AskInnerAir(s);
            float innerW = w - pad * 2f;
            if (innerW < 40f) innerW = 40f;
            float btnH = PopupBarHeight(s, w) * AskButtonScale;
            float gap = 10f * s;
            int hi = Mathf.Max(14, Mathf.RoundToInt(18f * s));
            int lo = 11;
            float textH = 28f * s;
            float maxH = PhoneArea.H * 0.48f;
            float chrome = pad * 2f + 12f * s + btnH;
            for (int fs = hi; fs >= lo; fs--)
            {
                BindFit(_dailyAsk, DailyAskCopy, true);
                _fitScratch.fontSize = fs;
                float measured = _fitScratch.CalcHeight(_fitContent, innerW);
                textH = measured;
                if (chrome + measured + 8f * s <= maxH || fs == lo) break;
            }
            float h = chrome + textH + 8f * s;
            if (h > maxH) h = maxH;
            if (h < chrome + 28f * s) h = chrome + 28f * s;
            card = PlacePopup(s, w, h, 0.44f);
            AskButtonRects(card, s, btnH, out yesR, out noR);
            float btnY = yesR.y;
            float bodyTop = card.y + pad;
            float bodyBot = btnY - 12f * s;
            if (bodyBot < bodyTop) bodyBot = bodyTop;
            body = new Rect(card.x + pad, bodyTop, innerW, bodyBot - bodyTop);
        }

        // Same wood frame as daily and welcome. band is the brass width.
        static void DrawAskFrame(Rect card, float s, float breathe, Texture2D glow)
        {
            float band = Mathf.Clamp(card.width * 0.045f, 10f * s, 18f * s);
            var board = new Rect(
                card.x + band,
                card.y + band,
                Mathf.Max(8f, card.width - band * 2f),
                Mathf.Max(8f, card.height - band * 2f));
            DrawDailyFrame(card, board, band, s, breathe, glow);
        }

        static void EnsureAskStyles()
        {
            if (_dailyAsk != null) return;
            _dailyAsk = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _dailyAskBtn = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };
        }

        static void EnsureAskFit(float s, Rect body, Rect btn)
        {
            int key = PhoneArea.W * 19349663 ^ PhoneArea.H * 83492791
                ^ Mathf.RoundToInt(body.width) * 17
                ^ Mathf.RoundToInt(body.height)
                ^ Mathf.RoundToInt(btn.width);
            if (key == _dailyAskFit) return;
            _dailyAskFit = key;
            EnsureAskStyles();
            int hi = Mathf.Max(14, Mathf.RoundToInt(18f * s));
            _dailyAskBodyPx = FitFontWrapped(_dailyAsk, DailyAskCopy, body.width, body.height * 0.92f, 11, hi);
            int yes = FitFont(_dailyAskBtn, DailyAskYes, btn.width * (1f - 2f * PopupWordPadX - 0.06f), btn.height * (1f - 2f * PopupWordPadY - 0.06f), 12, Mathf.Max(16, Mathf.RoundToInt(22f * s)));
            int no = FitFont(_dailyAskBtn, DailyAskNo, btn.width * (1f - 2f * PopupWordPadX - 0.06f), btn.height * (1f - 2f * PopupWordPadY - 0.06f), 12, Mathf.Max(16, Mathf.RoundToInt(22f * s)));
            _dailyAskYesPx = yes < no ? yes : no;
            _dailyAskNoPx = _dailyAskYesPx;
        }

        static void DrawAskButton(Rect r, string label, int px, bool gold, bool held)
        {
            var face = DrawPopupButton(r, held, gold, 1f, false);
            _dailyAskBtn.fontSize = px;
            var ink = gold ? new Color(0.32f, 0.14f, 0.04f, 1f) : new Color(1f, 0.94f, 0.78f, 1f);
            StampOutlined(face, label, _dailyAskBtn, ink, 1, 1);
        }

        void DrawWelcome(float s)
        {
            if (!_welcomeOpen) return;
#if UNITY_EDITOR
            if (_dailyShotQuiet || EditorShotLive) return;
#endif
            WelcomeLayout(s, out var card, out var titleR, out var amtR, out var lineR, out var btn);
            bool thanks = HitPad(btn, out bool held);
            HitPad(new Rect(0f, 0f, PhoneArea.W, PhoneArea.H), out _);

            float t = AdPause.Unscaled;
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 2.05f);
            var glow = GlowTex();
            ModalBlock.Paint(ModalBlock.Id.Welcome, new Color(0.04f, 0.03f, 0.02f, 0.72f));

            float k = DailyPop(_welcomeAt);
            var prev = GUI.matrix;
            if (k < 0.999f)
                GUIUtility.ScaleAroundPivot(new Vector2(k, k), card.center);
            float band = Mathf.Clamp(card.width * 0.045f, 12f * s, 22f * s);
            var board = new Rect(card.x + band, card.y + band, card.width - band * 2f, card.height - band * 2f);
            DrawDailyFrame(card, board, band, s, breathe, glow, true);
            EnsureAskStyles();
            EnsureWelcomeFit(s, titleR, amtR, lineR, btn);
            int welcomeHi = Mathf.Max(22, Mathf.RoundToInt(30f * s));
            DrawPopupTitle(titleR, WelcomeTitle, _dailyAsk, new Color(1f, 0.94f, 0.62f),
                16, welcomeHi, 1f, 0.9f, 1, 2, 0f, 0.04f, 1f, titleR.center);
            _dailyAsk.fontSize = _welcomeAmtPx;
            StampOutlined(amtR, WelcomeAmountText(), _dailyAsk, new Color(1f, 0.86f, 0.28f), 1, 2);
            _dailyAsk.fontSize = _welcomeLinePx;
            int ink = Mathf.Max(2, Mathf.RoundToInt(_welcomeLinePx * 0.10f));
            StampOutlined(lineR, WelcomeLine, _dailyAsk, new Color(1f, 0.96f, 0.78f), 1, ink);
            DrawAskButton(btn, WelcomeThanks, _welcomeBtnPx, true, held);
            GUI.matrix = prev;
            GUI.color = Color.white;
            if (thanks) CloseWelcome();
        }

        // b95 (Brandon): a popup whose bottom edge lands inside the Level button's "LEVEL N" band is
        // lengthened to just under that word, so the lettering never peeks out below the card.
        // The Easy line under it may stay exposed. Cards clear of the band are returned as is.
        public static Rect CoverLevelWord(Rect card, Rect levelRect, float s)
        {
            if (levelRect.width <= 2f) return card;
            var disc = FlowerDiscAudit(levelRect);
            float wordBottom = LevelLettersBottom(disc) + 2f * s;
            float wordTop = disc.y + (disc.height - disc.height * 0.56f) * 0.68f;
            if (card.xMax < levelRect.xMin || card.xMin > levelRect.xMax) return card;
            if (card.yMax <= wordTop - 4f * s || card.yMax >= wordBottom) return card;
            card.height = wordBottom - card.y;
            return card;
        }

        static void WelcomeLayout(float s, out Rect card, out Rect title, out Rect amt, out Rect line, out Rect btn)
        {
            float w = StandardPopupWidth(s);
            float h = Mathf.Max(248f * s, w * 0.50f);
            float capH = Mathf.Min(PhoneArea.H * 0.58f, 360f * s);
            if (h > capH) h = capH;
            if (h < 220f * s && capH > 220f * s) h = 220f * s;
            card = PlacePopup(s, w, h, 0.42f);
            card = CoverLevelWord(card, SplashPress.LayoutLevel(PhoneArea.W, PhoneArea.H, PhoneArea.Safe).Rect, s);
            h = card.height;
            float band = Mathf.Max(10f, 12f * s);
            float pad = band + 16f * s;
            float btnH = PopupBarHeight(s, w);
            float innerW = w - pad * 2f;
            float y = card.y + pad;
            float titleH = 32f * s;
            float amtH = 40f * s;
            title = new Rect(card.x + pad, y, innerW, titleH);
            y += titleH;
            amt = new Rect(card.x + pad, y, innerW, amtH);
            y += amtH + 4f * s;
            float btnY = card.yMax - pad - btnH;
            line = new Rect(card.x + pad, y, innerW, Mathf.Max(36f, btnY - y - 8f * s));
            btn = new Rect(card.x + pad, btnY, innerW, btnH);
        }

        static void EnsureWelcomeFit(float s, Rect title, Rect amt, Rect line, Rect btn)
        {
            int key = PhoneArea.W * 83492791 ^ PhoneArea.H * 19349663
                ^ Mathf.RoundToInt(line.width) * 13
                ^ Mathf.RoundToInt(line.height)
                ^ Mathf.RoundToInt(btn.width);
            if (key == _welcomeFit) return;
            _welcomeFit = key;
            EnsureAskStyles();
            _welcomeAmtPx = FitFont(_dailyAsk, WelcomeAmountText(), amt.width, amt.height * 0.92f, 18, Mathf.Max(26, Mathf.RoundToInt(40f * s)));
            _welcomeLinePx = FitFontWrapped(_dailyAsk, WelcomeLine, line.width * 0.92f, line.height * 0.92f, 13, Mathf.Max(16, Mathf.RoundToInt(20f * s)));
            _welcomeBtnPx = FitFont(_dailyAskBtn, WelcomeThanks, btn.width * 0.8f, btn.height * 0.62f, 14, Mathf.Max(16, Mathf.RoundToInt(22f * s)));
        }

#if UNITY_EDITOR
        static bool DailyShotSentinel()
        {
            return EditorShotLive
                || System.IO.File.Exists("/tmp/flock-five-shot")
                || System.IO.File.Exists("/tmp/flock-five-level6")
                || System.IO.File.Exists("/tmp/flock-five-streak-shot")
                || System.IO.File.Exists("/tmp/flock-five-consumer-tour")
                || System.IO.File.Exists("/tmp/flock-five-poker-run")
                || System.IO.File.Exists("/tmp/flock-five-poker-faces")
                || System.IO.File.Exists("/tmp/flock-five-poker-feel")
                || System.IO.File.Exists("/tmp/flock-five-poker-stamp")
                || System.IO.File.Exists("/tmp/flock-five-poker-punches")
                || System.IO.File.Exists("/tmp/flock-five-gift-shot")
                || System.IO.File.Exists("/tmp/flock-five-hand-qa")
                || System.IO.File.Exists("/tmp/flock-five-hive-inspect")
                || System.IO.File.Exists("/tmp/flock-five-birds-shot")
                || System.IO.File.Exists("/tmp/flock-five-leaves-shot")
                || System.IO.File.Exists("/tmp/flock-five-sparrow-shot")
                || System.IO.File.Exists("/tmp/flock-five-ice-shot")
                || System.IO.File.Exists("/tmp/flock-five-storm-shot")
                || System.IO.File.Exists("/tmp/flock-five-finale")
                || System.IO.File.Exists("/tmp/flock-five-oasis-shot");
        }
#endif
    }
}
