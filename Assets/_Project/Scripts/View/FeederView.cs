using System.Collections;
using UnityEngine;

namespace FlockFive
{
    public sealed class FeederView : MonoBehaviour
    {
        public const float Scale = 0.66f;
        // Painted pixels of feeder_*.png (1024 sheet, pivot at the center, 180 PPU).
        // SpriteRenderer.bounds is the whole sheet, about 3.75 across, which includes
        // the empty margin outside the glass and the wooden disk.
        public const float OpaqueX0 = 184f;
        public const float OpaqueX1 = 846f;
        public const float OpaqueYTop = 0f;
        public const float OpaqueYBot = 912f;
        public const float OpaqueSheet = 1024f;
        public const float OpaquePpu = 180f;

        public static Rect OpaqueRect(Vector2 pivot)
        {
            float left = (OpaqueSheet * 0.5f - OpaqueX0) / OpaquePpu * Scale;
            float right = (OpaqueX1 - OpaqueSheet * 0.5f) / OpaquePpu * Scale;
            float up = (OpaqueSheet * 0.5f - OpaqueYTop) / OpaquePpu * Scale;
            float down = (OpaqueYBot - OpaqueSheet * 0.5f) / OpaquePpu * Scale;
            return Rect.MinMaxRect(pivot.x - left, pivot.y - down, pivot.x + right, pivot.y + up);
        }
        // Draw orders. The ostrich head sits between the two: in front of the other feeders,
        // behind the one it peeks out from (b115), so its neck never reads as threaded through
        // the brass base ring. Birds (12) stay above both.
        public const int BaseOrder = 8;
        public const int FrontOrder = 11;
        public int Slot;
        public SpriteRenderer Art;
        Vector3 _planted;
        Transform _cord;
        SpriteRenderer _cordSr;
        static readonly Color CordCol = new Color(0.20f, 0.13f, 0.08f, 1f);
        bool _held;
        bool _scoring;
        bool _departing;
        bool _arriving;
        BirdColor? _color;
        float _scoreAmp;
        float _gust;
        float _spin;
        SpriteRenderer[] _glint;
        static Sprite _rimSprite;
        SpriteRenderer _rim;
        float _wakeTime = -1f;

        public static Color RingColor(BirdColor color)
        {
            switch (color)
            {
                case BirdColor.Gold: return new Color32(255, 218, 64, 255);
                case BirdColor.Peach: return new Color32(255, 140, 72, 255);
                case BirdColor.Ruby: return new Color32(211, 45, 64, 255);
                case BirdColor.Teal: return new Color32(38, 202, 180, 255);
                default: return new Color32(166, 104, 221, 255);
            }
        }

        // A beveled enamel rim on the wooden tray. The back arc disappears
        // behind the neck of the jar. One shared mask at 1/4 sheet resolution.
        static Sprite TrayRim()
        {
            if (_rimSprite != null) return _rimSprite;
            const int w = 120, h = 40;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / 52f;
                float dy = (y + 0.5f - h / 2f) / 12f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Abs(d - 1f) * 12f / Mathf.Max(0.32f, Mathf.Abs(dy));
                float alpha = Mathf.Clamp01(4.5f - edge);
                if (dy > 0f) alpha *= Mathf.Clamp01((Mathf.Abs(dx) - 0.40f) * 18f);
                float light = Mathf.Lerp(0.46f, 1f, Mathf.Clamp01(3.6f - edge));
                light *= 1f - 0.22f * dx * dx;
                pixels[y * w + x] = new Color(light, light, light, alpha * 0.95f);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _rimSprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f,
                OpaquePpu / 4f, 0, SpriteMeshType.FullRect);
            return _rimSprite;
        }

        void ShowRing(bool on, float alpha = 1f)
        {
            if (!on || !_color.HasValue)
            {
                if (_rim != null) _rim.enabled = false;
                _wakeTime = -1f;
                return;
            }
            if (_rim == null)
            {
                var go = new GameObject("FeederRing") { layer = gameObject.layer };
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, -244f / OpaquePpu, -0.02f);
                _rim = go.AddComponent<SpriteRenderer>();
                _rim.sprite = TrayRim();
                _rim.sortingLayerID = Art.sortingLayerID;
                SetFront(Art.sortingOrder == FrontOrder);
            }
            _rim.enabled = true;
            var ink = RingColor(_color.Value);
            float pulse = _wakeTime < 0f ? 0f : Mathf.Sin(Mathf.PI * _wakeTime / WakeSeconds);
            ink = Color.Lerp(ink, Color.white, pulse * 0.26f);
            ink.a = alpha;
            _rim.color = ink;
            _rim.transform.localScale = new Vector3(1f + pulse * 0.32f, 1f + pulse * 0.65f, 1f);
        }

        const float WakeSeconds = 0.50f;
        public void PulseMatch(BirdColor color)
        {
            if (_color == color && _rim != null && _rim.enabled && !_departing)
                _wakeTime = 0f;
        }

        // The one writer for this feeder's draw order (ring, glass and tray move together).
        public void SetFront(bool front)
        {
            if (Art == null) return;
            FlockSort.Apply(Art, front ? FrontOrder : BaseOrder);
            // In front the slight Z offset keeps the rim over the glass but below birds.
            FlockSort.Apply(_rim, front ? FrontOrder : BaseOrder + 1);
        }

        public bool InTransit => _departing || _arriving;
        public bool BusyForFlock => InTransit || _scoring;

        void Awake() => _planted = transform.position;
        public void PlantHere() => _planted = transform.position; // edit-mode clips/tests

        static Sprite _px;
        // Hanging cord from the art's hook up past the real screen top, so the feeder never floats.
        void Start() => FitCord();

        // Safe-area top can arrive a frame late, and it changes with rotation.
        public void Seat(float y)
        {
            if (Mathf.Abs(_planted.y - y) < 0.01f && _cord != null) return;
            _planted = new Vector3(_planted.x, y, _planted.z);
            if (!_held && !_scoring && !_departing)
                transform.position = _planted;
            FitCord();
        }

        void FitCord()
        {
            if (Art == null || Art.sprite == null) return;
            if (_px == null)
            {
                var t = new Texture2D(1, 1) { filterMode = FilterMode.Bilinear };
                t.SetPixel(0, 0, Color.white); t.Apply();
                _px = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0f), 1f);
            }
            float hookY = Art.sprite.bounds.max.y - 0.06f;            // local units, sprite space
            float worldTop = WorldBuilder.ScreenTop() + 1.5f;         // past the bezel, island included
            float len = (worldTop - _planted.y) / Scale - hookY;
            if (len <= 0.05f) len = 0.05f;
            if (_cord == null)
            {
                var go = new GameObject("Cord");
                go.transform.SetParent(transform, false);
                _cord = go.transform;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _px;
                sr.color = CordCol;
                sr.sortingOrder = BaseOrder - 1;
                _cordSr = sr;
                // b110: the cord is part of the feeder. It shows and hides with the art.
                sr.enabled = Art.enabled;
                go.layer = gameObject.layer;
            }
            _cord.localPosition = new Vector3(0f, hookY, 0.01f);
            _cord.localScale = new Vector3(0.05f / Scale, len, 1f);
        }

        // Children follow the art through the entire arrival and retirement.
        void ShowTrim(bool on, float a = 1f)
        {
            ShowRing(on, a);
            if (_cordSr == null) return;
            _cordSr.enabled = on;
            var c = CordCol;
            c.a = a;
            _cordSr.color = c;
        }

        public void Show(BirdColor? color, bool glide = true)
        {
            if (Art == null) return;
            if (color == null)
            {
                if (_departing) return;
                _color = null;
                _arriving = false;
                Art.enabled = false;
                ShowTrim(false);
                ClearGlints();
                return;
            }
            if (_departing) return;
            bool same = _color == color && Art.enabled && !_arriving;
            if (_color != color) _wakeTime = -1f;
            _color = color;
            Art.sprite = SpriteCatalog.Feeder(color.Value);
            FitCord();
            if (same) return;
            if (_held && !_arriving)
            {
                Art.enabled = true;
                Art.color = Color.white;
                ShowTrim(true);
                return;
            }
            if (!glide || _scoring)
            {
                _arriving = false;
                Art.enabled = true;
                Art.color = Color.white;
                ShowTrim(true);
                if (!_held && !_departing)
                {
                    transform.position = _planted;
                    transform.localRotation = Quaternion.identity;
                    transform.localScale = Vector3.one * Scale;
                }
                return;
            }
            StopCoroutine(nameof(Arrive));
            StartCoroutine(Arrive());
        }

        public Vector3 Mouth => transform.position + new Vector3(0f, -1.08f, 0f);

        // Stable aim point so a score arc does not chase sway.
        public Vector3 RestMouth => _planted + new Vector3(0f, -1.08f, 0f);

        public void Hold() => _held = true;

        public void BeginScore()
        {
            if (_departing) return;
            if (!_scoring) _baseLive = false;
            _scoring = true;
            _held = true;
        }

        // One shared impulse. Overlapping arrivals refresh it instead of stacking coroutines.
        public void ScoreTick()
        {
            if (_departing) return;
            _scoring = true;
            _held = true;
            _scoreAmp = 1f;
        }

        public void Poke()
        {
            if (Art == null || !Art.enabled) return;
            if (_held) return;
            StopAllCoroutines();
            StartCoroutine(PokeCo());
        }

        IEnumerator PokeCo()
        {
            _held = true;
            Sfx.FeederRattle();
            var basePos = _planted;
            float t = 0f;
            const float dur = 0.42f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float kick = (1f - u) * (1f - u);
                float wobble = Mathf.Sin(u * Mathf.PI * 7f) * 14f * kick;
                float bob = Mathf.Sin(u * Mathf.PI * 5f) * 0.12f * kick;
                transform.localRotation = Quaternion.Euler(0f, 0f, wobble);
                transform.position = basePos + new Vector3(Mathf.Sin(u * Mathf.PI * 6f) * 0.08f * kick, bob, 0f);
                transform.localScale = Vector3.one * (Scale * (1f + 0.14f * Mathf.Sin(u * Mathf.PI) * kick));
                yield return null;
            }
            transform.position = _planted;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Scale;
            _held = false;
        }

        // FeederArrivalFx impulses, ticked in LateUpdate on scaled time. A new call restarts
        // the same impulse (overlapping arrivals refresh, never stack).
        float _squashT = -1f, _popT = -1f;
        Vector3 _baseScale; Quaternion _baseRot = Quaternion.identity; bool _baseLive;
        public void Squash()
        {
            if (_departing) return;
            _scoring = true; _held = true;
            _squashT = 0f;
        }

        public void SetPop()
        {
            if (_departing) return;
            _scoring = true; _held = true;
            _popT = 0f;
            BurstGlints();
        }

        public bool SetPopLive => _popT >= 0f;

        // Squash (1.12, 0.88) -> overshoot (0.96, 1.08) -> settle, over BirdSec.
        public static Vector2 SquashScale(float u)
        {
            if (u <= 0f || u >= 1f) return Vector2.one;
            float d = FeederArrivalFx.BirdPeak - 1f;
            if (u < 0.4f) { float e = Mathf.SmoothStep(0f, 1f, u / 0.4f); return new Vector2(1f + d * e, 1f - d * e); }
            if (u < 0.75f)
            {
                float e = Mathf.SmoothStep(0f, 1f, (u - 0.4f) / 0.35f);
                return new Vector2(Mathf.Lerp(1f + d, 0.96f, e), Mathf.Lerp(1f - d, 1.08f, e));
            }
            float k = Mathf.SmoothStep(0f, 1f, (u - 0.75f) / 0.25f);
            return new Vector2(Mathf.Lerp(0.96f, 1f, k), Mathf.Lerp(1.08f, 1f, k));
        }

        // Fast rise to SetPeak by 35%, eased settle to 1 by the end.
        public static float SetPopScale(float u)
        {
            if (u <= 0f || u >= 1f) return 1f;
            float d = FeederArrivalFx.SetPeak - 1f;
            if (u < 0.35f) return 1f + d * Mathf.Sin(u / 0.35f * Mathf.PI * 0.5f);
            float k = (u - 0.35f) / 0.65f;
            return 1f + d * (1f - Mathf.SmoothStep(0f, 1f, k));
        }

        public IEnumerator PullAway()
        {
            _wakeTime = -1f;
            _departing = true;
            _arriving = false;
            _scoring = false;
            _scoreAmp = 0f;
            _squashT = _popT = -1f;
            _baseLive = false;
            if (Art != null) Art.color = Color.white;
            _held = true;
            StopCoroutine(nameof(Arrive));
            Sfx.FeederLeave();
            float t = 0f;
            const float dur = 0.82f;
            var start = transform.position;
            var rot0 = transform.localRotation;
            while (t < dur)
            {
                if (GamePause.Paused)
                {
                    yield return null;
                    continue;
                }
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float swing = u < 0.42f ? Mathf.Sin((u / 0.42f) * Mathf.PI * 2.2f) * (1f - u / 0.42f) : 0f;
                float lift = u < 0.38f ? 0f : Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.62f);
                lift = lift * lift * (3f - 2f * lift);
                float burst = Mathf.Sin(Mathf.Clamp01(u / 0.38f) * Mathf.PI);
                transform.position = start + new Vector3(swing * 0.16f, lift * 3.4f, 0f);
                transform.localRotation = rot0 * Quaternion.Euler(0f, 0f, swing * 22f);
                transform.localScale = Vector3.one * (Scale * (1f + burst * 0.16f + lift * 0.08f));
                if (Art != null)
                {
                    var glow = Color.Lerp(Color.white, new Color(1f, 0.92f, 0.55f), burst * 0.85f);
                    glow.a = 1f - lift;
                    Art.color = glow;
                    ShowTrim(true, glow.a);
                }
                yield return null;
            }
            if (Art != null) Art.enabled = false;
            ShowTrim(false);
            transform.position = _planted;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Scale;
            if (Art != null) Art.color = Color.white;
            ClearGlints();
            _held = false;
            _departing = false;
        }

        IEnumerator Arrive()
        {
            _arriving = true;
            _held = true;
            if (Art != null)
            {
                Art.enabled = true;
                Art.color = Color.white;
                ShowTrim(true);
            }
            var home = _planted;
            var from = home + new Vector3(0f, 3.1f, 0f);
            transform.position = from;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * (Scale * 0.92f);
            Sfx.FeederArrive();
            BurstGlints();
            float t = 0f;
            // 15% shorter than the old 0.88s drop.
            const float dur = 0.748f;
            while (t < dur)
            {
                if (GamePause.Paused)
                {
                    yield return null;
                    continue;
                }
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float e = 1f - u;
                float drop = 1f - e * e * e;
                float bounce = Mathf.Sin(u * Mathf.PI) * e * 0.22f;
                float sway = Mathf.Sin(u * Mathf.PI * 2.4f) * e * 0.10f;
                transform.position = Vector3.Lerp(from, home, drop) + new Vector3(sway, bounce, 0f);
                transform.localRotation = Quaternion.Euler(0f, 0f, sway * 90f);
                transform.localScale = Vector3.one * (Scale * (0.94f + 0.10f * Mathf.Sin(u * Mathf.PI)));
                TickGlints(1f - u);
                yield return null;
            }
            transform.position = _planted;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Scale;
            if (Art != null) Art.color = Color.white;
            ClearGlints();
            _held = false;
            _arriving = false;
        }

        void BurstGlints()
        {
            var spr = SpriteCatalog.Sparkle;
            if (spr == null || Art == null) return;
            if (_glint == null) _glint = new SpriteRenderer[4];
            for (int i = 0; i < _glint.Length; i++)
            {
                if (_glint[i] == null)
                {
                    var go = WorldBuilder.Sprite("FeederGlint" + i, spr, transform.position, 0.2f, 20, transform);
                    _glint[i] = go.GetComponent<SpriteRenderer>();
                }
                float ang = i * (Mathf.PI * 0.5f) + 0.4f;
                _glint[i].transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.35f, 0.4f + Mathf.Sin(ang) * 0.2f, 0f);
                _glint[i].transform.localScale = Vector3.one * 0.22f;
                _glint[i].color = new Color(1f, 0.94f, 0.62f, 0.9f);
                _glint[i].enabled = true;
            }
        }

        void TickGlints(float a)
        {
            if (_glint == null) return;
            for (int i = 0; i < _glint.Length; i++)
            {
                if (_glint[i] == null || !_glint[i].enabled) continue;
                var c = _glint[i].color;
                c.a = 0.85f * Mathf.Clamp01(a);
                _glint[i].color = c;
                _glint[i].transform.localScale = Vector3.one * (0.18f + 0.1f * a);
            }
        }

        // Set-pop glints fly out around the jar instead of stacking on it.
        void SpreadGlints(float u)
        {
            if (_glint == null) return;
            float e = 1f - (1f - u) * (1f - u);
            for (int i = 0; i < _glint.Length; i++)
            {
                if (_glint[i] == null || !_glint[i].enabled) continue;
                float ang = (i * 90f + 45f + u * 50f) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(0.9f, 1.9f, e);
                _glint[i].transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.6f + Mathf.Sin(ang) * r * 0.8f, 0f);
                _glint[i].transform.localScale = Vector3.one * (0.30f * (1f - u * 0.6f));
            }
        }

        void ClearGlints()
        {
            if (_glint == null) return;
            for (int i = 0; i < _glint.Length; i++)
                if (_glint[i] != null) _glint[i].enabled = false;
        }

        public void SnapHome()
        {
            _wakeTime = -1f;
            StopAllCoroutines();
            _held = false;
            _scoring = false;
            _departing = false;
            _arriving = false;
            _scoreAmp = 0f;
            _squashT = _popT = -1f;
            _baseLive = false;
            ClearGlints();
            transform.position = _planted;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Scale;
            if (Art != null)
            {
                Art.color = Color.white;
                ShowTrim(Art.enabled);
            }
        }

        void LateUpdate()
        {
            SyncMark();
            Step(Time.deltaTime, Time.time);
        }

        // b120 R2: the feeder wears its color's ColorMark (same shape as its birds' chest mark),
        // centered on the feeder art, so a gray feeder still names its flock.
        SpriteRenderer _mark;
        public SpriteRenderer Mark => _mark;
        public void SyncMark()
        {
            bool on = Art != null && Art.enabled && Art.sprite != null && _color != null;
            if (!on)
            {
                if (_mark != null && _mark.enabled) _mark.enabled = false;
                return;
            }
            var spr = ColorMark.SpriteFor(_color.Value);
            if (_mark == null)
            {
                var go = WorldBuilder.Sprite("ColorMark", spr, Art.transform.position, 1f, Art.sortingOrder + 1, Art.transform);
                go.transform.localRotation = Quaternion.identity;
                _mark = go.GetComponent<SpriteRenderer>();
            }
            if (_mark.sprite != spr) _mark.sprite = spr;
            var b = Art.sprite.bounds;
            _mark.transform.localPosition = new Vector3(b.center.x, b.center.y, 0f);
            _mark.transform.localScale = Vector3.one * ColorMark.Size(b.size, ColorMark.FeederShare);
            FlockSort.Apply(_mark, Art.sortingOrder + 1);
            var c = _mark.color; float a = Art.color.a;
            if (!Mathf.Approximately(c.a, a)) { c.a = a; _mark.color = c; }
            if (!_mark.enabled) _mark.enabled = true;
        }

        // One frame of feeder motion (LateUpdate; tests and clips drive it directly).
        public void Step(float dt, float now)
        {
            if (_departing) return;
            if (_wakeTime >= 0f)
            {
                _wakeTime += dt;
                if (_wakeTime >= WakeSeconds) _wakeTime = -1f;
                ShowRing(Art != null && Art.enabled);
            }
            if (_scoring)
            {
                _scoreAmp = Mathf.MoveTowards(_scoreAmp, 0f, dt / 0.16f);
                float a = _scoreAmp;
                float wob = Mathf.Sin(now * 32f) * 7f * a;
                float hop = Mathf.Sin(now * 21f) * 0.05f * a;
                float sway = Mathf.Sin(now * 26f) * 0.035f * a;
                var pose = _planted + new Vector3(sway, hop, 0f);
                var rot = Quaternion.Euler(0f, 0f, wob);
                var scale = Vector3.one * (Scale * (1f + 0.07f * a));
                float k = 1f - Mathf.Exp(-16f * dt);
                transform.position = Vector3.Lerp(transform.position, pose, k);
                // Smooth the base pose in fields so the impulses below never feed back into it.
                if (!_baseLive) { _baseScale = transform.localScale; _baseRot = transform.localRotation; _baseLive = true; }
                _baseRot = Quaternion.Slerp(_baseRot, rot, k);
                _baseScale = Vector3.Lerp(_baseScale, scale, k);
                transform.localRotation = _baseRot;
                transform.localScale = _baseScale;
                // Arrival impulses ride on top (exact, unsmoothed so the squash reads crisp).
                var mul = Vector2.one;
                if (_squashT >= 0f)
                {
                    _squashT += dt;
                    float su = _squashT / FeederArrivalFx.BirdSec;
                    mul = Vector2.Scale(mul, SquashScale(su));
                    if (su >= 1f) _squashT = -1f;
                }
                if (_popT >= 0f)
                {
                    _popT += dt;
                    float pu = _popT / FeederArrivalFx.SetSec;
                    float ps = SetPopScale(pu);
                    mul *= ps;
                    float fall = Mathf.Clamp01(1f - pu);
                    transform.localRotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(pu * Mathf.PI * 2f) * 10f * fall);
                    if (Art != null) Art.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.62f), Mathf.Sin(Mathf.Clamp01(pu) * Mathf.PI) * 0.55f);
                    TickGlints(fall);
                    SpreadGlints(Mathf.Clamp01(pu));
                    if (pu >= 1f) { _popT = -1f; ClearGlints(); if (Art != null) Art.color = Color.white; }
                }
                if (mul != Vector2.one)
                    transform.localScale = new Vector3(transform.localScale.x * mul.x, transform.localScale.y * mul.y, transform.localScale.z);
                return;
            }
            if (_held) return;
            if (Art == null || !Art.enabled)
            {
                transform.position = _planted;
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one * Scale;
                return;
            }
            float t = now;
            float phase = Slot * 2.15f + 0.35f;
            float lazy = Slot == 0 ? 0.38f : 0.52f;
            float pendulum = Mathf.Sin(t * lazy + phase);
            float wiggle = Mathf.Sin(t * 1.55f + phase * 1.8f);
            float bob = Mathf.Sin(t * 0.82f + phase * 0.6f);
            float figure = Mathf.Sin(t * 0.64f + phase * 0.5f);
            _gust = Mathf.MoveTowards(_gust, 0f, dt * 1.4f);
            if (_gust <= 0.02f && Mathf.Sin(t * 0.21f + phase * 2.4f) > 0.92f)
                _gust = Random.Range(0.55f, 1f);
            float kick = _gust * Mathf.Sin(t * 3.1f + phase);
            float ang = pendulum * 5.4f + wiggle * 2.2f + kick * 6.5f;
            _spin = Mathf.Lerp(_spin, ang, FramePace.Follow(0.12f, dt));
            transform.localRotation = Quaternion.Euler(0f, 0f, _spin);
            transform.position = _planted + new Vector3(
                pendulum * 0.055f + figure * 0.03f,
                bob * 0.045f + Mathf.Abs(pendulum) * 0.012f,
                0f);
            float breathe = 1f + 0.035f * bob + 0.02f * _gust;
            transform.localScale = Vector3.one * (Scale * breathe);
        }
    }
}
