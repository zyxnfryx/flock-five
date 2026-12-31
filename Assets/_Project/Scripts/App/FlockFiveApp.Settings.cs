using System.Collections;
using UnityEngine;

namespace FlockFive
{
    public sealed partial class FlockFiveApp
    {
        bool _settingsOpen;
        SettingsPhase _settingsPhase;
        float _settingsAt;
        bool _smokePlayed;
        bool _smokeNoted;
        bool _gearHeld;
        AdConsent.HomeCard _homePrompt;

        // Build 79 drew the gear at 40px times scale. Build 80 grows that by 1.3.
        // Build 81 draws 0.75 of that and pins the top-left to the safe-area corner.
        public const float SettingsGearRef = 40f;
        public const float SettingsGearGrow = 1.3f;
        public const float SettingsGearShrink = 0.75f;
        // 10pt sits in the 8–12 pt corner margin.
        public const float SettingsGearMarginPt = 10f;

        // Pixels per point. 1179×2556 is 393×852 at 3×, so height / 852 is 3.
        public static float SettingsGearPxPerPt(float h)
        {
            float pt = h / 852f;
            if (pt < 1f) pt = 1f;
            return pt;
        }

        public static float SettingsGearScale(float h)
        {
            float s = h / 720f;
            if (s < 0.5f) s = 0.5f;
            return s;
        }

        // Build 80 drawn side, before the build 81 shrink.
        public static float SettingsGearBuild80Size(float h)
        {
            return Mathf.Max(44f, SettingsGearRef * SettingsGearGrow * SettingsGearScale(h));
        }

        public static float SettingsGearDrawnSize(float h)
        {
            return SettingsGearBuild80Size(h) * SettingsGearShrink;
        }

        // 44pt. The hit uses this when the shrunk icon is smaller.
        public static float SettingsGearMinHit(float h)
        {
            return 44f * SettingsGearPxPerPt(h);
        }

        public static float SettingsGearMargin(float h)
        {
            return SettingsGearMarginPt * SettingsGearPxPerPt(h);
        }

        // Safe-area top-left plus the corner margin. Empty safe area is the screen corner.
        // b103 (Brandon): tablets get extra corner buffer so the gear clears the window-control dots.
        // 0 on phones; eases in with Wide() like the other tablet caps.
        public const float SettingsGearTabletInsetPt = 14f;
        public static float SettingsGearTabletInset(float h, float window)
        {
            return SettingsGearTabletInsetPt * SettingsGearPxPerPt(h) * DeviceFit.Wide(window);
        }

        static Vector2 SettingsGearOrigin(float w, float h, Rect safe)
        {
            float m = SettingsGearMargin(h) + SettingsGearTabletInset(h, DeviceFit.TestWindow ?? DeviceFit.WindowAspect(w, h));
            float safeTop = 0f;
            float x = m;
            if (safe.width >= 2f && safe.height >= 2f)
            {
                safeTop = GuiTopInset(h, safe);
                x = safe.xMin + m;
            }
            if (x < m) x = m;
            return new Vector2(x, TopControlY(h, safe, safeTop + m));
        }

        public static Rect SettingsGearDrawnRect(float w, float h, Rect safe)
        {
            var o = SettingsGearOrigin(w, h, safe);
            float size = SettingsGearDrawnSize(h);
            return new Rect(o.x, o.y, size, size);
        }

        // Hit. Same top-left as the icon. Extends down and right past a small icon.
        public static Rect SettingsGearRect(float w, float h, Rect safe)
        {
            var drawn = SettingsGearDrawnRect(w, h, safe);
            float hit = Mathf.Max(drawn.width, SettingsGearMinHit(h));
            return new Rect(drawn.x, drawn.y, hit, hit);
        }

        HomeGearQuery HomeGearNow()
        {
            bool home = _splash && _home == HomeFace.Splash;
            HomeCover cover = HomeCover.None;
            if (_hiveIntroLive) cover |= HomeCover.HiveIntro;
            if (_pokerIntroLive) cover |= HomeCover.PokerIntro;
            if (_dailyIntroLive && !_dailyOpen) cover |= HomeCover.DailyIntro;
            if (_dailyIntroLive && _dailyOpen) cover |= HomeCover.DailyClaim;
            if (_welcomeOpen || _welcomeGlove) cover |= HomeCover.Welcome;
            if (_dailyAskOpen) cover |= HomeCover.DailyAsk;
            if (_adoptLive) cover |= HomeCover.Adopt;
            if (_avatarRename) cover |= HomeCover.AvatarRename;
            if (_streakSlide >= 0f) cover |= HomeCover.Streak;
            if (_restartAsk != RestartAsk.None) cover |= HomeCover.KeepMultiplier;
            if (VipOffer.IsOpen) cover |= HomeCover.Vip;
            if (_dailyOpen) cover |= HomeCover.DailyCard;
            if (_settingsOpen) cover |= HomeCover.Settings;
            bool forced = false;
            if (home && !HomeChainOpen())
            {
                // Rail gloves still take the gear. The post-level chain does not.
                if (HomeStepRail() >= 0) forced = true;
                if (ForcedGloveUp()) forced = true;
            }
            return new HomeGearQuery { Home = home, Cover = cover, ForcedTap = forced };
        }

        // Hit before the popups. A forced glove step keeps the gear up and drops the tap.
        // An open sheet owns the gear (tap again closes). Transitions swallow later.
        void PollHomeGear()
        {
            _gearHeld = false;
            if (_settingsOpen) return;
            var q = HomeGearNow();
            var r = SettingsGearRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            var e = Event.current;
            bool release = e != null && e.type == EventType.MouseUp && e.button == 0;
            var gui = e != null ? PlayPointer.Gui(e) : default;
            if (release && _exitPointerHeld)
            {
                int eventId = ResolveExitEventId(e);
                bool takes = GearTakesRelease(_exitPointerHeld, _exitPointerId, eventId, true, gui, r);
                if (!takes && eventId == _exitPointerId)
                {
                    ClearLevelExit();
                    GUIUtility.hotControl = 0;
                    SwallowGearTap(r);
                    return;
                }
            }
            if (!HomeGear.AcceptsTap(q) || VeilBlocks(r))
            {
                if (HomeGear.Shown(q) || VeilBlocks(r)) SwallowGearTap(r);
                return;
            }
            bool gearDown = e != null && e.type == EventType.MouseDown && e.button == 0;
            var gearAt = e != null ? PlayPointer.Gui(e) : r.center;
            FeedResumeHudButton(3, r, gearAt, gearDown, release, out _gearHeld);
        }

        void TickSettingsMotion()
        {
            var next = SettingsMotion.Settled(_settingsPhase, SettingsMotion.Age(AdPause.Unscaled, _settingsAt));
            if (next == _settingsPhase) return;
            _settingsPhase = next;
            _settingsAt = AdPause.Unscaled;
            _settingsOpen = next != SettingsPhase.Closed;
            if (next == SettingsPhase.Closed) AudioGuard.OnSceneOrPopupClosed();
            else AudioGuard.Hold("settings");
        }

        void ApplySettingsHit(SettingsMotion.Hit hit)
        {
            var next = SettingsMotion.AfterHit(_settingsPhase, hit);
            if (next == _settingsPhase) return;
            _settingsPhase = next;
            _settingsAt = AdPause.Unscaled;
            _settingsOpen = next != SettingsPhase.Closed;
            if (next == SettingsPhase.Closed) AudioGuard.OnSceneOrPopupClosed();
            else AudioGuard.Hold("settings");
            Sfx.CardTap();
        }

        // Editor stills plant a settled pose. Play taps go through AfterHit.
        void PoseSettings(bool open)
        {
            _settingsOpen = open;
            _settingsPhase = open ? SettingsPhase.Open : SettingsPhase.Closed;
            _settingsAt = AdPause.Unscaled;
        }

        static void SwallowGearTap(Rect r)
        {
            var e = Event.current;
            if (e == null || r.width < 2f) return;
            if (!r.Contains(PlayPointer.Gui(e))) return;
            var t = e.type;
            if (t != EventType.MouseDown && t != EventType.MouseUp && t != EventType.MouseDrag) return;
            if (t == EventType.MouseUp) GUIUtility.hotControl = 0;
            e.Use();
        }

        // Painted after the home dimmers. The open sheet paints the cog itself,
        // above its overlay, so this pass stays out while Settings is up.
        void PaintHomeGear()
        {
            var q = HomeGearNow();
            if (!HomeGear.Shown(q) || !HomeGear.AboveDimmer(q) || _settingsOpen) return;
            if (SettingsMotion.GearPassFor(q.Home, _settingsPhase) != SettingsMotion.GearPass.AboveDimmer) return;
            // b94 (Brandon): one shared check. When an open modal veil blocks the gear's rect, the
            // gear is not drawn either, so it is never visible but dead (Daily Bonus popup and any
            // other veil). Where the tap works, nothing changes.
            if (VeilBlocks(SettingsGearRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe))) return;
            DrawSettingsGear(0f, _gearHeld);
        }

        // Informational any-tap lessons leave the gear alone so it can open Settings.
        bool HomeGearExempt(Vector2 p)
        {
            if (_settingsOpen) return false;
            var q = HomeGearNow();
            if (!HomeGear.AcceptsTap(q)) return false;
            var r = SettingsGearRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            return r.width >= 2f && r.Contains(p);
        }

        // The post-level captions leave Play alone, the same way they leave the gear.
        bool PlayExempt(Vector2 p)
        {
            // Play does not dismiss the caption. Loading the level is a
            // separate gate (HomeDialogBlocksPlay), so the greet stays up.
            if (!HomeChainOpen() || _home != HomeFace.Splash) return false;
            var level = SplashPress.LevelRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            return level.width >= 2f && level.Contains(p);
        }

        bool PlayRect(Rect button)
        {
            var level = SplashPress.LevelRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            if (level.width < 2f || button.width < 2f) return false;
            return level.Contains(button.center) || button.Contains(level.center);
        }

        // Sound On/Off and the master slider share the first row. Privacy, then
        // the Do Not Sell checkbox. The card is a flat wood panel (no oval vignette).
        // The dim fades under the card. The cog is painted after both.
        void DrawSettingsSheet(float s)
        {
            _hitLock = 0;
            if (s < 0.5f) s = 0.5f;
            float age = SettingsMotion.Age(AdPause.Unscaled, _settingsAt);
            var frame = SettingsSheet.Layout(PhoneArea.W, PhoneArea.H, PhoneArea.Safe, TopHud());
            float pad = Mathf.Max(16f, 12f * s);
            float travel = SettingsMotion.DropTravel(frame.Card.yMax, pad);
            float dy = SettingsMotion.PanelOffset(_settingsPhase, age, travel);
            float dim = SettingsMotion.OverlayAlpha(_settingsPhase, age);
            float spin = SettingsMotion.GearDegrees(_settingsPhase, age);
            frame = frame.OffsetY(dy);
            var card = frame.Card;
            var rows = frame.Body;
            var titleR = frame.Title;

            bool gearHeld = false;
            bool linkHeld = false;
            bool rowHeld = false;
            bool animHeld = false;
            bool soundHeld = false;
            bool slideHeld = false;
            bool xHeld = false;
            bool link = false;
            bool flip = false;
            bool flipAnim = false;
            bool soundFlip = false;
            bool slideCommit = false;
            float slid = AudioGuard.MasterVolume;
            var hit = SettingsMotion.Hit.None;
            if (SettingsMotion.BlocksInput(_settingsPhase))
                SwallowSettingsPointer();
            else
            {
                var gearHit = SettingsGearRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
                var screen = new Rect(0f, 0f, PhoneArea.W, PhoneArea.H);
                bool gearFire = HitPad(gearHit, out gearHeld);
                bool close = HitPad(CloseTapRect(frame.Close), out xHeld);
                bool settled = _settingsPhase == SettingsPhase.Open && SettingsPanelSettled(age);
                var ev = Event.current;
                bool evDown = ev != null && ev.type == EventType.MouseDown && ev.button == 0;
                bool evUp = ev != null && ev.type == EventType.MouseUp && ev.button == 0;
                var at = ev != null ? PlayPointer.Gui(ev) : default;
                soundFlip = HitPad(rows.SoundToggle, out soundHeld);
                if (evDown && settled && rows.SoundToggle.Contains(at)) _soundArmed = true;
                if (evUp)
                {
                    soundFlip = ToggleMayFlip(settled, _soundArmed, rows.SoundToggle.Contains(at));
                    _soundArmed = false;
                }
                else soundFlip = false;
                slid = DragMaster(rows.SoundSlider, slid, s, out slideHeld, out slideCommit);
                link = HitPad(rows.PrivacyLink, out linkHeld);
                var rowHit = new Rect(rows.Label.x, rows.Label.y, rows.Toggle.xMax - rows.Label.x, rows.Label.height);
                flip = HitPad(rowHit, out rowHeld);
                if (evDown && settled && rowHit.Contains(at)) _dnsArmed = true;
                if (evUp)
                {
                    flip = ToggleMayFlip(settled, _dnsArmed, rowHit.Contains(at));
                    _dnsArmed = false;
                }
                else flip = false;
                var animHit = new Rect(rows.AnimateLabel.x, rows.AnimateLabel.y, rows.AnimateToggle.xMax - rows.AnimateLabel.x, rows.AnimateLabel.height);
                flipAnim = HitPad(animHit, out animHeld);
                if (evDown && settled && animHit.Contains(at)) _animArmed = true;
                if (evUp)
                {
                    flipAnim = ToggleMayFlip(settled, _animArmed, animHit.Contains(at));
                    _animArmed = false;
                }
                else flipAnim = false;
                HitPad(card, out _);
                bool overlay = HitPad(screen, out _);
                if (gearFire) hit = SettingsMotion.Hit.Gear;
                else if (close) hit = SettingsMotion.Hit.Close;
                else if (overlay) hit = SettingsMotion.Hit.Overlay;
            }

            if (Texture2D.whiteTexture != null)
            {
                DrawSettingsDim(dim);
                DrawWoodPanel(card, s);

                var title = GuiPool.Label(GuiSlot.SettingsTitle);
                title.fontStyle = FontStyle.Bold;
                title.alignment = TextAnchor.MiddleCenter;
                title.wordWrap = false;
                title.fontSize = FitFont(title, "Settings", titleR.width * 0.9f, titleR.height * 0.8f, 16, Mathf.Max(22, Mathf.RoundToInt(32f * s)));
                StampOutlined(titleR, "Settings", title, new Color(1f, 0.97f, 0.90f, 1f), 0, Mathf.Max(3, Mathf.RoundToInt(title.fontSize * 0.12f)));

                DrawSoundRow(rows.SoundToggle, rows.SoundSlider, soundHeld, slideHeld, s);

                var linkSt = GuiPool.Label(GuiSlot.SettingsLink);
                linkSt.fontStyle = FontStyle.Bold;
                linkSt.alignment = TextAnchor.MiddleLeft;
                linkSt.wordWrap = false;
                float textW = Mathf.Max(8f, rows.Toggle.xMin - rows.PrivacyLink.x - 8f * s);
                linkSt.fontSize = FitFont(
                    linkSt, SettingsSheet.PrivacyLabel,
                    textW, rows.PrivacyLink.height * 0.62f,
                    14, Mathf.Max(16, Mathf.RoundToInt(22f * s)));
                var linkCol = linkHeld ? new Color(1f, 1f, 0.94f, 1f) : new Color(1f, 0.97f, 0.90f, 1f);
                StampOutlined(rows.PrivacyLink, SettingsSheet.PrivacyLabel, linkSt, linkCol, 0, Mathf.Max(2, Mathf.RoundToInt(linkSt.fontSize * 0.16f)));

                float sw = rows.Toggle.width;
                var chev = new Rect(
                    rows.Toggle.x,
                    rows.PrivacyLink.y + (rows.PrivacyLink.height - sw) * 0.5f,
                    sw, sw);
                var chevSt = GuiPool.Label(GuiSlot.SettingsChevron);
                chevSt.fontStyle = FontStyle.Bold;
                chevSt.alignment = TextAnchor.MiddleCenter;
                chevSt.wordWrap = false;
                chevSt.fontSize = FitFont(chevSt, "\u203A", chev.width * 0.8f, chev.height * 0.8f, 16, Mathf.Max(20, Mathf.RoundToInt(28f * s)));
                StampOutlined(chev, "\u203A", chevSt, linkCol, 0, Mathf.Max(2, Mathf.RoundToInt(chevSt.fontSize * 0.12f)));

                var rowSt = GuiPool.Label(GuiSlot.SettingsRow);
                rowSt.fontStyle = FontStyle.Bold;
                rowSt.alignment = TextAnchor.MiddleLeft;
                rowSt.wordWrap = true;
                rowSt.fontSize = FitFontWrapped(
                    rowSt, SettingsSheet.DoNotSellLabel,
                    rows.Label.width * 0.96f, rows.Label.height * 0.88f,
                    13, Mathf.Max(16, Mathf.RoundToInt(20f * s)));
                StampOutlined(
                    rows.Label, SettingsSheet.DoNotSellLabel, rowSt,
                    new Color(1f, 0.97f, 0.90f, 1f), 0, Mathf.Max(2, Mathf.RoundToInt(rowSt.fontSize * 0.14f)));

                bool on = AdConsent.DoNotSell;
                DrawCheckbox(rows.Toggle, on, rowHeld);
                if (on) DrawCheckMark(Inset(rows.Toggle, 0.22f), new Color(0.20f, 0.42f, 0.16f, 1f));

                var animSt = GuiPool.Label(GuiSlot.SettingsAnimate);
                animSt.fontStyle = FontStyle.Bold;
                animSt.alignment = TextAnchor.MiddleLeft;
                animSt.wordWrap = true;
                animSt.fontSize = FitFontWrapped(
                    animSt, SettingsSheet.AnimateLabel,
                    rows.AnimateLabel.width * 0.96f, rows.AnimateLabel.height * 0.88f,
                    13, Mathf.Max(16, Mathf.RoundToInt(20f * s)));
                StampOutlined(
                    rows.AnimateLabel, SettingsSheet.AnimateLabel, animSt,
                    new Color(1f, 0.97f, 0.90f, 1f), 0, Mathf.Max(2, Mathf.RoundToInt(animSt.fontSize * 0.14f)));
                bool animOn = BackgroundMotion.On;
                DrawCheckbox(rows.AnimateToggle, animOn, animHeld);
                if (animOn) DrawCheckMark(Inset(rows.AnimateToggle, 0.22f), new Color(0.20f, 0.42f, 0.16f, 1f));

                var xBtn = frame.Close;
#if DEVELOPMENT_BUILD
                DrawDevSha(card, s);
#endif
                DrawGiftCloseX(xBtn, xHeld, s);
                var pass = SettingsMotion.GearPassFor(HomeGearNow().Home, _settingsPhase);
                if (pass == SettingsMotion.GearPass.AboveOverlay || _settingsOpen)
                    DrawSettingsGear(spin, gearHeld);

                var next = SettingsMotion.AfterHit(_settingsPhase, hit);
                if (next != _settingsPhase)
                {
                    ApplySettingsHit(hit);
                    return;
                }
                if (SettingsMotion.BlocksInput(_settingsPhase)) return;
                if (link)
                {
                    Sfx.CardTap();
                    if (!string.IsNullOrEmpty(SettingsSheet.PrivacyUrl))
                        Application.OpenURL(SettingsSheet.PrivacyUrl);
                    return;
                }
                if (flip)
                {
                    _tapWho = "do-not-sell";
                    AdConsent.DoNotSell = !on;
                    Sfx.CardTap();
                }
                if (flipAnim)
                {
                    BackgroundMotion.On = !animOn;
                    Sfx.CardTap();
                }
                if (slideCommit)
                    AudioGuard.SetMasterVolume(slid, true);
                else if (Mathf.Abs(slid - AudioGuard.MasterVolume) > 0.0005f)
                    AudioGuard.SetMasterVolume(slid, false);
                if (soundFlip)
                {
                    AudioGuard.ToggleMuted();
                    if (!AudioGuard.Muted) Sfx.CardTap();
                }
                return;
            }

            DrawSettingsGear(spin, gearHeld);
            ApplySettingsHit(hit);
        }

#if DEVELOPMENT_BUILD
        public static string DevSettingsSha(string sha)
        {
            if (string.IsNullOrEmpty(sha)) return "";
            sha = sha.Trim();
            int n = sha.Length < 8 ? sha.Length : 8;
            for (int i = 0; i < n; i++)
            {
                char c = sha[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return "";
            }
            if (n < 7) return "";
            return n == sha.Length ? sha : sha.Substring(0, n);
        }

        void DrawDevSha(Rect card, float s)
        {
            string sha = DevSettingsSha(DevShaStamp.Sha);
            if (sha.Length == 0) return;
            var st = GuiPool.Label(GuiSlot.SettingsLink);
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = false;
            st.fontSize = Mathf.Max(10, Mathf.RoundToInt(11f * s));
            var r = new Rect(card.x + 8f, card.yMax - 32f * s, card.width - 16f, 14f * s);
            StampOutlined(r, sha, st, new Color(1f, 0.97f, 0.90f, 0.7f), 0, 1);
        }
#endif

        // Full-screen black under the card. The cog is drawn after this, at full color.
        void DrawSettingsDim(float alpha)
        {
            if (alpha > 1f) alpha = 1f;
            ModalBlock.Paint(ModalBlock.Id.Settings, new Color(0f, 0f, 0f, alpha));
        }

        // Corner cog. Positive degrees spin clockwise. Alpha stays 1 so the dim cannot grey it.
        void DrawSettingsGear(float degrees, bool held)
        {
            var q = HomeGearNow();
            if (!HomeGear.Shown(q) || !HomeGear.AboveDimmer(q)) return;
            var tex = GearIcon.Texture();
            if (tex == null) return;
            var drawn = SettingsGearDrawnRect(PhoneArea.W, PhoneArea.H, PhoneArea.Safe);
            var draw = drawn;
            if (held)
            {
                float k = 0.93f;
                float ox = drawn.width * (1f - k) * 0.5f;
                float oy = drawn.height * (1f - k) * 0.5f + drawn.height * 0.028f;
                draw = new Rect(drawn.x + ox, drawn.y + oy, drawn.width * k, drawn.height * k);
            }
            var prevM = GUI.matrix;
            var prevC = GUI.color;
            if (Mathf.Abs(degrees) > 0.05f)
                GUIUtility.RotateAroundPivot(degrees, draw.center);
            GUI.color = held ? new Color(0.62f, 0.52f, 0.40f, 1f) : Color.white;
            GUI.DrawTexture(draw, tex, ScaleMode.ScaleToFit, true);
            GUI.matrix = prevM;
            GUI.color = prevC;
        }

        static void SwallowSettingsPointer()
        {
            var e = Event.current;
            if (e == null) return;
            var t = e.type;
            if (t != EventType.MouseDown && t != EventType.MouseUp && t != EventType.MouseDrag) return;
            if (t == EventType.MouseUp) GUIUtility.hotControl = 0;
            e.Use();
        }

        // Sound On / Sound Off beside the master slider. The knob stays on the
        // saved level while muted, so turning sound back on restores it.
        void DrawSoundRow(Rect toggle, Rect slider, bool heldToggle, bool heldSlide, float scale)
        {
            var tex = Texture2D.whiteTexture;
            if (tex == null || toggle.width < 2f || slider.width < 2f) return;
            bool muted = AudioGuard.Muted;
            string label = muted ? SettingsSheet.SoundOffLabel : SettingsSheet.SoundOnLabel;

            GUI.color = heldToggle ? new Color(0.95f, 0.78f, 0.32f, 1f) : new Color(0.55f, 0.34f, 0.12f, 1f);
            GUI.DrawTexture(toggle, tex);
            float inset = Mathf.Max(4f, toggle.height * 0.12f);
            var face = new Rect(toggle.x + inset, toggle.y + inset, toggle.width - inset * 2f, toggle.height - inset * 2f);
            GUI.color = muted ? new Color(0.24f, 0.14f, 0.07f, 1f) : new Color(0.99f, 0.97f, 0.90f, 1f);
            GUI.DrawTexture(face, tex);

            var st = GuiPool.Label(GuiSlot.SettingsSound);
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = false;
            var ink = muted ? new Color(1f, 0.96f, 0.86f, 1f) : new Color(0.22f, 0.12f, 0.05f, 1f);
            int hi = Mathf.Max(20, Mathf.RoundToInt(28f * scale));
            st.fontSize = FitFont(st, label, face.width * 0.90f, face.height * 0.70f, 15, hi);
            int rim = muted ? Mathf.Max(2, Mathf.RoundToInt(st.fontSize * 0.10f)) : 0;
            StampOutlined(face, label, st, ink, 0, rim);

            float level = AudioGuard.MasterVolume;
            MasterSliderGeom(slider, scale, level, out var track, out var knob, out var fill);
            GUI.color = new Color(0.14f, 0.08f, 0.04f, 1f);
            GUI.DrawTexture(track, tex);
            GUI.color = muted ? new Color(0.42f, 0.30f, 0.16f, 1f) : new Color(0.93f, 0.74f, 0.26f, 1f);
            GUI.DrawTexture(fill, tex);
            GUI.color = new Color(0.28f, 0.16f, 0.06f, 1f);
            GUI.DrawTexture(knob, tex);
            float lip = Mathf.Max(3f, knob.width * 0.16f);
            GUI.color = heldSlide ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(1f, 0.97f, 0.88f, 1f);
            GUI.DrawTexture(new Rect(knob.x + lip, knob.y + lip, knob.width - lip * 2f, knob.height - lip * 2f), tex);
            GUI.color = Color.white;
        }

        // Track, fill, and knob. Paint and drag share this so the thumb sits under the finger.
        static void MasterSliderGeom(Rect slider, float scale, float level, out Rect track, out Rect knob, out Rect fill)
        {
            if (scale < 0.5f) scale = 0.5f;
            if (level < 0f) level = 0f;
            if (level > 1f) level = 1f;
            // Tall enough that the long half-row track reads as a control, not a hairline.
            float trackH = Mathf.Clamp(slider.height * 0.46f, 16f, slider.height * 0.56f);
            float side = Mathf.Max(6f, slider.height * 0.06f);
            track = new Rect(slider.x + side, slider.center.y - trackH * 0.5f, Mathf.Max(8f, slider.width - side * 2f), trackH);
            float knobW = Mathf.Clamp(track.height * 1.05f, 18f, track.height * 1.55f);
            float travel = Mathf.Max(1f, track.width - knobW);
            float kx = track.x + travel * level;
            fill = new Rect(track.x, track.y, Mathf.Max(4f, kx - track.x + knobW * 0.5f), track.height);
            if (fill.xMax > track.xMax) fill.width = track.xMax - fill.x;
            float knobH = knobW * 1.35f;
            knob = new Rect(kx, track.center.y - knobH * 0.5f, knobW, knobH);
        }

        // Drag inside the slider row. commit is the mouse-up that should persist.
        static float DragMaster(Rect hit, float value, float scale, out bool held, out bool commit)
        {
            commit = false;
            held = false;
            if (hit.width < 2f) return value;
            int id = GUIUtility.GetControlID("flockfive.master".GetHashCode(), FocusType.Passive, hit);
            var e = Event.current;
            if (e == null) return value;
            bool hot = GUIUtility.hotControl == id;
            var type = e.GetTypeForControl(id);
            if (type == EventType.MouseDown && e.button == 0 && hit.Contains(PlayPointer.Gui(e)))
            {
                GUIUtility.hotControl = id;
                e.Use();
                held = true;
                return SliderAt(hit, PlayPointer.Gui(e).x, scale);
            }
            if (hot && (type == EventType.MouseDrag || type == EventType.MouseUp))
            {
                float v = SliderAt(hit, PlayPointer.Gui(e).x, scale);
                if (type == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    commit = true;
                }
                else held = true;
                e.Use();
                return v;
            }
            held = hot;
            return value;
        }

        // Level from the same knob-center travel MasterSliderGeom paints.
        static float SliderAt(Rect hit, float x, float scale)
        {
            MasterSliderGeom(hit, scale, 0f, out _, out var lo, out _);
            MasterSliderGeom(hit, scale, 1f, out _, out var hi, out _);
            float left = lo.center.x;
            float span = hi.center.x - left;
            if (span < 1f) return 0f;
            float u = (x - left) / span;
            if (u < 0f) u = 0f;
            if (u > 1f) u = 1f;
            return u;
        }

        // Square box. Empty when off. The check is drawn by the caller when on.
        static void DrawCheckbox(Rect box, bool on, bool held)
        {
            if (box.width < 2f || box.height < 2f || Texture2D.whiteTexture == null) return;
            var tex = Texture2D.whiteTexture;
            GUI.color = held ? new Color(0.95f, 0.78f, 0.32f, 1f) : new Color(0.62f, 0.42f, 0.14f, 1f);
            GUI.DrawTexture(box, tex);
            float inset = Mathf.Max(3f, box.width * 0.14f);
            var inner = new Rect(box.x + inset, box.y + inset, box.width - inset * 2f, box.height - inset * 2f);
            GUI.color = on ? new Color(0.99f, 0.96f, 0.88f, 1f) : new Color(0.93f, 0.88f, 0.76f, 1f);
            GUI.DrawTexture(inner, tex);
            GUI.color = Color.white;
        }

        // Flat wood slab and a gold rim. White texture only, so the blanket oval stays out.
        static void DrawWoodPanel(Rect card, float s)
        {
            var tex = Texture2D.whiteTexture;
            if (tex == null || card.width < 4f || card.height < 4f) return;
            float edge = Mathf.Max(8f, 11f * s);
            GUI.color = new Color(0.10f, 0.06f, 0.03f, 0.28f);
            GUI.DrawTexture(new Rect(card.x + 3f * s, card.y + 5f * s, card.width, card.height), tex);
            GUI.color = new Color(0.34f, 0.18f, 0.07f, 1f);
            GUI.DrawTexture(card, tex);
            GUI.color = new Color(0.86f, 0.68f, 0.30f, 1f);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f, card.width - 6f, card.height - 6f), tex);
            GUI.color = new Color(0.55f, 0.36f, 0.12f, 1f);
            float lip = Mathf.Max(2f, 3f * s);
            GUI.DrawTexture(new Rect(card.x + edge, card.y + edge, card.width - edge * 2f, card.height - edge * 2f), tex);
            GUI.color = new Color(0.48f, 0.29f, 0.12f, 1f);
            GUI.DrawTexture(new Rect(card.x + edge + lip, card.y + edge + lip, card.width - (edge + lip) * 2f, card.height - (edge + lip) * 2f), tex);
            GUI.color = new Color(1f, 0.90f, 0.55f, 0.55f);
            GUI.DrawTexture(new Rect(card.x + edge, card.y + edge, card.width - edge * 2f, Mathf.Max(2f, 3f * s)), tex);
            GUI.color = Color.white;
        }

        // A home coach or a modal eats Play. Greet, the bird, naming, and
        // Tap Daily are coaches: Play must not skip them into the garden.
        bool HomeDialogBlocksPlay()
        {
            if (!_splash || _home != HomeFace.Splash) return false;
            if (_avatarRename || _adoptLive || _adoptStep != AdoptStep.Off) return true;
            if ((_dailyIntro || _dailyIntroLive) && !_dailyOpen) return true;
            if (_hiveIntroLive || _pokerIntroLive) return true;
            return _welcomeOpen || _dailyAskOpen || _settingsOpen
                || _restartAsk != RestartAsk.None;
        }

        // Same path as the LEVEL flower: badger leap, otherwise the gate sting and Load.
        bool PressLevelButton()
        {
            if (StartupInputHeld) return false; // b112: cover holds input
            if (HomeDialogBlocksPlay()) return false;
            ParkHomeChainForPlay();
            ClearCaptionForWipe();
            if (!HomeChainOwed() && TakeBadgerFlower())
            {
                if (!LevelCurtain.LoadStarted) LevelCurtain.Clear();
                return true;
            }
            if (_splash && LevelCurtain.LoadStarted) LevelCurtain.Clear();
            if (!LevelCurtain.Armed) LevelCurtain.Arm(AdPause.Unscaled);
            if (!LevelCurtain.LoadStarted)
            {
                LevelCurtain.BeginLoad();
                Sfx.GateGo();
                Load(LevelData.NextPlay);
                LevelCurtain.MarkReady();
                LevelCurtain.Fire(AdPause.Unscaled);
            }
            return true;
        }

        // The wipe covers the splash. Drop the plate and the hand first.
        void ClearCaptionForWipe()
        {
            _cueLine = null;
            _cueSpoken = null;
            _gloveVis = false;
            _gloveTapRect = default;
            _gloveTapRectOn = false;
            _gloveTapHit = null;
            _gloveTapFrame = -1;
            DropGlovePress();
        }

        // Simulator hook. Absent the argument and the env var, this returns before it touches consent or the level.
        void MaybeSmokeLaunch()
        {
            if (_smokePlayed || !AdConsent.SmokeAutoPlay()) return;
            if (!AdConsent.FirstFrameReady) return;
            if (!_smokeNoted)
            {
                _smokeNoted = true;
                Debug.Log("FF_SMOKE state=played=" + (_smokePlayed ? 1 : 0)
                    + " first=" + (AdConsent.FirstFrameReady ? 1 : 0)
                    + " argc=" + AdConsent.SmokeArgc
                    + " argv=" + (AdConsent.SmokeArgv ? 1 : 0)
                    + " native=" + (AdConsent.SmokeNative ? 1 : 0)
                    + " env=" + (AdConsent.SmokeEnv ? 1 : 0)
                    + " splash=" + (_splash ? 1 : 0)
                    + " home=" + _home
                    + " badger=" + BadgerOwed());
            }
            if (!_splash || _home != HomeFace.Splash) return;
            _smokePlayed = true;
            AdConsent.DismissTransient();
            PressLevelButton();
        }

#if UNITY_WEBGL && DEVELOPMENT_BUILD
        bool _devLevelSkipDone;
        bool _devOnboardingStamped;
        bool _devForceRewards;
        bool _devForceRewardsNofill;
        // 0 = not read yet, 1 = armed (still offering), 2 = done or not asked for.
        int _devForceWelcome;

        // DEV-ONLY. Inspect-only. Not a shipping-path proof. Compiled only for WebGL
        // development builds, like MaybeDevLevelSkip. ?forceWelcome=1 clears the welcome
        // bonus prefs once after the first frame, then keeps offering the bonus through the
        // real OfferWelcome until its own gates let the card queue. Dismissal is unchanged.
        void MaybeDevForceWelcome()
        {
            if (_devForceWelcome == 2) return;
            if (StartupInputHeld || !AdConsent.FirstFrameReady) return;
            if (_devForceWelcome == 0)
            {
                string url = Application.absoluteURL;
                if (string.IsNullOrEmpty(url) || !DevLevelSkip.ForceWelcomeFromUrl(url))
                {
                    _devForceWelcome = 2;
                    return;
                }
                PlayerPrefs.DeleteKey(WelcomeBonusKey);
                PlayerPrefs.SetInt(WelcomePendingKey, 1);
                PlayerPrefs.Save();
                _devForceWelcome = 1;
                Debug.Log("FF_DEV_FORCE welcome=armed");
            }
            if (_welcomeOpen || _welcomeQueued || PlayerPrefs.GetInt(WelcomeBonusKey, 0) != 0)
            {
                _devForceWelcome = 2;
                Debug.Log("FF_DEV_FORCE welcome=1");
                return;
            }
            OfferWelcome();
        }

        // WebGL Development inspect hook only. Not a shipping-path change.
        // Compiled only for WebGL development builds. Device, iOS, Android,
        // and release player builds do not contain it. Open the page with
        // ?fflevel=3 (lightning still owed) or ?fflevel=5 (bee still owed).
        // Other gardens load too, with both of those lessons stamped seen.
        // ?skipOnboarding=1 is the same kind of inspect hook. Alone, or with
        // ?fflevel=, it stamps the home cascade seen, seeds the purse, and,
        // with no fflevel, loads garden 2.
        // Garden 2 can nap: a finished flock whose color is not on a feeder sleeps.
        // The nap rule tip is left unseen so that first Zzz can still raise it.
        // ?keepTips=1 on that skip also leaves the kit and feeder plates owed.
        // Those three prefs are what hide FeederLine and SleepLine ("color")
        // and the kit line. Leaf, the first-garden coach, and the pest lessons
        // stay stamped: a live leaf or coach blocks the feeder plate.
        // ?forceFeeder=1 turns one feeder and raises that plate.
        // ?forceNap=1 stacks a flock no feeder wants and seats them asleep.
        // The plate stays down until Zzz has been drawn on an open stage.
        // ?openPoker=1 stays on the home shell, deals one hand, and draws it
        // so the Back tip is the plate on screen. The Back pref stays owed.
        // ?forceClear=1 is a WebGL Development inspect hook only, not a
        // shipping-path change. It waits until the star wipe is down and the
        // garden is playable, and on an ostrich garden until the entrance
        // (honk, stride, plant) has returned him to idle. Then it empties the
        // board and calls TryScoreGarden, the same win latch a
        // StageClearingCollect reaches, so the real Collect / Watch Ad card
        // opens. Default off.
        // ?forceRewards=1 is a WebGL Development inspect hook only, not a
        // shipping-path change. It is honored only with skipOnboarding=1 and
        // does nothing to entrance timing. After the forceClear wait it makes
        // Watch Ad / 2X offerable, grants one album card, and unlocks the
        // album Upgrade glove. A tap on that button completes through the
        // real RewardedGrant path (displayed, rewarded, flush) instead of
        // waiting on LevelPlay. It does not grant No Ads.
        void MaybeDevLevelSkip()
        {
            if (_devLevelSkipDone) return;
            if (StartupInputHeld) return;
            if (!_splash || _home != HomeFace.Splash) return;
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return;
            var plan = DevLevelSkip.Plan(url, LevelData.Count);
            if (plan.Index < 0 && !plan.OpenPoker)
            {
                if (!AdConsent.FirstFrameReady) return;
                _devLevelSkipDone = true;
                return;
            }
            // AdConsent opens its card at the end of the first frame. WebGL is
            // not iOS, so Tracking.Undecided() stays true and the ATT sheet is
            // the in-game pre-prompt. Stamp the ask (and drop a held pre-prompt)
            // and dismiss the in-session card before that paint. The garden load
            // still waits for the first frame, same as ?fflevel= alone.
            if (plan.SkipOnboarding && !_devOnboardingStamped)
            {
                _devOnboardingStamped = true;
                StampDevOnboardingSeen();
                AdConsent.DismissTransient();
            }
            if (!AdConsent.FirstFrameReady) return;
            _devLevelSkipDone = true;
            if (plan.Index >= 0) PlayerPrefs.SetInt("flockfive.next", plan.Index);
            PlayerPrefs.SetInt(CoachKey, 1);
            PlayerPrefs.SetInt(CoachLeafKey, 1);
            PlayerPrefs.SetInt(CoachSparrowKey, 1);
            PlayerPrefs.SetInt(CoachHawkKey, 1);
            PlayerPrefs.SetInt(CoachOstrichKey, 1);
            // keepTips=1 leaves the rule plates owed, including a stamp left by an
            // earlier skip in this browser profile. The home coaches (daily,
            // album, poker intro, stuck gift, bee, adopt) are restored after
            // the cascade stamp below. forceFeeder separately restores the
            // leaf, sparrow, hawk, and ostrich lessons.
            if (plan.KeepTips)
            {
                PlayerPrefs.DeleteKey(RuleTips.KitKey);
                PlayerPrefs.DeleteKey(RuleTips.FeederKey);
                PlayerPrefs.DeleteKey(RuleTips.SleepKey);
            }
            else
            {
                PlayerPrefs.SetInt(RuleTips.KitKey, 1);
                PlayerPrefs.SetInt(RuleTips.FeederKey, 1);
                // Nap tip stays owed on the skip path. A plain ?fflevel= still marks it seen.
                if (plan.SkipOnboarding) PlayerPrefs.DeleteKey(RuleTips.SleepKey);
                else PlayerPrefs.SetInt(RuleTips.SleepKey, 1);
            }
            if (plan.KeepBee) PlayerPrefs.DeleteKey(CoachBeeKey);
            else PlayerPrefs.SetInt(CoachBeeKey, 1);
            if (plan.KeepFire)
            {
                PlayerPrefs.DeleteKey(CoachFireKey);
                PlayerPrefs.DeleteKey(LightningStrike.StruckKey);
            }
            else
            {
                PlayerPrefs.SetInt(CoachFireKey, 1);
                PlayerPrefs.SetInt(LightningStrike.StruckKey, 1);
            }
            if (plan.SkipOnboarding) StampDevOnboardingSeen();
            if (plan.KeepTips)
            {
                // After the cascade stamp. Daily (and its claim), album, hive,
                // the poker intro, the stuck gift, the bee lesson, and adopt
                // stay owed so those coaches can still appear.
                PlayerPrefs.DeleteKey(CoachDailyKey);
                PlayerPrefs.DeleteKey(CoachPokerKey);
                PlayerPrefs.DeleteKey(CoachPokerPageKey);
                PlayerPrefs.DeleteKey(CoachHiveKey);
                PlayerPrefs.DeleteKey(CoachHiveGardenKey);
                PlayerPrefs.DeleteKey(CoachHiveAlbumKey);
                PlayerPrefs.DeleteKey(CoachHiveUpgradeKey);
                PlayerPrefs.DeleteKey(CoachGiftKey);
                PlayerPrefs.DeleteKey(CoachBeeKey);
                PlayerPrefs.DeleteKey(AvatarAdoptedPref);
                PlayerPrefs.DeleteKey(AvatarNamedPref);
            }
            if (plan.ForceFeeder)
            {
                PlayerPrefs.DeleteKey(RuleTips.FeederKey);
                // The real leaf, sparrow, hawk, and ostrich lessons stay owed.
                PlayerPrefs.DeleteKey(CoachLeafKey);
                PlayerPrefs.DeleteKey(CoachSparrowKey);
                PlayerPrefs.DeleteKey(CoachHawkKey);
                PlayerPrefs.DeleteKey(CoachOstrichKey);
            }
            if (plan.ForceNap) PlayerPrefs.DeleteKey(RuleTips.SleepKey);
            PlayerPrefs.Save();
            AdConsent.DismissTransient();
            if (plan.SkipOnboarding)
                Debug.Log("FF_DEV_SKIP_ONBOARDING display=" + (plan.Index + 1) + " coins=" + Purse.Coins
                    + " keepTips=" + (plan.KeepTips ? 1 : 0)
                    + " forceFeeder=" + (plan.ForceFeeder ? 1 : 0)
                    + " forceNap=" + (plan.ForceNap ? 1 : 0)
                    + " openPoker=" + (plan.OpenPoker ? 1 : 0)
                    + " forceClear=" + (plan.ForceClear ? 1 : 0)
                    + " forceRewards=" + (plan.ForceRewards ? 1 : 0)
                    + " forceRewardsNofill=" + (plan.ForceRewardsNofill ? 1 : 0));
            DevLevelSkip.PastBadgerArmed = plan.PastBadger;
            DevLevelSkip.KeepTipsArmed = plan.KeepTips;
            DevLevelSkip.ForceDailyArmed = plan.ForceDaily;
            DevLevelSkip.ForceUpgradeArmed = plan.ForceUpgrade;
            if (plan.ForceDaily)
            {
                PlayerPrefs.SetInt(AvatarAdoptedPref, 1);
                PlayerPrefs.SetInt(AvatarNamedPref, 1);
                PlayerPrefs.Save();
                _splash = true;
                _home = HomeFace.Splash;
                _dailyAskOpen = true;
                _dailyAskAt = AdPause.Unscaled;
                Debug.Log("FF_DEV_FORCE daily=1 home=1");
                return;
            }
            if (!string.IsNullOrEmpty(plan.ForceHome))
            {
                DevOpenHomeTip(plan.ForceHome);
                return;
            }
            if (plan.ForcePokerBet)
            {
                DevOpenPokerBet();
                return;
            }
            if (plan.ForcePokerDraw)
            {
                DevOpenPokerHold();
                return;
            }
            if (plan.ForceUpgrade)
            {
                DevOpenUpgrade();
                return;
            }
            if (plan.OpenPoker)
            {
                DevOpenPokerTable();
                return;
            }
            // keepTips alone is the home adopt tip. A garden force still loads.
            if (plan.KeepTips && !plan.ForceFeeder && !plan.ForceNap && !plan.ForceClear
                && !plan.ForceRewards && !plan.ForceRestart && !plan.ForceGiftYours && !plan.PastBadger)
            {
                DevOpenHomeTip("intro");
                Debug.Log("FF_DEV_FORCE keepTips=1 home=adopt");
                return;
            }
            Debug.Log("FF_DEV_LEVEL display=" + (plan.Index + 1) + " keepBee=" + (plan.KeepBee ? 1 : 0)
                + " keepFire=" + (plan.KeepFire ? 1 : 0));
            if (!LevelCurtain.Armed) LevelCurtain.Arm(AdPause.Unscaled);
            if (!LevelCurtain.LoadStarted)
            {
                LevelCurtain.BeginLoad();
                Sfx.GateGo();
                Load(plan.Index);
                LevelCurtain.MarkReady();
                LevelCurtain.Fire(AdPause.Unscaled);
            }
            int napBranch = plan.ForceNap ? DevForceSleepingFlock(plan.ForceFeeder) : -1;
            if (napBranch >= 0)
                StartCoroutine(DevRaiseForcedNap(napBranch));
            if (plan.ForceFeeder) DevForceFeederPlate();
            if (plan.ForceRestart)
            {
                _restartAsk = RestartAsk.Sure;
                Debug.Log("FF_DEV_FORCE restart=1");
            }
            if (plan.ForceGiftYours)
            {
                _gift = GiftFace.Thanks;
                _giftThanksAt = AdPause.Unscaled;
                Debug.Log("FF_DEV_FORCE gift=yours");
            }
            if (plan.ForceClear)
            {
                _devForceRewards = plan.ForceRewards;
                _devForceRewardsNofill = plan.ForceRewardsNofill;
                StartCoroutine(DevForceStageClear());
            }
        }

        // One limb becomes five of a color no feeder wants, then Sync seats them
        // asleep. Returns that limb, or -1 when the board cannot nap.
        // Zzz is drawn in LateUpdate. The plate waits for that draw.
        int DevForceSleepingFlock(bool feederPlateToo)
        {
            if (_board == null) return -1;
            BirdColor nap = BirdColor.Ruby;
            bool free = false;
            for (int c = 0; c < 5; c++)
            {
                var col = (BirdColor)c;
                if (_board.LiveHas(col)) continue;
                nap = col;
                free = true;
                break;
            }
            if (!free && _board.Live != null && _board.Live.Length > 0)
            {
                nap = _board.Live[0] ?? BirdColor.Ruby;
                _board.Live[0] = null;
                // Clearing the bulb is itself a feeder turn. Stamp that plate
                // seen so it does not cover the nap, unless this URL also asked
                // for the feeder plate.
                if (!feederPlateToo) PlayerPrefs.SetInt(RuleTips.FeederKey, 1);
            }
            int branch = -1;
            for (int i = 0; i < _board.Branches.Count; i++)
            {
                var br = _board.Branches[i];
                if (br == null || br.Broken || br.Burned || br.IsBonus) continue;
                branch = i;
                break;
            }
            if (branch < 0) return -1;
            var limb = _board.Branches[branch];
            limb.Birds.Clear();
            limb.Shrouded.Clear();
            limb.Broken = false;
            limb.AdLocked = false;
            for (int i = 0; i < BranchState.Cap; i++)
            {
                limb.Birds.Add(new Bird(nap, BirdKit.Plain));
                limb.Shrouded.Add(false);
            }
            SyncAll();
            Sfx.Sleep();
            return _board.IsSleeping(branch) ? branch : -1;
        }

        // Seats are asleep. The plate stays down through the star wipe. Counting
        // starts only once that wipe is gone and the garden is the picture, and
        // Zzz has to stay up for a beat before the raise. The raise still
        // requires NapBegun. This does not call ShowRuleTip for sleep.
        IEnumerator DevRaiseForcedNap(int branch)
        {
            _devNapHold = true;
            float waited = 0f;
            float open = 0f;
            while (waited < 6f)
            {
                bool begun = BranchNapBegun(branch);
                bool wipe = DevLevelSkip.NapWipeCovers(PressRainbow.Live(), PressRainbow.StageHeld());
                if (DevLevelSkip.NapPlateReady(begun, wipe, open)) break;
                if (begun && !wipe) open += Mathf.Max(Time.unscaledDeltaTime, 0.01f);
                else open = 0f;
                waited += Mathf.Max(Time.unscaledDeltaTime, 0.01f);
                yield return null;
            }
            _devNapHold = false;
            bool garden = !DevLevelSkip.NapWipeCovers(PressRainbow.Live(), PressRainbow.StageHeld());
            if (garden && BranchNapBegun(branch)) RaiseRuleSleepTip();
            Debug.Log("FF_DEV_FORCE nap=1 tip=" + (_ruleTip == RuleTip.Sleep ? 1 : 0));
        }

        // The bulb changes, then the feeder plate is shown directly so OCR does
        // not have to play until a real collect turns a feeder.
        void DevForceFeederPlate()
        {
            if (_board != null && _board.Live != null && _board.Live.Length > 0)
            {
                BirdColor? before = _board.Live[0];
                BirdColor next = before == BirdColor.Violet ? BirdColor.Peach : BirdColor.Violet;
                for (int c = 0; c < 5; c++)
                {
                    var col = (BirdColor)c;
                    if (before == col || _board.LiveHas(col)) continue;
                    next = col;
                    break;
                }
                _board.Live[0] = next;
                SyncAll();
            }
            ShowRuleTip(RuleTip.Feeder);
            ArmLeafIntro();
            if (SparrowDue()) BeginPestCue(PestCueSparrow);
            else if (HawkDue()) BeginPestCue(PestCueHawk);
            else if (OstrichDue()) BeginPestCue(PestCueOstrich);
            Debug.Log("FF_DEV_FORCE feeder=1 tip=" + (_ruleTip == RuleTip.Feeder ? 1 : 0)
                + " leaf=" + (_leafIntro ? 1 : 0)
                + " pest=" + _pestCue);
        }

        // Home shell, one dealt-and-drawn hand, Back still owed. The page and
        // dealt prefs are stamped and this visit is the lesson hand, so the
        // Back gate holds the result instead of settling it away. The home
        // poker intro was already stamped with the cascade.
        // DEV-ONLY. Home, on one tip. intro is the adopt greet. daily and poker
        // stamp the bird named so that tip is the one on screen.
        void DevOpenHomeTip(string which)
        {
            _splash = true;
            _home = HomeFace.Splash;
            _dailyAskOpen = false;
            _adoptLive = false;
            _adoptOwed = false;
            _adoptStep = AdoptStep.Off;
            if (which == "daily" || which == "poker")
            {
                PlayerPrefs.SetInt(AvatarAdoptedPref, 1);
                PlayerPrefs.SetInt(AvatarNamedPref, 1);
                _birdSettledOnBranch = true;
                _avatarPlaced = true;
                _hiveIntro = false;
                _dailyIntro = false;
                _pokerIntro = false;
                if (which == "daily")
                {
                    PlayerPrefs.DeleteKey(CoachDailyKey);
                    PlayerPrefs.SetInt(CoachPokerKey, 1);
                    PlayerPrefs.SetInt(CoachHiveKey, 1);
                    _dailyIntro = true;
                    _dailyIntroLive = true;
                }
                else
                {
                    PlayerPrefs.SetInt(CoachDailyKey, 1);
                    PlayerPrefs.DeleteKey(CoachPokerKey);
                    PlayerPrefs.SetInt(CoachHiveKey, 1);
                    _pokerIntro = true;
                    _pokerIntroLive = true;
                }
                PlayerPrefs.Save();
                Debug.Log("FF_DEV_FORCE home=" + which);
                return;
            }
            PlayerPrefs.DeleteKey(AvatarAdoptedPref);
            PlayerPrefs.DeleteKey(AvatarNamedPref);
            PlayerPrefs.Save();
            _adoptOwed = true;
            _birdSettledOnBranch = false;
            _avatarPlaced = false;
            Debug.Log("FF_DEV_FORCE home=intro");
        }

        // DEV-ONLY. Idle table, nothing dealt, so the bet tip is the plate.
        void DevOpenPokerBet()
        {
            PlayerPrefs.DeleteKey(CoachPokerPageKey);
            PlayerPrefs.DeleteKey(CoachPokerDealtKey);
            PlayerPrefs.Save();
            _pokerLessonHand = false;
            _pokerPageOn = true;
            _pokerPageStep = 1;
            _pokerDealHint = true;
            _pokerDealAimOk = false;
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerPayOpen = false;
            _fivesOpen = false;
            _pokerStamp = false;
            _pokerMotion = PokerMotion.None;
            _pokerWinT = -1f;
            _splash = true;
            _home = HomeFace.Poker;
            NotePokerIntroLeft(false);
            BirdPoker.Boot();
            BirdPoker.BeginVisit();
            BirdPoker.SyncBet();
            LessonLine(PokerBetLine);
            Debug.Log("FF_DEV_FORCE poker=bet phase=" + BirdPoker.PhaseNow
                + " coins=" + Purse.Coins);
        }

        // DEV-ONLY. One dealt hand, not drawn, so the hold / DRAW tip is the plate.
        void DevOpenPokerHold()
        {
            PlayerPrefs.DeleteKey(CoachPokerPageKey);
            PlayerPrefs.Save();
            _pokerLessonHand = true;
            _pokerPageOn = true;
            _pokerPageStep = 3;
            _pokerDealHint = false;
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerPayOpen = false;
            _fivesOpen = false;
            _pokerStamp = false;
            _pokerMotion = PokerMotion.None;
            _pokerWinT = -1f;
            _splash = true;
            _home = HomeFace.Poker;
            NotePokerIntroLeft(false);
            BirdPoker.Boot();
            BirdPoker.BeginVisit();
            BirdPoker.SyncBet();
            bool dealt = BirdPoker.Deal();
            LessonLine(PokerHoldLine);
            Debug.Log("FF_DEV_FORCE poker=draw dealt=" + (dealt ? 1 : 0)
                + " phase=" + BirdPoker.PhaseNow
                + " coins=" + Purse.Coins);
        }

        // DEV-ONLY. Album open on an owned card with the free Upgrade coach.
        void DevOpenUpgrade()
        {
            BadgerCopy.MarkCoach();
            var visit = Hive.TakeVisitor();
            PlayerPrefs.SetInt(CoachHiveAlbumKey, 1);
            PlayerPrefs.DeleteKey(CoachHiveUpgradeKey);
            PlayerPrefs.SetInt(AvatarAdoptedPref, 1);
            PlayerPrefs.Save();
            _albumTutorOn = false;
            _upgradeTutorDone = false;
            _upgradeTutorKnown = false;
            _splash = true;
            _home = HomeFace.Hive;
            _hiveInspect = visit.Slot;
            _hiveInspectT = 1f;
            _hiveInspectClosing = false;
            _albumOpenFrames = 4;
            _albumOpenAt = 0f;
            _hivePageTurn = 1f;
            BeginUpgradeTutor();
            Debug.Log("FF_DEV_FORCE upgrade=1 slot=" + visit.Slot
                + " unlocked=" + (Hive.UpgradesUnlocked ? 1 : 0));
        }

        void DevOpenPokerTable()
        {
            PlayerPrefs.DeleteKey(CoachPokerBackKey);
            _pokerBackDone = false;
            _pokerBackKnown = true;
            PlayerPrefs.SetInt(CoachPokerPageKey, 1);
            PlayerPrefs.SetInt(CoachPokerDealtKey, 1);
            PlayerPrefs.Save();
            _pokerLessonHand = true;
            _pokerPageOn = false;
            _pokerPageStep = -1;
            _pokerDealHint = false;
            _pokerDealAimOk = false;
            _pokerIntro = false;
            _pokerIntroLive = false;
            _pokerPayOpen = false;
            _fivesOpen = false;
            _pokerStamp = false;
            _pokerMotion = PokerMotion.None;
            _pokerWinT = -1f;
            _splash = true;
            _home = HomeFace.Poker;
            NotePokerIntroLeft(false);
            BirdPoker.Boot();
            BirdPoker.BeginVisit();
            BirdPoker.SyncBet();
            bool dealt = BirdPoker.Deal();
            bool drawn = dealt && BirdPoker.Draw();
            Debug.Log("FF_DEV_FORCE openPoker=1 dealt=" + (dealt ? 1 : 0)
                + " drawn=" + (drawn ? 1 : 0)
                + " coins=" + Purse.Coins
                + " backOwed=" + (PokerBackDone() ? 0 : 1));
        }

        // WebGL Development inspect hook only. Not a shipping-path change.
        // After the garden is on screen. The star wipe is LevelCurtain (armed
        // until the bloom finishes). An ostrich entrance is the non-idle act:
        // today's chain is strut, honk, then shake, and the arrival keeps the
        // stride act through the plant until EndEntrance sets idle. The first
        // idle frame, before that movement, is not the end. Then the board is
        // emptied and TryScoreGarden runs. That is the latch Collect calls
        // after StageClearingCollect, and it is what opens the real Collect /
        // Watch Ad card. No second overlay. forceRewards, when set, runs only
        // after this wait, so it cannot move the entrance.
        IEnumerator DevForceStageClear()
        {
            float waited = 0f;
            bool saw = false;
            while (true)
            {
                if (_splash || _board == null || _restarting || _won) yield break;
                bool ostrich = _board.Ostrich != null && _board.Ostrich.Alive && _garden.Ostrich != null;
                bool moving = false;
                bool idle = true;
                if (ostrich)
                {
                    var act = _garden.Ostrich.Act;
                    idle = act == OstrichAct.Idle;
                    moving = !idle;
                    if (moving) saw = true;
                }
                bool presented = !LevelCurtain.Armed && !GardenFit.Busy;
                if (DevLevelSkip.ForceClearReady(presented, ostrich, moving, idle, saw, waited))
                    break;
                waited += Mathf.Max(Time.unscaledDeltaTime, 0.01f);
                yield return null;
            }
            if (_splash || _board == null || _restarting || _won) yield break;
            if (_devForceRewards) ArmDevInspectRewards();
            var list = _board.Branches;
            for (int i = 0; i < list.Count; i++)
            {
                var br = list[i];
                if (br == null) continue;
                br.Birds.Clear();
                br.Shrouded.Clear();
            }
            _board.Displaced.Clear();
            SyncAll();
            bool scored = TryScoreGarden();
            Debug.Log("FF_DEV_FORCE clear=1 display=" + LevelData.DisplayNumber
                + " scored=" + (scored ? 1 : 0)
                + " saw=" + (saw ? 1 : 0)
                + " waited=" + waited.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        // WebGL Development inspect hook only. Not a shipping-path change.
        // Runs only after DevForceStageClear has waited out the wipe and any
        // ostrich entrance. Watch Ad / 2X need a ready rewarded unit and a
        // clear count outside the new-player grace. One Hive.TakeVisitor card
        // is what the album sheet and the card-back honeycombs read. The
        // Upgrade glove arms in that album inspect only after the first
        // honey-badger coach stamp (Hive.UpgradesUnlocked) and only while the
        // upgrade lesson is still owed. The beehive rail already opens the
        // album; the playing-cards icon stays Poker. NoAds.Grant is not called
        // and flockfive.noads is not written.
        void ArmDevInspectRewards()
        {
            // ?forceRewards=nofill (or forceRewards=1&forceAdFail=1) still shows
            // 2X, then the tap takes the real no-fill path. The earned stub stays
            // on ?forceRewards=1 alone.
            if (_devForceRewardsNofill) Ads.ArmInspectRewardOfferNoFill();
            else Ads.ArmInspectRewardOffer();
            var visit = Hive.TakeVisitor();
            _levelBees.Add(visit);
            NoteHiveCue(visit);
            BadgerCopy.MarkCoach();
            PlayerPrefs.DeleteKey(CoachHiveUpgradeKey);
            _upgradeTutorDone = false;
            _upgradeTutorKnown = false;
            PlayerPrefs.Save();
            Debug.Log("FF_DEV_FORCE rewards=1 nofill=" + (_devForceRewardsNofill ? 1 : 0)
                + " adReady=" + (Ads.RewardedReady ? 1 : 0)
                + " clears=" + Ads.SessionClears
                + " card=" + visit.Slot
                + " upgrade=" + (Hive.UpgradesUnlocked ? 1 : 0)
                + " noAds=" + (NoAds.Owned ? 1 : 0));
        }

        // Home cascade the inspector otherwise has to tap through before a garden
        // with both restart and the hive can show. Keys are the live gates:
        // ATT ask finished (AdConsent.Consider returns none once ask >= 2; WebGL
        // never gets a system dialog, and EditorHoldAtt would paint the sheet
        // without reading that key), avatar adopted and named (AdoptResume stays
        // off; Goldie is the Gold suggestion BeginAdopt writes), Daily and poker
        // intros, and the collection lesson. CoachPokerKey is only the home
        // intro. It does not stamp the in-table page lesson or the Back tip.
        // CoachHiveKey is also what draws the garden hive. The in-garden hive
        // callout and the album tutor are the collection follow-ups, so they are
        // stamped too. The bee-card plate is CoachBeeKey, already stamped above
        // unless this garden asked to keep it. The nap rule tip is cleared, not
        // stamped: Garden 2 can sleep a flock that has no feeder, and the tip
        // has to be able to open on that first Zzz. Kit and feeder are cleared
        // only when the URL also says keepTips=1, and that happens in
        // MaybeDevLevelSkip so this home cascade is the same either way. Coins
        // go through Purse.Credit so flockfive.coins and its PrefGuard checksum
        // match what the rail and the poker deal read back (including the Boot
        // on the next home).
        void StampDevOnboardingSeen()
        {
            PlayerPrefs.SetInt(AdConsent.AttAskKey, 2);
            AdConsent.EditorHoldAtt = false;
            PlayerPrefs.DeleteKey(RuleTips.SleepKey);
            int seed = DevLevelSkip.CoinsToSeed(Purse.Coins);
            if (seed > 0) Purse.Credit(seed);
            PlayerPrefs.SetInt(AvatarPref, (int)BirdColor.Gold);
            PlayerPrefs.SetString(AvatarNamePref, "Goldie");
            PlayerPrefs.SetInt(AvatarAdoptedPref, 1);
            PlayerPrefs.SetInt(AvatarNamedPref, 1);
            PlayerPrefs.SetInt(CoachDailyKey, 1);
            PlayerPrefs.SetInt(CoachPokerKey, 1);
            PlayerPrefs.SetInt(CoachHiveKey, 1);
            PlayerPrefs.SetInt(CoachHiveGardenKey, 1);
            PlayerPrefs.SetInt(CoachHiveAlbumKey, 1);
            PlayerPrefs.Save();
        }
#endif

        void PollHomeAtt()
        {
            bool mid = !_splash;
            bool coach;
            if (_splash)
            {
                HomeModals(out bool hard, out bool soft);
                var step = HomePopupChain.Next(DailyReminder.PromptDue(), _dailyAskOpen,
                    PlayerPrefs.GetInt(WelcomePendingKey, 0) != 0, _welcomeOpen || _welcomeQueued, false);
                bool earlier = step == HomePopupChain.Card.Reminder || step == HomePopupChain.Card.Welcome;
                coach = hard || soft || earlier || HomeTutorLive() || TutorialGuideLive();
            }
            else
                coach = TutorialGuideLive();
            AdConsent.PollSystem(Application.isFocused, mid, coach);
        }

        void PrepareSoftPrompt(bool coachOrModal)
        {
            bool onHome = _splash && _home == HomeFace.Splash && !_settingsOpen;
            _homePrompt = AdConsent.LayoutHome(
                PhoneArea.W, PhoneArea.H, PhoneArea.Safe,
                onHome, coachOrModal || !onHome, LevelData.NextPlay);
        }

        void DrawSoftPrompt(float s)
        {
            var card = _homePrompt;
            if (card.Kind == AdConsent.Sheet.None)
            {
                _consentShownAt = -1f;
                _consentYesArmed = false;
                _consentNoArmed = false;
                AudioGuard.ReleaseReason("sheet");
                return;
            }
            if (_consentShownAt < 0f) _consentShownAt = GateNow;
            AudioGuard.Hold("sheet");
            if (Texture2D.whiteTexture == null) return;
            if (s < 0.5f) s = 0.5f;
            var sheet = card.Kind == AdConsent.Sheet.Att ? ModalBlock.Id.Att : ModalBlock.Id.Consent;
            ModalBlock.Paint(sheet, new Color(0.05f, 0.04f, 0.03f, 0.28f));
            DrawWoodPanel(card.Card, s);

            string body = card.Kind == AdConsent.Sheet.Att ? AdConsent.AttBody : AdConsent.GdprBody;
            var st = GuiPool.Label(GuiSlot.PromptBody);
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = true;
            st.fontSize = FitFontWrapped(
                st, body, card.Body.width * 0.92f, card.Body.height * 0.92f,
                15, Mathf.Max(18, Mathf.RoundToInt(22f * s)));
            StampOutlined(card.Body, body, st, new Color(1f, 0.97f, 0.90f, 1f), 0, Mathf.Max(2, Mathf.RoundToInt(st.fontSize * 0.14f)));

            string yes = card.Kind == AdConsent.Sheet.Att ? AdConsent.ContinueLabel : AdConsent.AllowLabel;
            bool consentSettled = SettingsPanelSettled(GateNow - _consentShownAt);
            var cev = Event.current;
            bool cDown = cev != null && cev.type == EventType.MouseDown && cev.button == 0;
            bool cUp = cev != null && cev.type == EventType.MouseUp && cev.button == 0;
            var cat = cev != null ? PlayPointer.Gui(cev) : default;
            if (cDown && consentSettled && card.Accept.Contains(cat)) _consentYesArmed = true;
            if (cDown && consentSettled && card.Decline.Contains(cat)) _consentNoArmed = true;
            bool yesFlip = cUp && ToggleMayFlip(consentSettled, _consentYesArmed, card.Accept.Contains(cat));
            bool noFlip = cUp && ToggleMayFlip(consentSettled, _consentNoArmed, card.Decline.Contains(cat));
            if (cUp) { _consentYesArmed = false; _consentNoArmed = false; }
            DrawSheetButton(card.Accept, yes, true, s);
            DrawSheetButton(card.Decline, AdConsent.NotNowLabel, false, s);
            if (yesFlip)
            {
                if (card.Kind == AdConsent.Sheet.Att) AdConsent.ContinueAtt();
                else AdConsent.AcceptGdpr();
                Sfx.CardTap();
                return;
            }
            if (noFlip)
            {
                if (card.Kind == AdConsent.Sheet.Att) AdConsent.NotNow(LevelData.NextPlay);
                else AdConsent.DeclineGdpr();
                Sfx.CardTap();
            }
            float sw = PhoneArea.W > 2f ? PhoneArea.W : 2f;
            float sh = PhoneArea.H > 2f ? PhoneArea.H : 2f;
            ModalBlock.SwallowRest(ModalBlock.Raise(sheet, sw, sh));
        }

        bool DrawSheetButton(Rect rect, string label, bool gold, float s)
        {
            bool fire = HitPad(rect, out bool held);
            var face = DrawPopupButton(rect, held, gold ? PopupTint.Gold : PopupTint.Wood);
            var st = GuiPool.Label(GuiSlot.PromptButton);
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = false;
            st.fontSize = FitFont(st, label, face.width * 0.9f, face.height * 0.62f, 13, Mathf.Max(16, Mathf.RoundToInt(20f * s)));
            StampOutlined(face, label, st, new Color(1f, 0.98f, 0.92f, 1f), 0, Mathf.Max(2, Mathf.RoundToInt(st.fontSize * 0.16f)));
            return fire;
        }
    }
}
