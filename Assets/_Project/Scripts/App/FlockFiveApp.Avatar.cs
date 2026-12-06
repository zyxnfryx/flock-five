using System.Collections.Generic;
using UnityEngine;

namespace FlockFive
{
    // Opaque wingspan of one sprite, in GUI y-down. In-game named birds pass the
    // camera screen rect of that sprite as the sheet. Home and adopt use the same
    // quad DrawCatalogBird draws, so flying and resting do not share one box.
    public static class BirdNameTag
    {
        public struct Span
        {
            public float U0, U1, V0, V1;
            public bool Ok;
            public float MidU => (U0 + U1) * 0.5f;
            public float BotV => V1;
        }

        static readonly Dictionary<int, Span> _span = new Dictionary<int, Span>();

        public static bool TrySpan(Sprite spr, out Span span)
        {
            span = default;
            var tex = spr != null ? spr.texture : null;
            if (tex == null || !tex.isReadable || tex.width < 2 || tex.height < 2) return false;
            int id = tex.GetInstanceID();
            if (id != 0 && _span.TryGetValue(id, out span)) return span.Ok;
            span = Measure(tex);
            if (id != 0) _span[id] = span;
            return span.Ok;
        }

        // Alpha above the fringe. A wide sheet is sampled every other pixel.
        static Span Measure(Texture2D tex)
        {
            var span = new Span();
            int w = tex.width;
            int h = tex.height;
            var px = tex.GetPixels32();
            if (px == null || px.Length < (long)w * h) return span;
            int step = (w > 800 || h > 800) ? 2 : 1;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y += step)
            {
                int row = y * w;
                for (int x = 0; x < w; x += step)
                {
                    if (px[row + x].a <= 40) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0) return span;
            int pad = step - 1;
            if (minX > pad) minX -= pad;
            else minX = 0;
            if (minY > pad) minY -= pad;
            else minY = 0;
            maxX = Mathf.Min(w - 1, maxX + pad);
            maxY = Mathf.Min(h - 1, maxY + pad);
            span.U0 = minX / (float)w;
            span.U1 = (maxX + 1) / (float)w;
            span.V0 = 1f - (maxY + 1) / (float)h;
            span.V1 = 1f - minY / (float)h;
            span.Ok = span.U1 > span.U0 && span.V1 > span.V0;
            return span;
        }

        public static bool TryVisual(Sprite spr, Rect sheet, bool faceLeft, out Rect visual)
        {
            visual = default;
            if (!TrySpan(spr, out var span) || sheet.width < 1f || sheet.height < 1f) return false;
            var tex = spr.texture;
            var fit = FitSheet(sheet, tex.width, tex.height);
            float u0 = span.U0;
            float u1 = span.U1;
            if (faceLeft)
            {
                float flip = 1f - u1;
                u1 = 1f - u0;
                u0 = flip;
            }
            float x0 = fit.x + u0 * fit.width;
            float x1 = fit.x + u1 * fit.width;
            float y0 = fit.y + span.V0 * fit.height;
            float y1 = fit.y + span.V1 * fit.height;
            if (x1 < x0)
            {
                float swap = x0;
                x0 = x1;
                x1 = swap;
            }
            visual = new Rect(x0, y0, Mathf.Max(1f, x1 - x0), Mathf.Max(1f, y1 - y0));
            return true;
        }

        // Same letterbox as GUI.DrawTexture ScaleToFit.
        static Rect FitSheet(Rect sheet, float texW, float texH)
        {
            if (texW < 1f || texH < 1f || sheet.width < 1f || sheet.height < 1f) return sheet;
            float sa = sheet.width / sheet.height;
            float ta = texW / texH;
            if (ta > sa)
            {
                float h = sheet.width / ta;
                return new Rect(sheet.x, sheet.y + (sheet.height - h) * 0.5f, sheet.width, h);
            }
            float w = sheet.height * ta;
            return new Rect(sheet.x + (sheet.width - w) * 0.5f, sheet.y, w, sheet.height);
        }

        public static Rect Place(float centerX, float visualBottom, float width, float height, float gap)
        {
            if (width < 1f) width = 1f;
            if (height < 1f) height = 1f;
            return new Rect(centerX - width * 0.5f, visualBottom + gap, width, height);
        }

        // Pose offset from the bird center, not a screen point. A glide then
        // carries the tag with the bird, and flap frames do not buzz it.
        public static void Follow(ref float x, ref float bottom, ref bool ready, float wantX, float wantBottom, float dt)
        {
            if (!ready)
            {
                x = wantX;
                bottom = wantBottom;
                ready = true;
                return;
            }
            if (dt <= 0f) return;
            float k = 1f - Mathf.Exp(-6f * dt);
            x += (wantX - x) * k;
            bottom += (wantBottom - bottom) * k;
        }
    }

    // Home bird stays off until level 1 is cleared (flockfive.next >= 1) and the
    // player has adopted. The first splash: the bird flies beside the right-hand
    // twig, a tap lands it, then the shared glove points at the perched bird.
    // The twig is a FromRight limb: root off the right edge, bird facing center.
    // Done on the name page leaves it there. Daily's glove waits until that
    // perch is settled. Kit is splash-only. The logo orbit stays.
    public sealed partial class FlockFiveApp
    {
        const string AvatarNamePref = "flockfive.avatar.name";
        const string AvatarAdoptedPref = "flockfive.avatar.adopted";
        const string AvatarKitPref = "flockfive.avatar.kit";
        const string AvatarNamedPref = "flockfive.avatar.named";
        // Set only when Play leaves the greet or the look. Level 1 otherwise
        // boots to nothing (b131). Cleared when the name is saved.
        const string ChainLookParkPref = "flockfive.chain.look";
        const string AdoptGreetLine = CaptionLayout.AdoptGreetLine;
        const string AdoptLookLine = "Tap your bird for a closer look.";
        const string AdoptNameLine = "Please give me a name!";
        const string AvatarRenameLine = "What should we call them?";
        const string AvatarDoneLabel = "Done";
        const int AvatarNameMax = 12;
        // Tip pad of branch.png (the outer end). The splash draws the limb mirrored
        // (FromRight), so this end points toward the screen and the root stays on
        // the right edge. Seat 2 is the middle pad and is not the home perch.
        const int HomeBranchTip = 4;
        static int HomeBranchAnchor() => HomeBranchTip;
        // Root through the tip. Pixels, origin top-left of the sheet. The cut root
        // is the low-x end; the draw mirror puts that end off the right edge.
        const float HomeTwigX0 = 40f;
        const float HomeTwigX1 = 1240f;
        const float HomeTwigTop = 200f;
        const float HomeTwigBot = 490f;
        const float HomeTwigTexW = 1280f;
        const float HomeTwigTexH = 720f;
        // 2.75x sits inside the 2.5–3x ask. Kept so older notes still name it.
        const float AvatarGrow = 2.75f;
        // Home splash body. 1.48× a garden bird (1024px @ 280ppu × BirdScale).
        // ~14% up from 1.30. Feet stay on the pad: LimbBirdSeated lifts the
        // center by RestLift × birdPx, then PerchAnchor sinks a fixed fraction.
        // First sight and the bird after naming share this. Swatches do not.
        const float HomeAvatarMul = 1.48f;
        // Flap sheets are 1536px on the 1024 rest canvas, same ppu. DrawCatalogBird
        // grows the quad by this, so a waiting center needs the wider reach.
        const float HomeFlapFit = 1536f / 1024f;
        // Home twig scale. Half a garden limb (WoodScaleX by 0.50). PlaceHomeBranch
        // uses this once and does not grow the wood to clear the rail.
        const float AvatarBranchMul = 0.5f;
        const float AvatarPlateMul = 0.65f;

        static readonly string[] AvatarNames = { "Rosie", "Goldie", "Pip", "Plum", "Peach" };
        static readonly string[] AvatarBad =
        {
            "fuck", "shit", "bitch", "asshole", "bastard", "damn", "crap", "piss",
            "dick", "cunt", "slut", "whore"
        };

        enum AdoptStep { Off, Fly, Look, Settle }

        // Off the wood the avatar flies. Landing ends on the perch, then the
        // glove may point. Folded wings are only Perched or GlovePointing.
        enum AvatarPose { Flying, Landing, Perched, GlovePointing }

        AdoptStep _adoptStep;
        AvatarPose _avatarPose = AvatarPose.Perched;
        bool _adoptOwed;
        bool _adoptLive;
        Rect _adoptLineR;
        float _adoptPx;
        int _adoptPick = -1;
        float _adoptClock;
        float _adoptIcon;
        // Daily's glove and caption wait until the adopted bird is perched.
        bool _birdSettledOnBranch = true;
        BirdColor _adoptCol = BirdColor.Gold;
        string _adoptName = "";
        readonly float[] _adoptHop = new float[5];
        readonly Vector2[] _adoptShown = new Vector2[5];
        Vector2 _avatarLandFrom;
        Vector2 _avatarLandTo;
        float _avatarLandT;
        float _avatarPerchHold;
        bool _avatarLandGlove;
        // Greet caption has been dismissed. The look line is up while the bird
        // may still be flying to the tip. A LEVEL tap sets this and does not Load.
        bool _adoptGreetDone;
        // How many times this session resumed the look, then Tap Daily.
        int _chainLookRuns;
        bool _lookResumedThisVisit;
        bool _dailyResumedThisVisit;
        int _chainDailyRuns;
        Rect _adoptBirdR;

        bool _avatarRename;
        bool _avatarRenameFocus;
        string _avatarRenameText = "";
        Rect _avatarRenameR;
        Rect _avatarFieldR;
        Rect _avatarDoneR;
        // Interactive controls on the name plate, filled by RegisterAvatarPlate
        // from the same rects DrawAvatarRename paints. The hit test does not
        // list them, so a new control is exempt only when it is registered here.
        readonly System.Collections.Generic.List<Rect> _plateControls = new System.Collections.Generic.List<Rect>(8);
        Rect _avatarPlateR;
        // Pose offset from the bird center. Not a screen point, so a glide
        // does not leave the tag behind.
        float _nameTagDx;
        float _nameTagDy;
        bool _nameTagReady;
        int _nameTagFrame = -1;
        float _adoptTagDx;
        float _adoptTagDy;
        bool _adoptTagReady;
        int _adoptTagFrame = -1;
        float _avatarTail;
        int _avatarOpenFrame = -1;
        int _avatarKitN;
        readonly Rect[] _avatarSwatch = new Rect[5];
        readonly Rect[] _avatarKitR = new Rect[3];
        readonly int[] _avatarKitId = new int[3];

        static int _avatarBowArt = -1;
        static int _avatarCrownArt = -1;

        static Texture2D _avatarPlateTex;
        static Texture2D _avatarFieldTex;
        static GUIStyle _avatarField;
        static GUIContent _avatarTagContent;

        static bool AvatarAdopted()
        {
            return PlayerPrefs.GetInt(AvatarAdoptedPref, 0) != 0;
        }

        bool AvatarHomeOn()
        {
            if (_adoptLive) return false;
            // b131: a resumed look step owns the bird until it is named, even before its turn comes.
            if (_adoptStep == AdoptStep.Look) return false;
            if (LevelData.NextPlay < 1) return false;
            return AvatarAdopted();
        }

        // Hive, poker, daily, welcome, and the ask. The avatar page is not one of these.
        bool HomeLessonUp()
        {
            if (_hiveIntroLive || _pokerIntroLive || _dailyIntroLive) return true;
            if (_welcomeOpen || _welcomeGlove || _dailyAskOpen) return true;
            return false;
        }

        // Daily, hive, and poker wait until the bird, then its name, have finished.
        // One caption at a time: greet, naming, then Tap Daily.
        bool AdoptHoldsQueue()
        {
            if (_avatarRename) return true;
            if (_adoptLive || _adoptStep != AdoptStep.Off) return true;
            return _adoptOwed && !AvatarAdopted() && LevelData.NextPlay >= 1;
        }

        // The post-level captions. Gear and Play stay tappable through all three.
        bool HomeChainOpen()
        {
            if (_avatarRename || _adoptLive || _adoptStep != AdoptStep.Off) return true;
            return _dailyIntro || _dailyIntroLive;
        }

        bool BirdSettledOnBranch() => _birdSettledOnBranch;

        // The open Daily card holds the bird on the fixed pad. It does not resize it.
        bool DailyCardHoldsBird() => _dailyOpen && _avatarPlaced;

        // 0 none, 1 bow, 2 crown. Out of range stays bare. Never writes a garden kit.
        static int SavedAvatarKit()
        {
            int k = PlayerPrefs.GetInt(AvatarKitPref, 0);
            if (k < 0 || k > 2) return 0;
            return k;
        }

        // Missing flag: an older save that already has a name is not prompted again.
        static bool AvatarNeedsName()
        {
            return NeedsNameFor(PlayerPrefs.GetInt(AvatarNamedPref, -1), PlayerPrefs.GetString(AvatarNamePref, ""));
        }

        // Pure form of AvatarNeedsName so tests can cover it without touching PlayerPrefs.
        public static bool NeedsNameFor(int namedFlag, string savedName)
        {
            if (namedFlag == 1) return false;
            if (namedFlag == 0) return true;
            return ClipAvatarName(savedName).Length == 0;
        }

        // The single shared check for the VIP rail button/badge: it stays out of the new-player
        // intro (streak award, avatar reveal, banner) and appears once the name picker is done.
        static bool VipRailNameGateOpen() => !AvatarNeedsName();

        static bool AvatarBowArt()
        {
            if (_avatarBowArt >= 0) return _avatarBowArt == 1;
            var spr = SpriteCatalog.Bow;
            _avatarBowArt = spr != null && spr.texture != null && spr.texture.width >= 32 ? 1 : 0;
            return _avatarBowArt == 1;
        }

        static bool AvatarCrownArt()
        {
            if (_avatarCrownArt >= 0) return _avatarCrownArt == 1;
            var spr = SpriteCatalog.Crown;
            _avatarCrownArt = spr != null && spr.texture != null && spr.texture.width >= 32 ? 1 : 0;
            return _avatarCrownArt == 1;
        }

        static string AvatarSuggestion(BirdColor c)
        {
            int i = (int)c;
            if (i < 0 || i >= AvatarNames.Length) return AvatarNames[1];
            return AvatarNames[i];
        }

        static string SavedAvatarName()
        {
            string n = ClipAvatarName(PlayerPrefs.GetString(AvatarNamePref, ""));
            if (n.Length == 0 || AvatarNameDirty(n)) return AvatarSuggestion(SavedAvatar());
            return n;
        }

        static string AvatarTagName(string name, BirdColor col)
        {
            if (string.IsNullOrEmpty(name)) name = AvatarSuggestion(col);
            name = ClipAvatarName(name);
            if (name.Length == 0) name = AvatarSuggestion(col);
            return name;
        }

        static float AvatarPlateH(float s) => 28f * s * AvatarPlateMul;

        static float AvatarPlateW(float icon, float s) =>
            Mathf.Max(54f * s * AvatarPlateMul, icon * 0.92f * AvatarPlateMul);

        static float AvatarPlateDrop(float s) => AvatarPlateH(s) + 1f * s;

        void AvatarChannel(float s, out float left, out float right)
        {
            float L = Mathf.Max(16f * s, PhoneArea.Safe.xMin + 10f);
            float safeRight = Mathf.Max(0f, PhoneArea.W - PhoneArea.Safe.xMax);
            float R = PhoneArea.W - Mathf.Max(16f * s, safeRight + 10f);
            void Eat(Rect r)
            {
                if (r.width < 2f || r.height < 2f) return;
                if (r.center.x < PhoneArea.W * 0.5f)
                    L = Mathf.Max(L, r.xMax + 8f * s);
                else
                    R = Mathf.Min(R, r.xMin - 8f * s);
            }
            Eat(HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe));
            Eat(SplashHiveRect());
            Eat(SplashPokerRect());
            Eat(SplashDailyRect());
            var vip = SplashNoAdsRect();
            Eat(vip);
            if (vip.width > 2f) Eat(SplashNoAdsRibbon(vip));
            // A collapsed gap stays between the rails. Opening it to the screen
            // edges put the name plate on Daily and VIP.
            if (R < L)
            {
                float edge = R;
                L = edge;
                R = edge;
            }
            left = L;
            right = R;
        }

        // Play during the greet, the look, or Tap Daily does not finish them.
        // The save is the record: look while the bird is adopted and unnamed,
        // Tap Daily while the greet has been seen and the coach key is still 0.
        void ParkHomeChainForPlay()
        {
            if (_avatarRename || !HomeChainOpen()) return;
            bool look = _adoptLive && (_adoptStep == AdoptStep.Fly || _adoptStep == AdoptStep.Look);
            if (!look) return;
            PlayerPrefs.SetInt(ChainLookParkPref, 1);
            PlayerPrefs.Save();
        }

        bool ChainLookParked()
        {
            if (PlayerPrefs.GetInt(ChainLookParkPref, 0) == 0) return false;
            if (AdoptResume.LookOwed(AvatarAdopted(),
                PlayerPrefs.GetInt(AvatarNamedPref, -1),
                ClipAvatarName(PlayerPrefs.GetString(AvatarNamePref, "")).Length > 0))
                return true;
            PlayerPrefs.DeleteKey(ChainLookParkPref);
            return false;
        }

        void ArmAdopt()
        {
            // One Home press opens from the glove release and from HitHud.
            // The first call already resumed the look and cleared the park.
            // Resetting here would leave the step Off with the count already at 1.
            if (_lookResumedThisVisit && _adoptLive && _adoptStep == AdoptStep.Look)
                return;
            _adoptLive = false;
            _adoptStep = AdoptStep.Off;
            _adoptOwed = false;
            _adoptPick = -1;
            CloseAvatarRename();
            var boot = AdoptResume.Plan(LevelData.NextPlay, AvatarAdopted(),
                PlayerPrefs.GetInt(AvatarNamedPref, -1),
                ClipAvatarName(PlayerPrefs.GetString(AvatarNamePref, "")).Length > 0);
            // The save wins. flockfive.chain.look resumes the look after a kill
            // even while garden 1 is still uncleared.
            if (boot == AdoptBoot.ResumeLook || ChainLookParked())
            {
                ResumeAdoptLook();
                return;
            }
            if (LevelData.NextPlay < 1)
            {
                _birdSettledOnBranch = true;
                return;
            }
            if (AvatarAdopted())
            {
                _birdSettledOnBranch = true;
                return;
            }
            _adoptOwed = true;
            _birdSettledOnBranch = false;
        }

        // b131: a fresh process found a bird that was adopted but never named (the app was
        // backgrounded mid-adoption and reclaimed). The scene is memory-only, so rebuild the look step:
        // saved color and suggested name, bird on the wood, glove on it, name picker still required.
        // AdoptHoldsQueue holds Daily, hive and poker until Done is pressed.
        void ResumeAdoptLook()
        {
            var col = SavedAvatar();
            int pick = (int)col;
            if (pick < 0 || pick > 4) pick = 1;
            _adoptOwed = true;
            _adoptLive = false;
            _adoptStep = AdoptStep.Look;
            _adoptClock = 0f;
            _adoptPick = pick;
            _adoptCol = col;
            _adoptName = SavedAvatarName();
            _avatarCol = col;
            _avatarPose = AvatarPose.GlovePointing;
            _avatarLandGlove = false;
            _avatarPerchHold = 0f;
            _adoptGreetDone = true;
            _adoptLive = true;
            // Home can be opened from the glove release and from HitHud.
            // Count the look once per visit. Load clears the mark.
            if (!_lookResumedThisVisit)
            {
                _chainLookRuns++;
                _lookResumedThisVisit = true;
            }
            // One resume, in-session or after a kill. A second Home must not
            // play the look again off the same Play.
            PlayerPrefs.DeleteKey(ChainLookParkPref);
            _adoptBirdR = default;
            _birdSettledOnBranch = false;
            _coachFade = 0f;
            _gloveReady = false;
            _gloveVis = false;
            float s = DeviceFit.Ui();
            var seed = HomeWanderBounds(s, HomeAvatarIcon(s)).center;
            for (int i = 0; i < 5; i++)
            {
                _adoptHop[i] = 0f;
                _adoptShown[i] = seed;
            }
        }

        bool AdoptTurn()
        {
            if (_adoptStep == AdoptStep.Settle)
                return _splash && _home == HomeFace.Splash && !GamePause.Paused && !Ads.IsBusy;
            if (_adoptStep == AdoptStep.Off)
            {
                if (!_adoptOwed || AvatarAdopted()) return false;
                if (LevelData.NextPlay < 1) return false;
                return SplashLessonRoom();
            }
            if (!_splash || _home != HomeFace.Splash || GamePause.Paused || Ads.IsBusy) return false;
            return SplashLessonRoom();
        }

        void TickAdopt()
        {
            // Kit stills drive the wander themselves. AdoptTurn is false while
            // EditorShotLive, which used to drop the flight and leave a perched bird.
#if UNITY_EDITOR
            if (_shotForceAdopt)
            {
                _adoptLive = true;
                return;
            }
#endif
            if (!AdoptTurn())
            {
                // b131: a pause, an ad or the resume swallow holds the step (as Daily does), so the glove
                // gate and the name picker stay up across a background trip.
                if (_adoptLive && _adoptStep != AdoptStep.Settle && !HoldLiveLesson())
                {
                    _adoptLive = false;
                    _gloveVis = false;
                }
                return;
            }
            bool was = _adoptLive;
            if (_adoptStep == AdoptStep.Off)
                BeginAdopt();
            if (!was)
            {
                _gloveReady = false;
                _gloveVis = false;
            }
            _adoptLive = true;
            float dt = Mathf.Clamp(AdPause.UnscaledDelta, 0f, 0.05f);
            _adoptClock += dt;
            _coachFade = Mathf.Min(1f, _coachFade + dt / TipPill.FadeIn);
            TickAdoptMotion(dt);
        }

        void BeginAdopt()
        {
            _adoptStep = AdoptStep.Fly;
            _adoptClock = 0f;
            _adoptPick = 1;
            _avatarPose = AvatarPose.Flying;
            _avatarLandGlove = false;
            _avatarPerchHold = 0f;
            _adoptGreetDone = false;
            _adoptBirdR = default;
            _birdSettledOnBranch = false;
            _adoptCol = BirdColor.Gold;
            _adoptName = AvatarSuggestion(_adoptCol);
            _coachFade = 0f;
            _gloveReady = false;
            _gloveVis = false;
            CloseAvatarRename();
            // Same prefs the old accept path wrote, so a later splash does not ask again.
            MarkAdopted(_adoptCol, _adoptName);
            float s = DeviceFit.Ui();
            var seed = HomeWanderBounds(s, HomeAvatarIcon(s)).center;
            for (int i = 0; i < 5; i++)
            {
                _adoptHop[i] = 0f;
                _adoptShown[i] = seed;
            }
        }

        void TickAdoptMotion(float dt)
        {
            float s = DeviceFit.Ui();
            _avatarTail = AvatarPlateDrop(s);
            int pick = _adoptPick;
            if (pick < 0 || pick > 4) pick = 1;
            PlaceHomeBranch(s);
            float icon = HomeAvatarIcon(s);
            _adoptIcon = icon;
            _adoptPx = _limbPx;
            var perch = AvatarHomePoint();

            if (_avatarPose == AvatarPose.Flying)
            {
                var box = HomeWanderBounds(s, icon);
                var p = HomeWanderPoint(box, _adoptClock, out bool face);
                _adoptShown[pick] = p;
                _avatarPos = p;
                _avatarFaceLeft = face;
            }
            else if (_avatarPose == AvatarPose.Landing)
            {
                StepAvatarLand(dt, s);
                _adoptShown[pick] = _avatarPos;
            }
            else
            {
                _adoptShown[pick] = perch;
                _avatarPos = perch;
                _avatarPerchIx = HomeBranchAnchor();
                _avatarFaceLeft = perch.x >= PhoneArea.W * 0.5f;
                if (_avatarPose == AvatarPose.Perched && _avatarLandGlove)
                {
                    _avatarPerchHold -= dt;
                    if (_avatarPerchHold <= 0f)
                    {
                        _avatarPose = AvatarPose.GlovePointing;
                        _adoptStep = AdoptStep.Look;
                        _avatarLandGlove = false;
                        _gloveReady = false;
                        _gloveVis = false;
                    }
                }
            }
            if (_adoptHop[pick] > 0f)
                _adoptHop[pick] = Mathf.Max(0f, _adoptHop[pick] - dt / 0.36f);
        }

        // Color, suggested name, and adopted. named stays 0 until Done on the page.
        void MarkAdopted(BirdColor col, string birdName)
        {
            PlayerPrefs.SetInt(AvatarNamedPref, 0);
            SaveAvatar(col, birdName);
        }

        void BeginSettle()
        {
            _adoptStep = AdoptStep.Settle;
            _avatarPose = AvatarPose.Perched;
            _avatarLandGlove = false;
            _gloveVis = false;
            _gloveReady = false;
            GUIUtility.keyboardControl = 0;
            PlaceHomeBranch(DeviceFit.Ui());
            _avatarPos = AvatarHomePoint();
            FinishAdopt();
        }

        void FinishAdopt()
        {
            if (_adoptStep != AdoptStep.Settle) return;
            _birdSettledOnBranch = true;
            float s = DeviceFit.Ui();
            _avatarTail = AvatarPlateDrop(s);
            FillAvatarPerches(s);
            _avatarPos = AvatarHomePoint();
            _avatarPerchIx = HomeBranchAnchor();
            _avatarPlaced = true;
            _avatarCross = false;
            _avatarCrossing = false;
            _avatarGliding = false;
            _avatarHold = false;
            _avatarTutor = false;
            _avatarFaceLeft = _avatarPos.x >= PhoneArea.W * 0.5f;
            _avatarHappy = 0f;
            _avatarFlapT = 0f;
            _avatarPreenT = 0f;
            _avatarCol = _adoptCol;
            _avatarPose = AvatarPose.Perched;
            _avatarClock = 0f;
            _avatarBobPhase = 0f;
            _avatarNextGlide = 4.8f;
            _avatarNextFlap = 2.4f;
            _awayOn = false;
            _avatarDrew = true;
            _gloveVis = false;
            _gloveReady = false;
            _coachFade = 0f;
            _adoptPx = 0f;
            _adoptIcon = 0f;
            _adoptLive = false;
            _adoptOwed = false;
            _adoptStep = AdoptStep.Off;
            GUIUtility.keyboardControl = 0;
        }

        void SaveAvatar(BirdColor col, string name)
        {
            PlayerPrefs.SetInt(AvatarPref, (int)col);
            PlayerPrefs.SetString(AvatarNamePref, name);
            PlayerPrefs.SetInt(AvatarAdoptedPref, 1);
            PlayerPrefs.Save();
        }

        // Gold seat: the clear splash band, snug to the wrapped line. Not a full-width bar.
        Rect AdoptCaptionRect(float s)
        {
            // Item 11b: across the top, centered on the screen right under the title
            // (the shared HomeTopCaptionY), snug plate, at most two short lines.
            string line = AdoptCaptionLine();
            float safe = CaptionLayout.SafeTextWidth(PhoneArea.W, PhoneArea.H);
            float maxW = Mathf.Min(safe, PhoneArea.W * 0.64f);
            if (maxW < 48f) maxW = 48f;
            var fit = FitLessonText(line, maxW, 4096f, 12, LessonFontHi(s), PhoneArea.W, PhoneArea.H);
            var hang = CaptionLayout.BoxPad(PhoneArea.H);
            var snug = CaptionLayout.MeasureSnug(CoachLineStyle(), fit.Shown, fit.Font, hang.x, hang.y);
            float w = Mathf.Max(48f, snug.TextW);
            var text = new Rect(PhoneArea.W * 0.5f - w * 0.5f, HomeTopCaptionY(s) + hang.y, w, Mathf.Max(24f, snug.TextH));
            return SeatAroundText(text, s);
        }

        // Below the HUD row: clear of the title and the coin balance.
        float HomeTopCaptionY(float s)
        {
            float title = TopHud() + (56f * 2f + 4f) * s;
            var coins = HomeCoinInk(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            float bottom = coins.height > 2f ? coins.yMax : title;
            return Mathf.Max(title, bottom) + 14f * s;
        }

        // Greet until a LEVEL tap or the perch glove. Each sentence latches once.
        string AdoptCaptionLine()
        {
            // b123: no "a bird followed you home" while the badger stands on the pedestal; go straight to the next line.
            if (_adoptGreetDone || _avatarPose == AvatarPose.GlovePointing
                || BadgerSitter.Visible(BadgerOwed(), _bgLeap.Live, BadgerShotHidden()))
                return AdoptLookLine;
            return AdoptGreetLine;
        }

        bool AdoptGreetUp()
        {
            if (!_adoptLive || _avatarRename) return false;
            return AdoptCaptionLine() == AdoptGreetLine;
        }

        // Any tap during the greet (StepTapGate's any-tap step, GateAdoptGreet) dismisses that
        // sentence; the tap is eaten, so LEVEL does not start. In the air, the bird flies to
        // the tip and the glove poses fresh once it perches. On the wood, the glove step starts.
        void AdvanceAdoptGreet()
        {
            NoteLessonDismiss(CoachStep.AdoptGreet);
            _adoptGreetDone = true;
            int pick = _adoptPick;
            if (pick < 0 || pick > 4) pick = 1;
            if (_avatarPose == AvatarPose.Flying)
                BeginAvatarLand(_adoptShown[pick], AvatarHomePoint(), true);
            else if (_avatarPose != AvatarPose.Landing)
            {
                _avatarPose = AvatarPose.GlovePointing;
                _adoptStep = AdoptStep.Look;
                _avatarLandGlove = false;
                _gloveReady = false;
                _gloveVis = false;
            }
        }

        // Same latch SeatTutorialCaption uses for the greet and look lines, so the
        // branch, the bubble, and ClearGloveOfCaption share one plate.
        Rect SeatedAdoptCaption(float s)
        {
            var pref = AdoptCaptionRect(s);
            string line = AdoptCaptionLine();
            return SeatTutorialCaption(line, s, pref.y, pref.width, pref.height, pref.y, pref.x);
        }

        void AdoptLayout(float s, out Rect caption, out Rect row, out float icon, out Rect field, out Rect keep)
        {
            caption = SeatedAdoptCaption(s);
            _adoptLineR = caption;
            PlaceHomeBranch(s);
            icon = HomeAvatarIcon(s);
            _adoptIcon = icon;
            _adoptPx = _limbPx;
            HomeTwigRect(_limbCenter, _limbW, _limbH, out row);
            field = default;
            keep = default;
        }

        void DrawAdoptScene(float s)
        {
            if (!_adoptLive && _adoptStep != AdoptStep.Settle) return;
            AdoptLayout(s, out _, out _, out _, out _, out _);
            float greetIcon = HomeAvatarIcon(s);
            _adoptIcon = greetIcon;

            // Tap is claimed in HitAdoptTutor, before the LEVEL flower.
            DrawHomeLimbSide(false);
            DrawAdoptBirds(s, greetIcon);
            if (_avatarRename) return;
            DrawAdoptBubble(AdoptCaptionLine(), s);
            // b125 round 2 (Brandon, build 124 live iPhone): the greet glove was posed on the bird
            // (AdoptPlaceGlove, since a63ce456) but only GlovePointing painted it, so the greet
            // showed no hand. Paint it on the greet too.
            if (_avatarPose == AvatarPose.GlovePointing || AdoptGreetUp())
                DrawTutorOverlay(s);
        }

        void DrawAdoptBubble(string line, float s)
        {
            if (CoachResetHolds()) return;
            var bubble = _adoptLineR;
            if (bubble.width < 2f) return;
            int pk = _adoptPick < 0 || _adoptPick > 4 ? 1 : _adoptPick;
            float ic = HomeAvatarIcon(s);
            var bc = AdoptBirdCenter(pk, ic, s, out _);
            // The arriving bird is the subject. She flies beside the right-hand
            // twig (HomeWanderBounds). The greet tip sits in the bottom band.
            Rect subj = new Rect(bc.x - ic * 0.7f, bc.y - ic * 0.7f, ic * 1.4f, ic * 1.4f);
            // The band is below her perch, so it need not dodge the bird.
            CapSpot("adopt.greet"); PaintCoachCaption(line, bubble, s, 12, LessonFontHi(s), default, false, StandardCaptionSlack);
        }

        // Before DrawFlowerPlay. HitHomeFirst Uses the press so the LEVEL flower
        // cannot arm on that finger. Look opens the closer-look card. Fly lands.
        void HitAdoptTutor(float s)
        {
            if (!_adoptLive || _avatarRename) return;
            // Any press dismisses "Look, a bird followed you home!" The look
            // step still wants the bird. keepTips used to eat a mid-screen tap
            // without stepping, so daily and poker never came up.
            var tap = Event.current;
            if (tap != null && tap.type == EventType.MouseDown && tap.button == 0 && AdoptGreetUp())
            {
                AdvanceAdoptGreet();
                tap.Use();
                return;
            }
#if UNITY_WEBGL && DEVELOPMENT_BUILD
            if (DevLevelSkip.KeepTipsArmed && _adoptStep == AdoptStep.Look
                && HitHomeFirst(new Rect(0f, 0f, PhoneArea.W, PhoneArea.H), out _))
            {
                NoteAdoptLook();
                return;
            }
#endif
            int pick = _adoptPick;
            if (pick < 0 || pick > 4) return;
            float icon = HomeAvatarIcon(s);
            if (_avatarPose == AvatarPose.Flying)
            {
                if (HitAdoptBird(pick, icon))
                    BeginAvatarLand(_adoptShown[pick], AvatarHomePoint(), true);
                return;
            }
            if (_avatarPose == AvatarPose.GlovePointing)
                HitAdoptBirds(icon);
        }

        // Same center DrawAdoptBirds uses, hop included. No bob: PerchAnchor is the
        // shared rest seat, so the adopt bird sits on the branch like the home bird.
        Vector2 AdoptBirdCenter(int i, float icon, float s, out bool onPerch)
        {
            onPerch = AvatarPoseOnWood() && _adoptHop[i] <= 0.05f;
            var c = PerchAnchor(_adoptShown[i], icon, onPerch, _adoptHop[i], 14f * s);
            // Build 86 (Brandon): the arriving bird hovered BELOW the high banner
            // under the title, on screen, as in earlier builds.
            // d5d6ee30 moved the painted pill over the LEVEL words, and this push
            // then parked Goldie at the bottom over the hibiscus (TF125).
            // Brandon 2026-12-05: the tip lives in the bottom band and Goldie
            // stays at her right-hand perch. Only push under a tip that actually
            // sits above or on her natural seat.
            if (_adoptLive && _bannerLastFrame >= Time.frameCount - 2 && _bannerLast.width > 2f)
            {
                float bodyTop = c.y - icon * 0.7f;
                bool tipHitsBird = _bannerLast.yMin < c.y + icon * 0.55f && _bannerLast.yMax > bodyTop;
                if (tipHitsBird)
                {
                    float under = _bannerLast.yMax + icon * 0.62f + 6f * s;
                    if (c.y < under) { c.y = Mathf.Min(under, PhoneArea.H - icon); onPerch = false; }
                }
            }
            return c;
        }

        bool AdoptLookRects(float icon, out Rect bird, out Rect plate)
        {
            bird = default;
            plate = default;
            if (_avatarRename) return false;
            if (_adoptStep != AdoptStep.Look) return false;
            int i = _adoptPick;
            if (i < 0 || i > 4) return false;
            float s = DeviceFit.Ui();
            float drawIcon = HomeAvatarIcon(s);
            if (drawIcon < 8f) drawIcon = icon;
            if (drawIcon < 8f) return false;
            float pad = HomeBirdHitPad * s;
            var c = AdoptBirdCenter(i, drawIcon, s, out bool onPerch);
            bird = new Rect(c.x - drawIcon * 0.5f - pad, c.y - drawIcon * 0.5f - pad, drawIcon + pad * 2f, drawIcon + pad * 2f);
            bool faceLeft = c.x >= PhoneArea.W * 0.5f;
            bool wings = BirdIdle.UseFlyingPose(onPerch, false);
            float clock = _adoptClock + i * 0.17f;
            plate = NameTagRect(c, drawIcon, s, _adoptCol, _adoptName, faceLeft, wings, clock, false);
            return bird.width > 2f;
        }

        // Window GUI point. True when this tap is the bird or its name plate,
        // so the home gate leaves it for naming.
        bool AdoptLookOwnsTap(Vector2 windowGui)
        {
            if (!AdoptLookRects(HomeAvatarIcon(DeviceFit.Ui()), out var bird, out var plate)) return false;
            if (bird.width > 2f && bird.Contains(windowGui)) return true;
            return plate.width > 2f && plate.Contains(windowGui);
        }

        // The look tap, with no IMGUI event. The home gate calls this on release
        // so naming opens before that gate can send the player back into a level.
        bool TakeAdoptLookTap(Vector2 windowGui)
        {
            if (!AdoptLookOwnsTap(windowGui)) return false;
            NoteAdoptLook();
            return _avatarRename;
        }

        void HitAdoptBirds(float icon)
        {
            if (!AdoptLookRects(icon, out var r, out var plate)) return;
            bool birdHit = HitHomeFirst(r, out _);
            bool plateHit = plate.width > 2f && HitHomeFirst(plate, out _);
            if (!birdHit && !plateHit) return;
            NoteAdoptLook();
        }

        // The look tap. Opens the closer look once. A second tap does not settle the bird.
        void NoteAdoptLook()
        {
            if (!_adoptLive || _avatarRename) return;
            int i = _adoptPick;
            if (i < 0 || i > 4) return;
            _adoptHop[i] = 1f;
            Sfx.Chirp(_adoptCol);
            OpenAvatarRename();
        }

        void DrawAdoptBirds(float s, float icon)
        {
            _adoptBirdR = default;
            int i = _adoptPick;
            if (i < 0 || i > 4) return;
            float drawIcon = HomeAvatarIcon(s);
            if (drawIcon < 8f) drawIcon = icon;
            var c = AdoptBirdCenter(i, drawIcon, s, out bool onPerch);
            // In the air, face the way it is moving. On the wood, face center.
            // Right half faces left. DrawAvatarBird does the shared flip.
            bool traveling = _avatarPose == AvatarPose.Flying || _avatarPose == AvatarPose.Landing;
            bool faceLeft = traveling ? _avatarFaceLeft : c.x >= PhoneArea.W * 0.5f;
            var prev = GUI.color;
            GUI.color = Color.white;
            float clock = _adoptClock + i * 0.17f;
            _adoptBirdR = DrawAvatarBird(_adoptCol, SavedAvatarKit(), c, drawIcon, faceLeft, onPerch, clock, false, BirdIdle.KitSlotAdopt);
            GUI.color = prev;
            if (onPerch)
            {
                bool wings = BirdIdle.UseFlyingPose(onPerch, false);
                DrawAvatarPlate(c, drawIcon, _adoptName, s, _adoptCol, faceLeft, wings, clock, false);
            }
            if (SavedAvatarKit() != 0)
                SparkleFx.DrawKitBird(_adoptBirdR, faceLeft, DeviceFit.Ui(), !onPerch);
        }

        bool HitAdoptBird(int i, float icon)
        {
            if (i < 0 || i > 4) return false;
            float s = DeviceFit.Ui();
            float pad = 8f * s;
            var c = _adoptShown[i];
            var r = new Rect(c.x - icon * 0.55f - pad, c.y - icon * 0.55f - pad, icon * 1.1f + pad * 2f, icon * 1.1f + pad * 2f);
            return HitHomeFirst(r, out _);
        }

        void DismissAvatarRename(float s)
        {
            if (!_avatarRename || Event.current == null) return;
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0) return;
            AvatarRenameLayout(s, out _, out _, out _);
            if (_avatarRenameR.Contains(PlayPointer.Gui(Event.current))) return;
            CloseAvatarRename();
            Event.current.Use();
        }

        void OpenAvatarRename()
        {
            if (_avatarRename) return;
            // The look tap is how a first bird gets its name. A bird already
            // saved opens the same page when the player comes Home.
            bool look = _adoptLive && _adoptStep == AdoptStep.Look;
            if (!AvatarAdopted() && !look) return;
            _avatarRename = true;
            _avatarRenameText = SavedAvatarName();
            _avatarRenameFocus = AvatarNeedsName();
            _avatarOpenFrame = Time.frameCount;
            _gloveVis = false;
            _gloveReady = false;
        }

        void CloseAvatarRename()
        {
            if (!_avatarRename && string.IsNullOrEmpty(_avatarRenameText)) return;
            _avatarRename = false;
            _avatarRenameText = "";
            _avatarRenameFocus = false;
            GUIUtility.keyboardControl = 0;
        }

        void CommitAvatarRename()
        {
            string n = ClipAvatarName(_avatarRenameText);
            if (n.Length == 0 || AvatarNameDirty(n))
            {
                _avatarRenameText = AvatarSuggestion(SavedAvatar());
                _avatarRenameFocus = true;
                return;
            }
            _adoptName = n;
            PlayerPrefs.SetString(AvatarNamePref, n);
            PlayerPrefs.SetInt(AvatarNamedPref, 1);
            PlayerPrefs.DeleteKey(ChainLookParkPref);
            PlayerPrefs.Save();
            bool look = _adoptLive && _adoptStep == AdoptStep.Look;
            CloseAvatarRename();
            if (look) BeginSettle();
        }

        // Garden kits stay on the board. This only writes the splash color.
        void PickAvatarColor(int i)
        {
            if (i < 0 || i > 4) return;
            var prev = _adoptCol;
            var col = (BirdColor)i;
            _adoptCol = col;
            _avatarCol = col;
            if (AvatarNeedsName())
            {
                string was = AvatarSuggestion(prev);
                string typed = _avatarRenameText ?? "";
                if (typed.Length == 0 || typed == was || typed == _adoptName)
                {
                    string sug = AvatarSuggestion(col);
                    _avatarRenameText = sug;
                    _adoptName = sug;
                    PlayerPrefs.SetString(AvatarNamePref, sug);
                }
            }
            PlayerPrefs.SetInt(AvatarPref, i);
            PlayerPrefs.Save();
            // No hop. A hop clears the perch, opens the flap sheet (larger quad),
            // and lifts the bird into the leaves. Color keeps the seat, the 1.48
            // size, and the facing. A tap on the bird still hops.
            Sfx.Chirp(col);
        }

        void PickAvatarKit(int kit)
        {
            if (kit < 0 || kit > 2) return;
            if (kit == 1 && !AvatarBowArt()) return;
            if (kit == 2 && !AvatarCrownArt()) return;
            if (SavedAvatarKit() == kit) return;
            PlayerPrefs.SetInt(AvatarKitPref, kit);
            PlayerPrefs.Save();
            Sfx.CardTap();
        }

        // Which worn kit a pointer hits. rects are None, Bow, Crown in GUI space
        // (empty rects are absent). offX is the iPad pillar: window pixels sit
        // that far right of the GUI. 0 on phones. -1 is a miss.
        public static int AvatarKitChipHit(Rect none, Rect bow, Rect crown, Vector2 pointer, int offX)
        {
            int local = AvatarKitChipRow(none, bow, crown, pointer);
            if (local >= 0 || offX == 0) return local;
            return AvatarKitChipRow(none, bow, crown, new Vector2(pointer.x - offX, pointer.y));
        }

        public const float AvatarKitChipPadX = 12f;
        public const float AvatarKitChipPadY = 14f;

        static int AvatarKitChipRow(Rect none, Rect bow, Rect crown, Vector2 p)
        {
            var rects = new[] { none, bow, crown };
            int best = -1;
            float bestD = 1e9f;
            for (int i = 0; i < rects.Length; i++)
            {
                var r = rects[i];
                if (r.width < 2f || r.height < 2f) continue;
                var hit = new Rect(
                    r.x - AvatarKitChipPadX, r.y - AvatarKitChipPadY,
                    r.width + AvatarKitChipPadX * 2f, r.height + AvatarKitChipPadY * 2f);
                if (!hit.Contains(p)) continue;
                float d = Mathf.Abs(p.x - r.center.x);
                if (d >= bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }

        // Last frame's name plate, in GUI space. A lesson gate must not eat taps on it.
        public static bool RenamePlateOwns(bool open, Rect plate, Vector2 pointer, int offX)
        {
            if (!open || plate.width < 2f || plate.height < 2f) return false;
            if (plate.Contains(pointer)) return true;
            if (offX == 0) return false;
            return plate.Contains(new Vector2(pointer.x - offX, pointer.y));
        }

        int AvatarKitChoices()
        {
            int n = 0;
            _avatarKitId[n++] = 0;
            if (AvatarBowArt()) _avatarKitId[n++] = 1;
            if (AvatarCrownArt()) _avatarKitId[n++] = 2;
            if (n < 2) n = 0;
            _avatarKitN = n;
            return n;
        }

        static string AvatarKitLabel(int kit)
        {
            if (kit == 1) return "Bow";
            if (kit == 2) return "Crown";
            return "None";
        }

        void TryPickAvatarKit()
        {
            var e = Event.current;
            if (e == null || e.type != EventType.MouseDown || e.button != 0) return;
            if (_avatarKitN < 2) return;
            Rect none = default, bow = default, crown = default;
            for (int i = 0; i < _avatarKitN; i++)
            {
                int id = _avatarKitId[i];
                if (id == 0) none = _avatarKitR[i];
                else if (id == 1) bow = _avatarKitR[i];
                else if (id == 2) crown = _avatarKitR[i];
            }
            PlayPointer.CaptureEvent(e);
            int hit = AvatarKitChipHit(none, bow, crown, PlayPointer.At, 0);
            if (hit < 0) return;
            e.Use();
            PickAvatarKit(hit);
        }

        string _avatarKitChipLog;

        // Screen pixels (the pillar included) so a capture at 820/402/412 can retap the chips.
        void NoteAvatarKitChips()
        {
            var e = Event.current;
            if (e == null || e.type != EventType.Repaint || _avatarKitN < 2) return;
            Rect none = default, bow = default, crown = default;
            for (int i = 0; i < _avatarKitN; i++)
            {
                int id = _avatarKitId[i];
                if (id == 0) none = _avatarKitR[i];
                else if (id == 1) bow = _avatarKitR[i];
                else if (id == 2) crown = _avatarKitR[i];
            }
            string line = "FF_AVATAR_KIT_CHIPS selected=" + SavedAvatarKit()
                + " none=" + ChipLog(none, 0)
                + " bow=" + ChipLog(bow, 0)
                + " crown=" + ChipLog(crown, 0);
            if (line == _avatarKitChipLog) return;
            _avatarKitChipLog = line;
            Debug.Log(line);
        }

        static string ChipLog(Rect r, int offX)
        {
            if (r.width < 2f) return "-";
            return Mathf.RoundToInt(r.x + offX) + "," + Mathf.RoundToInt(r.y) + ","
                + Mathf.RoundToInt(r.width) + "," + Mathf.RoundToInt(r.height);
        }

        // Painted name plate. Edge gutters and the inner block the plate hangs around.
        // Phone and tablet share this. The caller passes the area the GUI is laid out
        // in (PhoneArea on device: the full glass on a phone, the centered 9:16 pillar on iPad).
        public struct AvatarNameSpan
        {
            public float EdgeL, EdgeR, InnerX, InnerW, PadX;
            public float PlateX => InnerX - PadX;
            public float PlateR => InnerX + InnerW + PadX;
        }

        // Side gutters for the painted plate. Same inset PlacePopup uses for a card:
        // 12 reference pixels times the UI scale, or the safe-area side inset when that
        // is larger. A missing safe rect does not invent an inset the width of the glass.
        public static void AvatarNameEdges(float screenW, float safeXMin, float safeXMax, float s, out float edgeL, out float edgeR)
        {
            if (screenW < 8f) screenW = 8f;
            if (s < 0.01f) s = 0.01f;
            float safeL = safeXMin;
            float safeR = screenW - safeXMax;
            if (safeXMax - safeXMin < screenW * 0.5f)
            {
                safeL = 0f;
                safeR = 0f;
            }
            if (safeL < 0f) safeL = 0f;
            if (safeR < 0f) safeR = 0f;
            float insetL = Mathf.Max(12f * s, safeL + 8f);
            float insetR = Mathf.Max(12f * s, safeR + 8f);
            float cap = screenW * 0.18f;
            if (insetL > cap) insetL = cap;
            if (insetR > cap) insetR = cap;
            edgeL = insetL;
            edgeR = screenW - insetR;
            if (edgeR < edgeL + 80f)
            {
                float g = screenW * 0.04f;
                if (g < 4f) g = 4f;
                if (g > screenW * 0.2f) g = screenW * 0.2f;
                edgeL = g;
                edgeR = screenW - g;
            }
        }

        // One coach hang, applied once. channel is the rail gap after the name-card bleed.
        // preferredInner is the content width before the hang (StandardPopupWidth).
        // The plate stays inside the gutters. A collapsed channel opens to those gutters.
        public static AvatarNameSpan FitAvatarNameCard(
            float screenW, float safeXMin, float safeXMax, float s,
            float channelL, float channelR, float preferredInner, float padX)
        {
            AvatarNameEdges(screenW, safeXMin, safeXMax, s, out float edgeL, out float edgeR);
            if (padX < 0f) padX = 0f;
            var span = new AvatarNameSpan { EdgeL = edgeL, EdgeR = edgeR, PadX = padX };
            float left = Mathf.Max(edgeL, channelL);
            float right = Mathf.Min(edgeR, channelR);
            if (right < left + 120f)
            {
                left = edgeL;
                right = edgeR;
            }
            float width = right - left;
            if (width < 8f) width = 8f;
            float glass = edgeR - edgeL;
            float room = glass - padX * 2f;
            float innerW = preferredInner > 8f ? preferredInner : 8f;
            if (innerW > width) innerW = width;
            if (room >= 8f)
            {
                if (innerW > room) innerW = room;
                float x = left + (width - innerW) * 0.5f;
                float minX = edgeL + padX;
                float maxX = edgeR - padX - innerW;
                if (x < minX) x = minX;
                if (x > maxX) x = maxX;
                span.InnerX = x;
                span.InnerW = innerW;
            }
            else
            {
                span.InnerX = edgeL;
                span.InnerW = Mathf.Max(8f, glass);
            }
            return span;
        }

        // The hang CoachPanelRect paints. Build 81 replaced the fixed 18×12 with BoxPad.
        static Vector2 AvatarNameHang() =>
            CaptionLayout.BoxPad(PhoneArea.H > 2f ? PhoneArea.H : 720f);

        void AvatarRenameLayout(float s, out Rect line, out Rect field, out Rect done)
        {
            // Plate top is the logo halo's bottom plus a margin. Wider and lower
            // is fine, including over the rails. Never climb into the wordmark.
            float minTop = SplashTitleHalo().yMax + 14f * s;
            var flower = FlowerPlayRect();
            float botLimit = flower.yMin - 8f * s;
            int kits = AvatarKitChoices();
            float gap = 10f * s;
            float lineH = 36f * s;
            // 67 is 15% over the old 58 row, so the color birds and the dressed preview grow together.
            float swH = 67f * s;
            float kitH = kits > 0 ? 48f * s : 0f;
            float rowH = 46f * s;
            float pad = 12f * s;
            var hang = AvatarNameHang();
            float innerH = pad + lineH + gap + rowH + gap + swH;
            if (kits > 0) innerH += gap + kitH;
            innerH += pad;
            // Reserve the real plate hang, so the painted card clears the wordmark and the flower.
            float top = minTop + hang.y;
            float bot = botLimit - hang.y;
            float room = bot - top;
            if (innerH > room && room > 80f * s)
            {
                float k = Mathf.Clamp(room / innerH, 0.62f, 1f);
                lineH *= k;
                swH *= k;
                kitH *= k;
                rowH *= k;
                gap *= k;
                pad *= k;
                innerH = pad + lineH + gap + rowH + gap + swH;
                if (kits > 0) innerH += gap + kitH;
                innerH += pad;
            }
            // Brandon, 2026-12-03 (live iPhone build 124): "this popup should be OK to cover the
            // screen and be centered". The rail channel put the card off center whenever the right
            // side held the coin row and the left did not, so the card now centers in the screen
            // gutters and may cover the rails and the coins.
            var fit = FitAvatarNameCard(
                PhoneArea.W, PhoneArea.Safe.xMin, PhoneArea.Safe.xMax, s,
                0f, PhoneArea.W, StandardPopupWidth(s), hang.x);
            float x = fit.InnerX;
            float innerW = fit.InnerW;
            float y = top + Mathf.Max(0f, (room - innerH) * 0.22f);
            if (y + innerH > bot) y = Mathf.Max(top, bot - innerH);
            float x0 = Mathf.Round(x);
            float y0 = Mathf.Round(y);
            var inner = new Rect(x0, y0, Mathf.Max(2f, Mathf.Round(x + innerW) - x0), Mathf.Max(2f, Mathf.Round(y + innerH) - y0));
            _avatarRenameR = CoachPanelRect(inner);
            if (_avatarRenameR.y < minTop)
            {
                inner.y = Mathf.Ceil(inner.y + (minTop - _avatarRenameR.y));
                _avatarRenameR = CoachPanelRect(inner);
            }
            float cx = Mathf.Round(inner.x + pad);
            float cw = Mathf.Max(40f, Mathf.Round(inner.xMax - pad) - cx);
            float yy = Mathf.Round(inner.y + pad);
            line = new Rect(cx, yy, cw, Mathf.Max(2f, Mathf.Round(lineH)));
            yy = Mathf.Round(yy + line.height + gap);
            float gapPx = Mathf.Max(4f, Mathf.Round(gap));
            float doneW = Mathf.Round(92f * s);
            float fieldW = cw - doneW - gapPx;
            if (fieldW < 40f)
            {
                fieldW = Mathf.Max(24f, cw * 0.62f);
                doneW = Mathf.Max(28f, cw - fieldW - gapPx);
            }
            float row = Mathf.Max(2f, Mathf.Round(rowH));
            done = new Rect(Mathf.Round(cx + cw - doneW), yy, doneW, row);
            field = new Rect(cx, yy, Mathf.Max(2f, done.x - cx - gapPx), row);
            yy = Mathf.Round(yy + row + gap);
            float sw = Mathf.Max(2f, Mathf.Round(swH));
            float cell = cw / 5f;
            for (int i = 0; i < 5; i++)
            {
                float sx = Mathf.Round(cx + cell * i);
                float sx1 = Mathf.Round(cx + cell * (i + 1f));
                _avatarSwatch[i] = new Rect(sx, yy, Mathf.Max(2f, sx1 - sx), sw);
            }
            if (kits <= 0) return;
            yy = Mathf.Round(yy + sw + gap);
            float kw = (cw - gap * (kits - 1)) / kits;
            float kh = Mathf.Max(2f, Mathf.Round(kitH));
            for (int i = 0; i < kits; i++)
            {
                float kx = Mathf.Round(cx + (kw + gap) * i);
                float kx1 = i == kits - 1 ? cx + cw : Mathf.Round(kx + kw);
                _avatarKitR[i] = new Rect(kx, yy, Mathf.Max(2f, kx1 - kx), kh);
            }
        }

        void RegisterAvatarPlate(float s)
        {
            _plateControls.Clear();
            if (!_avatarRename) return;
            AvatarRenameLayout(s, out _, out var field, out var done);
            _avatarFieldR = field;
            _avatarDoneR = done;
            for (int i = 0; i < 5; i++) NotePlateControl(_avatarSwatch[i]);
            for (int i = 0; i < _avatarKitN; i++) NotePlateControl(_avatarKitR[i]);
            NotePlateControl(field);
            NotePlateControl(done);
        }

        void NotePlateControl(Rect r)
        {
            if (r.width > 2f && r.height > 2f) _plateControls.Add(r);
        }

        bool PlateControlAt(Vector2 play)
        {
            for (int i = 0; i < _plateControls.Count; i++)
                if (_plateControls[i].Contains(play)) return true;
            return false;
        }

        // The same controls DrawAvatarRename paints. A release on one of them
        // changes the bird, the kit, the field, or the name.
        void ApplyAvatarPlate(Vector2 play)
        {
            if (_avatarDoneR.width > 2f && _avatarDoneR.Contains(play))
            {
                CommitAvatarRename();
                return;
            }
            for (int i = 0; i < 5; i++)
            {
                if (_avatarSwatch[i].width > 2f && _avatarSwatch[i].Contains(play))
                {
                    PickAvatarColor(i);
                    return;
                }
            }
            for (int i = 0; i < _avatarKitN; i++)
            {
                if (_avatarKitR[i].width > 2f && _avatarKitR[i].Contains(play))
                {
                    PickAvatarKit(_avatarKitId[i]);
                    return;
                }
            }
            if (_avatarFieldR.width > 2f && _avatarFieldR.Contains(play))
                _avatarRenameFocus = true;
        }

        void DrawAvatarRename(float s)
        {
            if (!_avatarRename) return;
            bool cue = AvatarNeedsName();
            string prompt = cue ? AdoptNameLine : AvatarRenameLine;
            RegisterAvatarPlate(s);
            AvatarRenameLayout(s, out var line, out var field, out var done);
            // Inverse of CoachPanelRect. Subtracting the old fixed 18×12 and then
            // drawing applied BoxPad a second time, so the plate ran off both sides.
            var hang = AvatarNameHang();
            var content = new Rect(
                _avatarRenameR.x + hang.x,
                _avatarRenameR.y + hang.y,
                Mathf.Max(2f, _avatarRenameR.width - hang.x * 2f),
                Mathf.Max(2f, _avatarRenameR.height - hang.y * 2f));
            NoteTutorPlate(_avatarRenameR);
            DrawCoachPanel(content, 1f);
            var st = CoachLineStyle();
            st.fontSize = FitFont(st, prompt, line.width, line.height, 14, Mathf.RoundToInt(26f * s));
            StampBannerText(line, prompt, st, 1f, true);

            bool arm = Time.frameCount == _avatarOpenFrame;
            // Before the color row and the name field, so a chip press is not lost
            // to another control. MouseDown selects; the row birds draw the new kit
            // in this same pass. The home and adopt birds pick it up on the next paint.
            if (!arm) TryPickAvatarKit();
            int kitNow = SavedAvatarKit();
            int shown = (int)SavedAvatar();
            if (shown < 0 || shown > 4) shown = (int)BirdColor.Gold;
            for (int i = 0; i < 5; i++)
            {
                bool held = false;
                bool fire = !arm && HitPad(_avatarSwatch[i], out held);
                DrawColorSwatch(_avatarSwatch[i], (BirdColor)i, s, i == shown, held);
                if (fire) PickAvatarColor(i);
            }
            for (int i = 0; i < _avatarKitN; i++)
            {
                int kit = _avatarKitId[i];
                DrawChoiceChip(_avatarKitR[i], AvatarKitLabel(kit), s, kit == kitNow, false);
            }
            NoteAvatarKitChips();

            var fieldTex = AvatarFieldTex();
            if (fieldTex != null)
            {
                DrawSliced(fieldTex, new Rect(field.x, field.y + 2f * s, field.width, field.height), 12f, 10f * s, new Color(0.25f, 0.12f, 0.05f, 0.28f));
                DrawSliced(fieldTex, field, 12f, 10f * s, Color.white);
            }
            var fieldSt = AvatarFieldStyle(s);
            GUI.SetNextControlName("avatar-name");
            _avatarRenameText = GUI.TextField(field, _avatarRenameText ?? "", AvatarNameMax, fieldSt);
            if (_avatarRenameFocus)
            {
                GUI.FocusControl("avatar-name");
                _avatarRenameFocus = false;
            }
            bool doneHeld = false;
            // The open frame used to drop Done. A press that begins once the
            // sheet is up counts, including the first one.
            bool doneFire = HitPad(done, out doneHeld);
            DrawPlaqueChip(done, AvatarDoneLabel, s, doneHeld);
            if (doneFire) CommitAvatarRename();
        }

        void DrawColorSwatch(Rect cell, BirdColor col, float s, bool on, bool held)
        {
            float icon = Mathf.Min(cell.width, cell.height) * 0.82f;
            var c = cell.center;
            if (held) c.y += 2f * s;
            if (on)
            {
                var plate = AvatarPlateTex();
                float glow = icon + 16f * s;
                var gr = new Rect(c.x - glow * 0.5f, c.y - glow * 0.5f, glow, glow);
                DrawSliced(plate, gr, 16f, 10f * s, new Color(1f, 0.91f, 0.62f, 0.32f));
                float ring = icon + 8f * s;
                var rr = new Rect(c.x - ring * 0.5f, c.y - ring * 0.5f, ring, ring);
                DrawSliced(plate, rr, 16f, 8f * s, new Color(1f, 0.98f, 0.90f, 1f));
            }
            // buttonSeat on KitAnchor. All five wear the saved kit. The home bird does not.
            DrawAvatarBird(col, SavedAvatarKit(), c, icon, false, true, 0f, true);
        }

        void DrawChoiceChip(Rect chip, string label, float s, bool on, bool held)
        {
            var r = chip;
            if (held) r.y += 2f * s;
            if (on)
            {
                var glow = new Rect(r.x - 6f * s, r.y - 5f * s, r.width + 12f * s, r.height + 10f * s);
                DrawSliced(AvatarFieldTex(), glow, 12f, 10f * s, new Color(1f, 0.93f, 0.70f, 0.34f));
                var ring = new Rect(r.x - 3f * s, r.y - 3f * s, r.width + 6f * s, r.height + 6f * s);
                DrawSliced(AvatarFieldTex(), ring, 12f, 8f * s, new Color(1f, 0.98f, 0.90f, 1f));
            }
            DrawPlaqueChip(r, label, s, false);
        }

        void DrawPlaqueChip(Rect keep, string label, float s, bool held)
        {
            if (keep.width < 2f || string.IsNullOrEmpty(label)) return;
            var r = keep;
            if (held) r.y += 2f * s;
            var tex = AvatarPlateTex();
            if (tex != null)
            {
                DrawSliced(tex, new Rect(r.x, r.y + 2f * s, r.width, r.height), 16f, 10f * s, new Color(0.25f, 0.12f, 0.05f, 0.35f));
                DrawSliced(tex, r, 16f, 10f * s, Color.white);
            }
            var st = CoachLineStyle();
            bool wrap = st.wordWrap;
            st.wordWrap = false;
            int hi = Mathf.Max(14, Mathf.RoundToInt(18f * s));
            st.fontSize = FitFont(st, label, r.width - 10f, r.height - 6f, 11, hi);
            StampOutlined(r, label, st, new Color(0.33f, 0.15f, 0.05f, 1f), 1, 1);
            st.wordWrap = wrap;
        }

        static Rect AvatarPlateRect(Vector2 c, float icon, float s)
        {
            float w = AvatarPlateW(icon, s);
            float h = AvatarPlateH(s);
            return new Rect(c.x - w * 0.5f, c.y + icon * 0.5f + 1f * s, w, h);
        }

        // Home name. 16px at a 720-tall screen (was 18, about 11% smaller).
        // Never under NameTagMinPx. Scales with s. The wood follows the glyphs.
        const float NameTagPt = 16f;
        const int NameTagMinPx = 16;

        static int NameTagFont(float s)
        {
            if (s < 1f) s = 1f;
            int px = Mathf.RoundToInt(NameTagPt * s);
            if (px < NameTagMinPx) px = NameTagMinPx;
            return px;
        }

        // Pad leaves room for the shared outline. The type stays at NameTagPt.
        static void NameTagBox(string name, float s, out float w, out float h)
        {
            var st = CoachLineStyle();
            bool wrap = st.wordWrap;
            st.wordWrap = false;
            st.fontStyle = FontStyle.Bold;
            st.fontSize = NameTagFont(s);
            float padX = 10f * s;
            float padY = 6f * s;
            if (_avatarTagContent == null) _avatarTagContent = new GUIContent();
            _avatarTagContent.text = name ?? "";
            var sz = st.CalcSize(_avatarTagContent);
            w = sz.x + padX * 2f;
            h = sz.y + padY * 2f;
            float minW = 25f * s;
            if (w < minW) w = minW;
            st.wordWrap = wrap;
        }

        // Hidden until the bird is named. Center and tail come from this pose's
        // opaque wingspan. The offset is smoothed once per frame.
        Rect NameTagRect(Vector2 c, float icon, float s, BirdColor col, string name, bool faceLeft, bool wings, float clock, bool homeTag)
        {
            if (AvatarNeedsName())
            {
                if (homeTag) _nameTagReady = false;
                else _adoptTagReady = false;
                return default;
            }
            name = AvatarTagName(name, col);
            var spr = SpriteCatalog.BirdFrame(col, wings ? clock * AvatarFlapRate : 0f, wings);
            var rest = SpriteCatalog.BirdFrame(col, 0f, false);
            if (spr == null || spr.texture == null)
                return AvatarPlateRect(c, icon, s);
            var sheet = CatalogBirdRect(spr, rest, c, icon);
            if (!BirdNameTag.TryVisual(spr, sheet, faceLeft, out var visual))
                return AvatarPlateRect(c, icon, s);
            float wantDx = visual.center.x - c.x;
            float wantDy = visual.yMax - c.y;
            float dx;
            float dy;
            int frame = Time.frameCount;
            if (homeTag)
            {
                if (_nameTagFrame != frame)
                {
                    BirdNameTag.Follow(ref _nameTagDx, ref _nameTagDy, ref _nameTagReady, wantDx, wantDy, AdPause.UnscaledDelta);
                    _nameTagFrame = frame;
                }
                dx = _nameTagDx;
                dy = _nameTagDy;
            }
            else
            {
                if (_adoptTagFrame != frame)
                {
                    BirdNameTag.Follow(ref _adoptTagDx, ref _adoptTagDy, ref _adoptTagReady, wantDx, wantDy, AdPause.UnscaledDelta);
                    _adoptTagFrame = frame;
                }
                dx = _adoptTagDx;
                dy = _adoptTagDy;
            }
            NameTagBox(name, s, out float w, out float h);
            return BirdNameTag.Place(c.x + dx, c.y + dy, w, h, 4f * s);
        }

        Rect DrawAvatarPlate(Vector2 c, float icon, string name, float s, BirdColor col, bool faceLeft, bool wings, float clock, bool homeTag)
        {
            // Suggested names are not the player's. The wooden sign waits for Done.
            name = AvatarTagName(name, col);
            var r = NameTagRect(c, icon, s, col, name, faceLeft, wings, clock, homeTag);
            if (r.width < 2f) return default;
            var st = CoachLineStyle();
            st.fontSize = NameTagFont(s);
            DrawNameplate(r, name, st, s);
            return r;
        }

        // Cream plaque, thin dark rim, inner highlight. Home bird and the intro share it.
        static void DrawNameplate(Rect r, string name, GUIStyle st, float s)
        {
            if (r.width < 2f || st == null || string.IsNullOrEmpty(name)) return;
            float rad = Mathf.Min(r.height * 0.48f, 14f * s);
            if (rad < 4f) rad = 4f;
            var shadow = new Rect(r.x + 1.5f * s, r.y + 2f * s, r.width, r.height);
            DrawSolidRound(shadow, rad, 0, 0.28f);
            DrawSolidRound(r, rad, 1, 1f);
            bool wrap = st.wordWrap;
            st.wordWrap = false;
            StampBannerText(r, name, st, 1f, true);
            st.wordWrap = wrap;
            // VIP: small gold crown on the tag's corner (draw-only, same rect and hit).
            DrawVipTagAccent(r, s);
        }

        // Sheet quad. Flap art is wider in world units than the rest pose, so the
        // drawn square grows by that ratio. Hit and the name tag share this.
        static Rect CatalogBirdRect(Sprite spr, Sprite rest, Vector2 c, float icon)
        {
            float iw = icon;
            if (spr != null && rest != null && rest != spr && rest.pixelsPerUnit > 0f && spr.pixelsPerUnit > 0f)
            {
                float restU = rest.rect.width / rest.pixelsPerUnit;
                float frameU = spr.rect.width / spr.pixelsPerUnit;
                if (restU > 0f) iw *= frameU / restU;
            }
            return new Rect(c.x - iw * 0.5f, c.y - iw * 0.5f, iw, iw);
        }

        Rect DrawCatalogBird(BirdColor col, Vector2 c, float icon, bool faceLeft, bool wings, float clock)
        {
            var spr = SpriteCatalog.BirdFrame(col, wings ? clock * AvatarFlapRate : 0f, wings);
            if (spr == null || spr.texture == null) return default;
            var rest = SpriteCatalog.BirdFrame(col, 0f, false);
            var r = CatalogBirdRect(spr, rest, c, icon);
            DrawSheet(spr, r, faceLeft);
            return r;
        }

        static void DrawSheet(Sprite spr, Rect r, bool faceLeft)
        {
            if (spr == null || spr.texture == null || r.width < 2f) return;
            if (faceLeft)
            {
                var m = GUI.matrix;
                GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), r.center);
                GUI.DrawTexture(r, spr.texture, ScaleMode.ScaleToFit, true);
                GUI.matrix = m;
            }
            else
                GUI.DrawTexture(r, spr.texture, ScaleMode.ScaleToFit, true);
        }

        // Off the perch, wing frames. On the perch, folded wings. One path for
        // the adopt bird, the home bird, the name-dialog portrait, and the finale
        // rule BirdIdle.UseFlyingPose already applies to garden birds.
        Rect DrawAvatarBird(BirdColor col, int kit, Vector2 c, float icon, bool faceLeft, bool onPerch, float clock, bool buttonSeat = false, int glideSlot = -1)
        {
            bool wings = BirdIdle.UseFlyingPose(onPerch, false);
            return DrawDressedBird(col, kit, c, icon, faceLeft, wings, clock, buttonSeat, glideSlot);
        }

        static readonly int[] _kitPaint = new int[3];

        // Bow sits behind the body. Crown sits in front, band flush via BirdIdle.KitAnchor.
        // The far wing sits behind either topper. The near wing stays in the body
        // sheet. KitPaintSequence is the same order the garden writes with KitDrawOrder.
        // The level-2 avatar pick'em (adopt bird and the color row) draws through here.
        // buttonSeat is the five color buttons. Home and adopt birds leave it false.
        Rect DrawDressedBird(BirdColor col, int kit, Vector2 c, float icon, bool faceLeft, bool wings, float clock, bool buttonSeat = false, int glideSlot = -1)
        {
            if (buttonSeat) glideSlot = -1;
            float t = wings ? clock * AvatarFlapRate : 0f;
            var spr = SpriteCatalog.BirdFrame(col, t, wings);
            if (spr == null || spr.texture == null) return default;
            var rest = SpriteCatalog.BirdFrame(col, 0f, false);
            var drawn = CatalogBirdRect(spr, rest, c, icon);
            var worn = kit == 1 ? BirdKit.Bow : kit == 2 ? BirdKit.Crown : BirdKit.Plain;
            Sprite farSpr = null;
            Sprite bodySpr = spr;
            bool split = false;
            if (worn != BirdKit.Plain && SpriteCatalog.TrySplitFarWing(spr, out var splitFar, out var splitBody))
            {
                farSpr = splitFar;
                bodySpr = splitBody;
                split = true;
            }
            int n = BirdIdle.KitPaintSequence(worn, split, _kitPaint);
            for (int i = 0; i < n; i++)
            {
                int layer = _kitPaint[i];
                if (layer == BirdIdle.KitLayerFar) DrawSheet(farSpr, drawn, faceLeft);
                else if (layer == BirdIdle.KitLayerBody) DrawSheet(bodySpr, drawn, faceLeft);
                else if (layer == BirdIdle.KitLayerTopper)
                    DrawAvatarKit(kit, col, c, icon, faceLeft, wings, clock, buttonSeat, glideSlot);
            }
            return drawn;
        }

        void DrawAvatarKit(int kit, BirdColor col, Vector2 c, float icon, bool faceLeft, bool wings, float clock, bool buttonSeat, int glideSlot)
        {
            if (icon < 2f) return;
            bool bow = kit == 1;
            if (bow)
            {
                if (!AvatarBowArt()) return;
            }
            else if (kit != 2 || !AvatarCrownArt())
                return;
            var spr = bow ? SpriteCatalog.Bow : SpriteCatalog.CrownFor(col);
            if (spr == null || spr.texture == null || spr.texture.width < 32) return;
            float t = wings ? clock * AvatarFlapRate : 0f;
            Sprite body;
            Sprite next;
            float phase;
            if (wings)
                SpriteCatalog.FlapPair(col, BirdSex.Neutral, t, true, out body, out next, out phase);
            else
            {
                // Same rest sprite DrawCatalogBird shows, including peach's female sheet.
                body = SpriteCatalog.BirdFrame(col, 0f, false);
                next = body;
                phase = 0f;
            }
            float lx, ly, fit, tilt;
            bool flip;
            // Rest skull sizes the kit. The live pose only moves the dome.
            var rest = SpriteCatalog.Bird(col);
            var worn = bow ? BirdKit.Bow : BirdKit.Crown;
            if (glideSlot < 0)
                BirdIdle.KitAnchor(worn, 0, faceLeft, body, rest, spr, out lx, out ly, out fit, out tilt, out flip);
            else
            {
                float dt = AdPause.UnscaledDelta;
                if (dt < 0f) dt = 0f;
                else if (dt > 0.05f) dt = 0.05f;
                BirdIdle.KitFollow(!bow, body, next, phase, faceLeft, spr, rest, glideSlot, dt,
                    out lx, out ly, out fit, out tilt, out flip);
            }
            // Color chips pass buttonSeat and stay on this same dome seat.
            _ = buttonSeat;
            // One local unit in GUI pixels. The rest sheet keeps the unit when a flap
            // quad grows, so the kit stays on the same skull.
            float ppu = rest != null && rest.pixelsPerUnit > 1f ? rest.pixelsPerUnit : 220f;
            float texW = rest != null && rest.rect.width > 1f ? rest.rect.width : 1024f;
            float unit = ppu * (icon / texW);
            float kitPpu = spr.pixelsPerUnit > 1f ? spr.pixelsPerUnit : 200f;
            float dw = (spr.rect.width / kitPpu) * fit * unit;
            float dh = (spr.rect.height / kitPpu) * fit * unit;
            if (dw < 1f || dh < 1f) return;
            float x = c.x + lx * unit;
            float y = c.y - ly * unit;
            var r = new Rect(x - dw * 0.5f, y - dh * 0.5f, dw, dh);
            var m = GUI.matrix;
            // Flip, then tilt. Same order as SpriteRenderer, so KitAnchor matches the garden.
            if (flip)
                GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), r.center);
            if (Mathf.Abs(tilt) > 0.4f)
                GUIUtility.RotateAroundPivot(tilt, r.center);
            GUI.DrawTexture(r, spr.texture, ScaleMode.ScaleToFit, true);
            GUI.matrix = m;
        }

        // Shared splash glove. CoachGloveAt arcs over the top and ClearGloveOfCaption
        // keeps that path off the sentence. BodyTouch is the drawn quad's center,
        // so the fingertip meets the body and is not the LEVEL disc. A right-half
        // bird is met from the left.
        void AdoptPlaceGlove(float dt, float s)
        {
            if (_avatarRename)
            {
                AvatarRenameLayout(s, out _, out _, out var done);
                CoachTapAt(done, CoachTapLabel(done), dt, null);
                return;
            }
            if (AdoptGreetUp())
            {
                var fly = AdoptGreetBirdRect(s);
                if (fly.width > 2f)
                {
                    CoachTapAt(HomeBirdPokeTarget(fly, PhoneArea.W, PhoneArea.H), default, dt, null);
                    return;
                }
            }
            if (!AdoptLookRects(HomeAvatarIcon(s), out var bird, out var plate))
            {
                HideCoachTap();
                return;
            }
            // Fingertip on the bird, off the name tag. Already seated.
            CoachTapAt(HomeBirdPokeTarget(bird, PhoneArea.W, PhoneArea.H), plate, dt, FnAdoptTap());
        }

        // b125 (Brandon, build 124 live iPhone): "the glove on the cake misses the bird".
        // CoachTapAt seats the glove so its deepest dip touches the target edge, from outside.
        // The home bird target was the drawn sprite square, so the fingertip stopped the
        // glove's reach past the fingertip plus the clear margin of the bird art away from
        // the body. Same fix as the first garden (GardenPokeTarget): tuck the target in by
        // that reach plus a chest overlap, so the fingertip lands on the bird.
        // Round 2 (after-stills at 1206x2622): the 20% tuck, and then the 8 px center band, still
        // left the fingertip on or short of the beak. CoachTapAt seats the glove so its quad
        // touches the target edge from outside, and the painted fingertip is the glove's reach
        // back from that edge. The target is now a 2 px band one reach right of the bird's
        // center: from the left the fingertip lands on the center (head and chest); from the
        // right it lands two reaches right of center, on the back and wing.
        public const float HomeBirdChestFrac = 0.50f;

        // How far the pressed glove sprite reaches past its fingertip, either side.
        public static float CoachTapReach(float playW, float playH)
        {
            float s = DeviceFit.Ui(playW, playH);
            MeasureTap(false, s, 1f, out float pastRight, out _, out _, out _);
            MeasureTap(true, s, 1f, out float pastLeft, out _, out _, out _);
            return Mathf.Max(pastRight, pastLeft);
        }

        public static Rect HomeBirdPokeTarget(Rect drawn, float playW, float playH)
        {
            if (drawn.width < 8f || drawn.height < 4f) return drawn;
            float reach = CoachTapReach(playW, playH);
            float cx = drawn.center.x;
            float cy = drawn.center.y;
            float x = cx + reach - 1f;
            if (x + 2f > drawn.xMax) x = drawn.xMax - 2f;
            return new Rect(x, cy - 4f, 2f, 8f);
        }

        // The greet bird, flying or already on the twig. The glove points here.
        Rect AdoptGreetBirdRect(float s)
        {
            if (_adoptBirdR.width > 2f) return _adoptBirdR;
            float icon = HomeAvatarIcon(s);
            if (icon < 8f) return default;
            var c = _avatarPos.sqrMagnitude > 1f ? _avatarPos : AvatarHomePoint();
            return new Rect(c.x - icon * 0.4f, c.y - icon * 0.4f, icon * 0.8f, icon * 0.8f);
        }

        // Bird body or name plate. Same rects HitAdoptBirds claims, without using the event.
        bool AdoptGloveTap(Vector2 screen)
        {
            if (!_adoptLive || _avatarPose != AvatarPose.GlovePointing) return false;
            if (!AdoptLookRects(HomeAvatarIcon(DeviceFit.Ui()), out var bird, out var plate))
                return false;
            var gui = new Vector2(screen.x, PhoneArea.H - screen.y);
            if (bird.Contains(gui)) return true;
            return plate.width > 2f && plate.Contains(gui);
        }

        bool AdoptGloveAim(float s, out Vector2 aim)
        {
            aim = default;
            if (_avatarRename) return false;
            if (AdoptGreetUp())
            {
                var fly = AdoptGreetBirdRect(s);
                if (fly.width < 2f) return false;
                aim = BodyTouch(fly);
                return true;
            }
            bool look = AdoptCaptionLine() == AdoptLookLine || _avatarPose == AvatarPose.GlovePointing;
            if (!look) return false;
            if (!_birdSettledOnBranch && _avatarPose != AvatarPose.GlovePointing && _avatarPose != AvatarPose.Perched)
                return false;
            // The painted bird, once this frame has drawn it. Otherwise the
            // landed perch: a small bird on the twig at the pad's top-right.
            Rect bird = _adoptBirdR;
            if (bird.width < 2f)
            {
                float icon = HomeAvatarIcon(s);
                if (icon < 8f) return false;
                var c = AvatarHomePoint();
                bird = new Rect(c.x - icon * 0.28f, c.y - icon * 0.42f, icon * 0.56f, icon * 0.56f);
            }
            aim = BodyTouch(bird);
            return bird.width > 2f;
        }

        // Rest pose only. The shared arc still lands the fingertip on BodyTouch.
        // The palm on the wind-up perch must stay off the body.
        bool GloveHitsAdoptBird(Vector2 pivot, float ang, float s, bool mirror)
        {
            if (!_adoptLive || _avatarPose != AvatarPose.GlovePointing) return false;
            float icon = HomeAvatarIcon(s);
            if (icon < 8f) return false;
            var c = AvatarHomePoint();
            float cap = icon * 0.20f;
            var body = new Rect(
                c.x - icon * 0.46f,
                c.y - icon * 0.50f + cap,
                icon * 0.92f,
                icon * 0.96f - cap);
            float dh = GloveDh(s);
            var rect = GloveRect(pivot, dh, mirror);
            if (!RotAabb(rect.x, rect.y, rect.width, rect.height, pivot, ang, 2f * s, out var box))
                return false;
            return box.Overlaps(body);
        }

        static GUIStyle AvatarFieldStyle(float s)
        {
            if (_avatarField == null)
            {
                var blank = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,
                    name = "AvatarFieldBlank"
                };
                blank.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
                blank.Apply(false, true);
                _avatarField = new GUIStyle(GUI.skin.textField)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip,
                    border = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(8, 8, 4, 4)
                };
                _avatarField.normal.background = blank;
                _avatarField.focused.background = blank;
                _avatarField.hover.background = blank;
                _avatarField.active.background = blank;
                var ink = new Color(0.33f, 0.15f, 0.05f, 1f);
                _avatarField.normal.textColor = ink;
                _avatarField.focused.textColor = ink;
                _avatarField.hover.textColor = ink;
                _avatarField.active.textColor = ink;
            }
            _avatarField.fontSize = Mathf.Max(14, Mathf.RoundToInt(18f * s));
            return _avatarField;
        }

        static Texture2D AvatarPlateTex()
        {
            if (_avatarPlateTex != null) return _avatarPlateTex;
            _avatarPlateTex = PaintPlaque("AvatarPlate", 128, 48, 16f,
                new Color(0.96f, 0.78f, 0.46f, 1f),
                new Color(0.55f, 0.32f, 0.12f, 1f));
            return _avatarPlateTex;
        }

        static Texture2D AvatarFieldTex()
        {
            if (_avatarFieldTex != null) return _avatarFieldTex;
            _avatarFieldTex = PaintPlaque("AvatarField", 96, 40, 12f,
                new Color(1f, 0.96f, 0.86f, 1f),
                new Color(0.62f, 0.40f, 0.16f, 1f));
            return _avatarFieldTex;
        }

        static Texture2D PaintPlaque(string name, int w, int h, float rad, Color fill, Color rim)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = name
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = PanelSdf(x + 0.5f, y + 0.5f, w, h, rad);
                    float a = Mathf.Clamp01(0.9f - d * 0.7f);
                    a = a * a * (3f - 2f * a);
                    float t = Mathf.Clamp01((-d) / 4.2f);
                    float light = Mathf.Clamp01((h - y) / (float)h);
                    var c = Color.Lerp(rim, fill, t);
                    c.r = Mathf.Clamp01(c.r + light * 0.05f);
                    c.g = Mathf.Clamp01(c.g + light * 0.035f);
                    c.a = a;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // One plaque, nine quads. Edges sample the painted border, not the fill,
        // and neighbors overlap by a pixel so the rim does not score.
        static void DrawSliced(Texture2D tex, Rect box, float srcRad, float dstRad, Color tint)
        {
            if (tex == null || box.width < 2f || box.height < 2f) return;
            float x0 = Mathf.Round(box.x);
            float y0 = Mathf.Round(box.y);
            float x1 = Mathf.Round(box.xMax);
            float y1 = Mathf.Round(box.yMax);
            if (x1 < x0 + 2f || y1 < y0 + 2f) return;
            var prev = GUI.color;
            GUI.color = tint;
            float tw = Mathf.Max(1f, tex.width);
            float th = Mathf.Max(1f, tex.height);
            float u = Mathf.Clamp(srcRad / tw, 0.02f, 0.45f);
            float v = Mathf.Clamp(srcRad / th, 0.02f, 0.45f);
            float bw = x1 - x0;
            float bh = y1 - y0;
            float cw = Mathf.Min(Mathf.Max(1f, Mathf.Round(dstRad)), Mathf.Floor(bw * 0.5f));
            float ch = Mathf.Min(Mathf.Max(1f, Mathf.Round(dstRad)), Mathf.Floor(bh * 0.5f));
            float lap = (cw + 1f <= bw * 0.5f && ch + 1f <= bh * 0.5f) ? 1f : 0f;
            float hx = 0.5f / tw;
            float hy = 0.5f / th;
            float u0 = hx;
            float u1 = u - hx;
            float u2 = u + hx;
            float u3 = 1f - u - hx;
            float u4 = 1f - u + hx;
            float u5 = 1f - hx;
            if (u1 <= u0) { u0 = 0f; u1 = u; }
            if (u3 <= u2) { u2 = u; u3 = 1f - u; }
            if (u5 <= u4) { u4 = 1f - u; u5 = 1f; }
            float v0 = hy;
            float v1 = v - hy;
            float v2 = v + hy;
            float v3 = 1f - v - hy;
            float v4 = 1f - v + hy;
            float v5 = 1f - hy;
            if (v1 <= v0) { v0 = 0f; v1 = v; }
            if (v3 <= v2) { v2 = v; v3 = 1f - v; }
            if (v5 <= v4) { v4 = 1f - v; v5 = 1f; }
            float midW = bw - cw * 2f;
            float midH = bh - ch * 2f;
            void Slice(float x, float y, float w, float h, float su, float sv, float su1, float sv1)
            {
                if (w < 0.5f || h < 0.5f) return;
                GUI.DrawTextureWithTexCoords(new Rect(x, y, w, h), tex,
                    new Rect(su, sv, Mathf.Max(0.001f, su1 - su), Mathf.Max(0.001f, sv1 - sv)));
            }
            Slice(x0 + cw, y0 + ch, midW, midH, u2, v2, u3, v3);
            Slice(x0 + cw - lap, y1 - (ch + lap), midW + lap * 2f, ch + lap, u2, v0, u3, v1);
            Slice(x0 + cw - lap, y0, midW + lap * 2f, ch + lap, u2, v4, u3, v5);
            Slice(x0, y0 + ch - lap, cw + lap, midH + lap * 2f, u0, v2, u1, v3);
            Slice(x1 - cw - lap, y0 + ch - lap, cw + lap, midH + lap * 2f, u4, v2, u5, v3);
            float cornerW = cw + lap;
            float cornerH = ch + lap;
            Slice(x0, y1 - cornerH, cornerW, cornerH, u0, v0, u1, v1);
            Slice(x1 - cornerW, y1 - cornerH, cornerW, cornerH, u4, v0, u5, v1);
            Slice(x0, y0, cornerW, cornerH, u0, v4, u1, v5);
            Slice(x1 - cornerW, y0, cornerW, cornerH, u4, v4, u5, v5);
            GUI.color = prev;
        }

        static string ClipAvatarName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var chars = new char[AvatarNameMax];
            int n = 0;
            bool gap = false;
            for (int i = 0; i < raw.Length && n < AvatarNameMax; i++)
            {
                char c = raw[i];
                bool ok = char.IsLetterOrDigit(c) || c == '\'' || c == '-' || c == ' ';
                if (!ok) continue;
                if (c == ' ')
                {
                    if (n == 0 || gap) continue;
                    gap = true;
                }
                else gap = false;
                chars[n++] = c;
            }
            while (n > 0 && (chars[n - 1] == ' ' || chars[n - 1] == '-' || chars[n - 1] == '\'')) n--;
            if (n == 0) return "";
            return new string(chars, 0, n);
        }

        static bool AvatarNameDirty(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            string squash = AvatarSquash(low);
            for (int i = 0; i < AvatarBad.Length; i++)
            {
                string bad = AvatarBad[i];
                if (squash == bad) return true;
                if (bad.Length >= 4 && squash.Contains(bad)) return true;
                if (AvatarTokenHas(low, bad)) return true;
            }
            return false;
        }

        static string AvatarSquash(string low)
        {
            var chars = new char[low.Length];
            int n = 0;
            for (int i = 0; i < low.Length; i++)
                if (char.IsLetter(low[i])) chars[n++] = low[i];
            return new string(chars, 0, n);
        }

        static bool AvatarTokenHas(string low, string bad)
        {
            int n = low.Length;
            int i = 0;
            while (i < n)
            {
                while (i < n && !char.IsLetter(low[i])) i++;
                int a = i;
                while (i < n && char.IsLetter(low[i])) i++;
                if (i - a != bad.Length) continue;
                bool match = true;
                for (int k = 0; k < bad.Length; k++)
                {
                    if (low[a + k] == bad[k]) continue;
                    match = false;
                    break;
                }
                if (match) return true;
            }
            return false;
        }

        bool AvatarPoseOnWood() =>
            _avatarPose == AvatarPose.Perched || _avatarPose == AvatarPose.GlovePointing;

        // Lesson yield only. The greet wait uses HomeWanderPoint inside HomeWanderBounds.
        // Circle just above the given point. Velocity faces the way the bird moves.
        static Vector2 AvatarCircle(Vector2 perch, float icon, float clock, out bool faceLeft)
        {
            float ang = clock * 1.35f;
            float rx = icon > 8f ? icon * 0.90f : 28f;
            float ry = icon > 8f ? icon * 0.36f : 12f;
            float sn = Mathf.Sin(ang);
            var p = new Vector2(perch.x + Mathf.Cos(ang) * rx, perch.y - icon * 0.62f + sn * ry);
            faceLeft = sn > 0f;
            return p;
        }

        // Legal centers while the home bird waits for a tap. Reuses AvatarGap (title,
        // rails, and the LEVEL flower's tap square), then the inner middle. The flap
        // quad stays on screen and off that tap square. The greet has no name plate.
        Rect HomeWanderBounds(float s, float icon)
        {
            AvatarGap(s, icon, out float top, out float bot, out float left, out float right);
            float half = icon * 0.5f;
            float reach = half * HomeFlapFit;
            float extra = reach - half;
            if (extra < 0f) extra = 0f;
            if (_adoptLive) bot += AvatarPlateDrop(s);
            left += extra;
            right -= extra;
            if (_adoptLive)
            {
                float under = AdoptCaptionRect(s).yMax + CaptionLayout.BoxPad(PhoneArea.H).y + half;
                // b86: fly under a high banner. A bottom-seated tip (Brandon
                // 2026-12-05) must not drive this box under itself, or Goldie
                // parks over the hibiscus instead of beside her twig.
                if (_bannerLastFrame >= Time.frameCount - 2 && _bannerLast.width > 2f)
                {
                    float flowerY = FlowerPlayRect().yMin - reach;
                    if (_bannerLast.yMin < flowerY)
                        under = Mathf.Max(under, _bannerLast.yMax + half);
                }
                if (under > top) top = under;
            }
            float minX = reach;
            float maxX = PhoneArea.W - reach;
            float minY = reach;
            float maxY = PhoneArea.H - reach;
            if (maxX < minX)
            {
                float mid = PhoneArea.W * 0.5f;
                minX = mid;
                maxX = mid;
            }
            if (maxY < minY)
            {
                float mid = PhoneArea.H * 0.5f;
                minY = mid;
                maxY = mid;
            }
            if (left < minX) left = minX;
            if (right > maxX) right = maxX;
            if (top < minY) top = minY;
            if (bot > maxY) bot = maxY;
            float flowerY = FlowerPlayRect().yMin - reach;
            if (bot > flowerY) bot = flowerY;
            if (right < left)
            {
                float mid = (minX + maxX) * 0.5f;
                left = mid;
                right = mid;
            }
            if (bot < top)
            {
                float mid = flowerY;
                if (mid < minY) mid = minY;
                if (mid > maxY) mid = maxY;
                top = mid;
                bot = mid;
            }
            float cx = (left + right) * 0.5f;
            float cy = (top + bot) * 0.5f;
            float spanX = right - left;
            float spanY = bot - top;
            if (spanX < 0f) spanX = 0f;
            if (spanY < 0f) spanY = 0f;
            float capX = PhoneArea.W * 0.58f;
            if (spanX > capX) spanX = capX;
            spanX *= 0.84f;
            spanY *= 0.84f;
            return new Rect(cx - spanX * 0.5f, cy - spanY * 0.5f, spanX, spanY);
        }

        // Slow drift inside HomeWanderBounds. Faces the way it is moving.
        static Vector2 HomeWanderPoint(Rect box, float clock, out bool faceLeft)
        {
            float ax = clock * 0.45f;
            float ay = clock * 0.29f;
            float x = box.center.x + Mathf.Cos(ax) * (box.width * 0.5f);
            float y = box.center.y + Mathf.Sin(ay) * (box.height * 0.5f);
            float x0 = box.xMin;
            float x1 = box.xMax;
            float y0 = box.yMin;
            float y1 = box.yMax;
            if (x < x0) x = x0;
            if (x > x1) x = x1;
            if (y < y0) y = y0;
            if (y > y1) y = y1;
            faceLeft = Mathf.Sin(ax) > 0f;
            return new Vector2(x, y);
        }

        void BeginAvatarLand(Vector2 from, Vector2 perch, bool thenGlove)
        {
            _avatarPose = AvatarPose.Landing;
            _avatarLandFrom = from;
            _avatarLandTo = perch;
            _avatarLandT = 0f;
            _avatarPerchHold = 0f;
            _avatarLandGlove = thenGlove;
            _avatarGliding = false;
            _avatarCrossing = false;
        }

        void StepAvatarLand(float dt, float s)
        {
            _avatarLandT += dt;
            const float dur = 0.58f;
            float u = Mathf.Clamp01(_avatarLandT / dur);
            float e = Mathf.SmoothStep(0f, 1f, u);
            var p = Vector2.Lerp(_avatarLandFrom, _avatarLandTo, e);
            p.y -= Mathf.Sin(u * Mathf.PI) * 22f * s;
            _avatarPos = p;
            if (Mathf.Abs(_avatarLandTo.x - _avatarLandFrom.x) > 2f)
                _avatarFaceLeft = _avatarLandTo.x < _avatarLandFrom.x;
            if (u < 1f) return;
            _avatarPos = _avatarLandTo;
            _avatarPerchIx = HomeBranchAnchor();
            _awayOn = false;
            _avatarGliding = false;
            _avatarPose = AvatarPose.Perched;
            _avatarFaceLeft = _avatarPos.x >= PhoneArea.W * 0.5f;
            if (!_avatarLandGlove) return;
            _avatarPerchHold = 0.18f;
        }

        // FromRight garden limb at half size. AvatarBranchMul is the only scale:
        // growing branchPx so the middle pad cleared the rail is what made the
        // twig full size and left it floating under the caption. PlaceRight seats
        // the visible wood, then the root bleeds off the right edge so the twig
        // grows out of the scenery. The bird is on HomeBranchAnchor, the tip.
        void PlaceHomeBranch(float s)
        {
            WoodWorld(out float worldW, out float worldH);
            float h = PhoneArea.H > 2f ? PhoneArea.H : s * 720f;
            float ppu = h / (WorldBuilder.CamOrtho * 2f);
            if (ppu < 1f) ppu = 1f;

            float branchPx = ppu * AvatarBranchMul;
            float woodW = branchPx * worldW;
            float woodH = branchPx * worldH;
            HomeTwigRect(Vector2.zero, woodW, woodH, out var probe);
            float visH = probe.height > 8f ? probe.height : 8f;
            float visW = probe.width > 8f ? probe.width : 8f;

            float drop = AvatarNeedsName() ? 0f : AvatarPlateDrop(s);
            float levelTop = FlowerLevelTop();
            float y = levelTop - visH - drop - 8f * s;
            var disc = FlowerDisc(FlowerPlayRect(), 0f);
            if (disc.width > 2f && y + visH > disc.yMin - 4f * s)
                y = disc.yMin - visH - 8f * s;
            if (_adoptLive && _adoptLineR.height > 2f && y < _adoptLineR.yMax && y + visH > _adoptLineR.yMin)
                y = _adoptLineR.yMax + 8f * s;
            float cap = CaptionFloorY(s);
            if (y < cap) y = cap;

            var mounted = PlaceRight(s, visW, visH, y);
            float inset = Mathf.Max(8f * s, PhoneArea.W - PhoneArea.Safe.xMax + 6f);
            mounted.x += inset + 14f * s;

            _limbCenter = new Vector2(mounted.x - probe.x, mounted.y - probe.y);
            _limbW = woodW;
            _limbH = woodH;
            _limbPx = branchPx;
            _limbOn = true;
            float icon = HomeAvatarIcon(s);
            _avatarFitIcon = icon;
            float world = AvatarBirdWorld();
            float birdPx = world > 0.001f ? icon / world : 0.01f;
            var seated = LimbBirdSeated(_limbCenter, branchPx, birdPx, true, HomeBranchAnchor());
            // b103 (Brandon): the bird and its name tag never overlap the right rail (pig, hive, poker). The
            // full three-slot column is the keep-out, so a hive that arrives later cannot land under the bird.
            var col = SplashRailColumn(true, 3, s);
            var anchor = PerchAnchor(seated, icon, true, 0f, 0f);
            var birdBox = new Rect(anchor.x - icon * 0.5f, anchor.y - icon * 0.5f, icon, icon);
            float shift = AvatarRailShift(birdBox, AvatarPlateRect(anchor, icon, s), col, 8f * s);
            if (shift > 0f)
            {
                _limbCenter.x -= shift;
                seated.x -= shift;
            }
            for (int i = 0; i < _avatarPerches.Length; i++)
                _avatarPerches[i] = seated;
        }

        // How far left the bird + tag must move so neither touches the rail column. 0 when already clear.
        public static float AvatarRailShift(Rect bird, Rect plate, Rect column, float gap)
        {
            if (column.width < 2f || column.height < 2f) return 0f;
            var keep = new Rect(column.x - gap, column.y - gap, column.width + gap * 2f, column.height + gap * 2f);
            float xMax = Mathf.Max(bird.xMax, plate.xMax);
            bool vert = (bird.yMax > keep.yMin && bird.yMin < keep.yMax) || (plate.yMax > keep.yMin && plate.yMin < keep.yMax);
            if (!vert || xMax <= keep.xMin) return 0f;
            return xMax - keep.xMin;
        }

        // Full-size rail stack, so a button that is still sliding in stays reserved.
        Rect SplashRailColumn(bool right, int slots, float s)
        {
            float size = SplashRailSize();
            float gap = SplashRailGap();
            var anchor = HomeRailRect(right, size);
            float top = anchor.y - size - gap;
            int n = slots < 1 ? 1 : slots;
            float h = size * n + gap * (n - 1);
            if (!right) h += size * 0.32f;
            float pad = 6f * s;
            return new Rect(anchor.x - pad, top - pad, size + pad * 2f, h + pad * 2f);
        }

        Vector2 AvatarHomePoint()
        {
            int i = HomeBranchAnchor();
            if (i < 0 || i >= _avatarPerches.Length) i = 0;
            return _avatarPerches[i];
        }

        // Rest body is 1024px at 280 ppu, drawn at the garden bird scale.
        static float AvatarBirdWorld() => (1024f / 280f) * BranchView.BirdScale.y;

        static void WoodWorld(out float worldW, out float worldH)
        {
            var wood = SpriteCatalog.Branch;
            float ppu = wood != null && wood.pixelsPerUnit > 1f ? wood.pixelsPerUnit : 140f;
            float bw = wood != null ? wood.rect.width : 1280f;
            float bh = wood != null ? wood.rect.height : 720f;
            worldW = bw / ppu * WorldBuilder.WoodScaleX;
            worldH = bh / ppu * 0.50f;
            if (worldW < 0.1f) worldW = 5.85f;
            if (worldH < 0.1f) worldH = 2.57f;
        }

        static void FitWood(float maxW, float maxH, out float woodW, out float woodH, out float px)
        {
            WoodWorld(out float worldW, out float worldH);
            float aspect = worldW / worldH;
            woodW = Mathf.Max(8f, maxW);
            woodH = woodW / aspect;
            if (maxH > 8f && woodH > maxH)
            {
                woodH = maxH;
                woodW = woodH * aspect;
            }
            px = woodW / worldW;
        }

        // Bird center whose toes meet the painted pad. GUI Y grows downward.
        // branchPx and the bird scale match, so one px places both the seat and the lift.
        static Vector2 LimbBird(Vector2 center, float px, bool fromRight, int seat)
        {
            return LimbBirdSeated(center, px, px, fromRight, seat);
        }

        // Same seat on a limb drawn at branchPx. RestLift uses birdPx, so a larger
        // bird still plants its toe row on the bark instead of hovering above it.
        static Vector2 LimbBirdSeated(Vector2 center, float branchPx, float birdPx, bool fromRight, int seat)
        {
            if (seat < 0) seat = 0;
            if (seat > 4) seat = 4;
            var local = WorldBuilder.SeatLocal(seat, false, fromRight);
            float y = local.y * branchPx + BranchView.RestLift * birdPx;
            return new Vector2(center.x + local.x * branchPx, center.y - y);
        }

        // Toes settle this fraction of the bird body into the bark, so a resting bird
        // reads as planted and never as hovering over the branch tip.
        const float PerchToeSink = 0.02f;

        // The ONE resting-bird center. seat is the branch-tip point LimbBirdSeated
        // returned. A bird at rest does not bob: it sits at the seat, sunk by
        // PerchToeSink. Only a happy hop (hop01 counts 1 to 0, hopPx is its height)
        // lifts it. Off the perch (flying, landing) the caller's position is kept.
        // Home bird, adopt bird, and their name tags/hit rects all read this.
        static Vector2 PerchAnchor(Vector2 seat, float icon, bool onPerch, float hop01, float hopPx)
        {
            float lift = hop01 > 0f ? Mathf.Sin((1f - hop01) * Mathf.PI) * hopPx : 0f;
            float sink = onPerch ? icon * PerchToeSink : 0f;
            return new Vector2(seat.x, seat.y + sink - lift);
        }

        // Adopt scene, or the saved bird once it has a perch. Hidden under the streak sign.
        bool HomeLimbVisible()
        {
            if (_adoptLive || _adoptStep == AdoptStep.Settle) return true;
            if (!AvatarHomeOn()) return false;
            if (_avatarHold || !_avatarPlaced) return false;
            if (_streakSlide >= 0f && !_avatarTutor) return false;
            return true;
        }

        // edgeRoot: the length that runs behind the right rail and off the screen.
        // The perch side is drawn later, on top of the flower and under the bird.
        void DrawHomeLimbSide(bool edgeRoot)
        {
            if (!_limbOn) return;
            float s = DeviceFit.Ui();
            var rail = SplashRailColumn(true, 3, s);
            float cut = rail.width > 2f ? rail.xMin : PhoneArea.W;
            if (edgeRoot)
                DrawHomeLimbs(cut, PhoneArea.W + 24f);
            else
                DrawHomeLimbs(0f, cut);
        }

        void DrawHomeLimbs(float x0, float x1)
        {
            if (!_limbOn || PhoneArea.H < 2f || x1 < x0 + 2f) return;
            var clip = new Rect(x0, 0f, x1 - x0, PhoneArea.H);
            GUI.BeginGroup(clip);
            DrawHomeTwig(new Vector2(_limbCenter.x - x0, _limbCenter.y), _limbW, _limbH);
            GUI.EndGroup();
            // Perch half only (group starts at x = 0). Leaves rotate via GUI.matrix.
            // RotateAroundPivot writes identity first; inside BeginGroup that inverts
            // the clip, and the bird drawn next — a new color texture — paints under
            // the foliage. World birds use FlockSort.Apply for the same "stay in
            // front of what should be behind you" rule. This bird is IMGUI.
            if (x0 < 1f)
            {
                HomeTwigRect(_limbCenter, _limbW, _limbH, out var vis);
                DrawHomeTwigLeaves(_limbCenter, vis.height, _limbPx);
            }
        }

        // Visible slice of the full sheet. center/woodW/woodH are the uncropped limb.
        static void HomeTwigRect(Vector2 center, float woodW, float woodH, out Rect vis)
        {
            float u0 = HomeTwigX0 / HomeTwigTexW;
            float u1 = HomeTwigX1 / HomeTwigTexW;
            float topFrac = HomeTwigTop / HomeTwigTexH;
            float botFrac = HomeTwigBot / HomeTwigTexH;
            float x = center.x - woodW * 0.5f + u0 * woodW;
            float y = center.y - woodH * 0.5f + topFrac * woodH;
            vis = new Rect(x, y, (u1 - u0) * woodW, (botFrac - topFrac) * woodH);
        }

        // In-place flip. HomeTwigX0 + HomeTwigX1 must stay equal to HomeTwigTexW,
        // so this is the sheet-center FromRight mirror LimbBirdSeated reads.
        // A matrix flip inside BeginGroup inverts the clip and hides the limb.
        static Rect HomeTwigUv()
        {
            float u0 = HomeTwigX0 / HomeTwigTexW;
            float u1 = HomeTwigX1 / HomeTwigTexW;
            float v = (HomeTwigTexH - HomeTwigBot) / HomeTwigTexH;
            float vh = (HomeTwigBot - HomeTwigTop) / HomeTwigTexH;
            return new Rect(u1, v, u0 - u1, vh);
        }

        void DrawHomeTwig(Vector2 center, float w, float h)
        {
            if (w < 4f || h < 4f) return;
            var wood = SpriteCatalog.Branch;
            if (wood == null || wood.texture == null) return;
            HomeTwigRect(center, w, h, out var r);
            if (r.width < 2f || r.height < 2f) return;
            var prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(r, wood.texture, HomeTwigUv());
            GUI.color = prev;
        }

        void DrawHomeTwigLeaves(Vector2 center, float visH, float px)
        {
            var leaf = SpriteCatalog.Leaf;
            if (leaf == null || leaf.texture == null || px < 0.5f) return;
            float lh = Mathf.Clamp(px * 0.42f, visH * 0.16f, visH * 0.38f);
            float t = AdPause.Unscaled;
            DrawOneLeaf(leaf, center, px, true, HomeBranchAnchor(), -0.20f, lh * 0.90f, -18f, t, 0);
            DrawOneLeaf(leaf, center, px, true, HomeBranchAnchor(), 0.12f, lh * 0.70f, 14f, t, 1);
            DrawOneLeaf(leaf, center, px, true, HomeBranchAnchor(), 0.30f, lh * 0.82f, 22f, t, 2);
        }

        static void DrawOneLeaf(Sprite leaf, Vector2 center, float px, bool fromRight, int seat, float along, float height, float deg, float time, int i)
        {
            var local = WorldBuilder.SeatLocal(seat, false, fromRight);
            float side = fromRight ? -1f : 1f;
            float x = center.x + (local.x + side * along) * px;
            float stem = center.y - local.y * px;
            float aspect = leaf.rect.height > 1f ? leaf.rect.width / leaf.rect.height : 0.56f;
            float lw = height * aspect;
            var r = new Rect(x - lw * 0.5f, stem - height, lw, height);
            float sway = Mathf.Sin(time * 1.25f + i * 1.7f) * 5f;
            // FromRight mirrors the art and the lean, same as LeafDraw.Pose.
            float tilt = fromRight ? -(deg + sway) : deg + sway;
            var uv = fromRight ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
            var m = GUI.matrix;
            var prev = GUI.color;
            float g = 0.82f + 0.06f * (i & 1);
            GUI.color = new Color(g, 1f, g * 0.9f, 1f);
            if (Mathf.Abs(tilt) > 0.4f)
                GUIUtility.RotateAroundPivot(tilt, new Vector2(r.center.x, r.yMax));
            GUI.DrawTextureWithTexCoords(r, leaf.texture, uv, true);
            GUI.matrix = m;
            GUI.color = prev;
        }
    }
}
