using System.Collections;
using UnityEngine;

namespace FlockFive
{
    public sealed class BranchView : MonoBehaviour
    {
        public int Index;
        public bool FromRight;
        public bool IsGift;
        public SpriteRenderer Wood;
        public Transform Sign;
        public readonly Transform[] Seats = new Transform[BranchState.Cap];
        public readonly SpriteRenderer[] Birds = new SpriteRenderer[BranchState.Cap];
        public static readonly Vector3 BirdScale = new Vector3(0.42f, 0.42f, 1f);
        public Vector3 Planted => _planted;

        public void Fit(Vector3 planted, Vector3 scale)
        {
            _planted = planted;
            transform.localScale = scale;
            if (!_breaking) ApplyIdle();
        }
        // Seat is the wood; this lifts the sprite so gripping toes sit on the limb.
        public const float RestLift = 0.41f;

        // Every rest bird sprite's lowest toe row is baked to WorldBuilder.SeatToeRowPx (831 of
        // the 1024 canvas), so all birds share one seat height with no per-bird offset.
        int _count;
        Vector3 _planted;
        Vector3 _woodScale = new Vector3(0.64f, 0.50f, 1f);
        Vector3 _woodPos;
        bool _woodRemembered;
        float _shake;
        float _land;
        bool _breaking;
        GameObject _fly;
        int _act;
        bool _sleeping;
        float _nextSnooze;
        BeeSwarm _swarm;
        LeafCover _leaves;
        SpriteRenderer _calm;
        readonly Transform[] _zz = new Transform[3];
        readonly SpriteRenderer[] _zzSr = new SpriteRenderer[3];

        // Restart flies bees and leaves with the flock. Their LateUpdate stays pinned until Settle.
        public void HoldDecor(bool on)
        {
            if (_swarm != null) _swarm.HoldMotion(on);
            if (_leaves != null) _leaves.HoldMotion(on);
        }

        public void AppendBees(System.Collections.Generic.List<SpriteRenderer> into)
        {
            if (_swarm != null) _swarm.AppendLive(into);
        }

        public void AppendLeaves(System.Collections.Generic.List<SpriteRenderer> into)
        {
            if (_leaves != null) _leaves.AppendLive(into);
        }

        public bool LeavesOn => _leaves != null && _leaves.Locked;

        public void Shake() => _shake = 0.22f;

        // Soft bow when a redistributed bird lands. Not the deny buzz.
        public void LandSway() => _land = 0.28f;

        public void FlutterTip()
        {
            int run = ReadyRun();
            if (run <= 0) return;
            for (int i = _count - run; i < _count; i++)
            {
                if (Birds[i] == null || !Birds[i].enabled) continue;
                var idle = Birds[i].GetComponent<BirdIdle>();
                if (idle == null || idle.Shrouded || idle.Sleeping) continue;
                idle.Flutter(0.7f);
            }
        }

        public Vector3 SeatWorld(int seat)
        {
            return Seats[seat] != null ? Seats[seat].position : transform.position;
        }

        public float NearestPadSqr(Vector2 world)
        {
            float best = ((Vector2)transform.position - world).sqrMagnitude;
            for (int s = 0; s < Seats.Length; s++)
            {
                if (Seats[s] == null) continue;
                float d = ((Vector2)Seats[s].position - world).sqrMagnitude;
                if (d < best) best = d;
            }
            if (Sign != null && Sign.gameObject.activeInHierarchy)
            {
                float d = ((Vector2)Sign.position - world).sqrMagnitude;
                if (d < best) best = d;
            }
            return best;
        }

        public void Sync(BranchState state, bool sleeping = false)
        {
            if (state.Broken)
            {
                if (_swarm != null) _swarm.Cover(false, Seats, -1, 0);
                if (_leaves != null) _leaves.Cover(false, Seats, 0);
                // Collect/hop reparents seat birds to the garden root. Reclaim and
                // hide them here so a leftover same-color sprite cannot flash at
                // feeder/world coords (looks like an off-screen stray bird).
                for (int i = 0; i < BranchState.Cap; i++)
                {
                    var bird = Birds[i];
                    if (bird == null) continue;
                    var rest = Seats[i] != null
                        ? Seats[i].localPosition + new Vector3(0f, RestLift, 0f)
                        : Vector3.zero;
                    bird.transform.SetParent(transform, false);
                    bird.transform.localPosition = rest;
                    bird.transform.localRotation = Quaternion.identity;
                    bird.transform.localScale = BirdScale;
                    bird.gameObject.SetActive(false);
                    bird.enabled = false;
                    var idle = bird.GetComponent<BirdIdle>();
                    if (idle != null)
                    {
                        idle.Frozen = false;
                        idle.Flapping = false;
                        idle.Lift = 0f;
                        idle.Sleeping = false;
                        idle.Shrouded = false;
                        idle.RestLocal = rest;
                    }
                }
                gameObject.SetActive(false);
                ShowZzz(false);
                return;
            }
            gameObject.SetActive(true);
            _count = state.Count;
            if (sleeping && !_sleeping)
            {
                _nextSnooze = Time.time + Random.Range(0.25f, 0.9f);
                Sfx.Lullaby();
            }
            _sleeping = sleeping;
            int lastHid = -1;
            bool tipLocked = state.TipLocked;
            for (int i = 0; i < BranchState.Cap; i++)
            {
                var bird = Birds[i];
                if (bird == null) continue;
                var leftoverBee = bird.GetComponent<BeeSwarm>();
                if (leftoverBee != null) Destroy(leftoverBee);
                var leftoverLeaf = bird.GetComponent<LeafCover>();
                if (leftoverLeaf != null) Destroy(leftoverLeaf);
                bool show = i < state.Count;
                bool hid = show && state.IsShrouded(i);
                // Inner bees stay visible under a leaf lock. Tip shroud is the leaf.
                if (hid && i < state.Count - 1) lastHid = i;
                else if (hid && !tipLocked) lastHid = i;
                bird.gameObject.SetActive(show);
                bird.enabled = show;
                bird.sortingOrder = hid ? FlockSort.Shroud : FlockSort.Perch;
                bird.transform.SetParent(transform, false);
                var rest = Seats[i].localPosition + new Vector3(0f, RestLift, 0f);
                // SetParent(..., false) keeps local coords — snap to the seat so a
                // bird that flew under the garden root cannot reappear off-screen.
                bird.transform.localPosition = rest;
                bird.transform.localRotation = Quaternion.identity;
                bird.transform.localScale = BirdScale;
                var idle = bird.GetComponent<BirdIdle>();
                if (idle == null) idle = bird.gameObject.AddComponent<BirdIdle>();
                idle.RestScale = BirdScale;
                idle.FaceLeft = FromRight;
                idle.Frozen = false;
                idle.Flapping = false;
                idle.Sleeping = sleeping && show;
                bird.flipX = FromRight;
                if (show)
                {
                    bird.transform.localPosition = rest;
                    idle.Bind(state.Birds[i], rest);
                    idle.Sleeping = sleeping;
                    idle.Shrouded = hid;
                    bird.sprite = SpriteCatalog.Bird(state.Birds[i].Color);
                    FlockSort.Apply(bird, hid ? FlockSort.Shroud : FlockSort.Perch);
                    bird.color = BirdIdle.BodyTint(hid);
                }
                else
                {
                    idle.Lift = 0f;
                    idle.Sleeping = false;
                    idle.Shrouded = false;
                    idle.RestLocal = rest;
                    bird.color = Color.white;
                }
            }
            if (_swarm == null) _swarm = gameObject.GetComponent<BeeSwarm>();
            if (_swarm == null) _swarm = gameObject.AddComponent<BeeSwarm>();
            _swarm.TrunkDir = FromRight ? 1f : -1f;
            if (_leaves == null) _leaves = gameObject.GetComponent<LeafCover>();
            if (_leaves == null) _leaves = gameObject.AddComponent<LeafCover>();
            _leaves.TrunkDir = FromRight ? 1f : -1f;
            _leaves.Cover(tipLocked, Seats, state.Count);
            if (lastHid >= 0)
                _swarm.Cover(true, Seats, lastHid, state.Count);
            else
                _swarm.Cover(false, Seats, -1, state.Count);
            ShowZzz(sleeping);
            if (Wood != null && !sleeping) Wood.color = Color.white;
            else if (Wood != null && sleeping) Wood.color = new Color(0.78f, 0.74f, 0.92f);
        }


        public void ResetSelectionScale()
        {
            for (int i = 0; i < BranchState.Cap; i++)
            {
                if (Birds[i] == null) continue;
                var idle = Birds[i].GetComponent<BirdIdle>();
                if (idle == null || Mathf.Approximately(idle.SelectionScale, 1f)) continue;
                idle.SelectionScale = 1f;
                Birds[i].transform.localScale = idle.RestScale;
            }
        }

        // Shrink a selected bird only when its lifted body would still meet the
        // bird above it. Phone rows have a little clearance; the tighter iPad
        // pitch does not, even at rest.
        public void FitSelectionUnder(BranchView upper)
        {
            if (upper == null) return;
            for (int s = 0; s < BranchState.Cap; s++)
            {
                if (Birds[s] == null) continue;
                var settled = Birds[s].GetComponent<BirdIdle>();
                if (settled != null) settled.SettleShownLift();
            }
            for (int i = 0; i < BranchState.Cap; i++)
            {
                var bird = Birds[i];
                if (bird == null || !bird.enabled) continue;
                var idle = bird.GetComponent<BirdIdle>();
                if (idle == null) continue;
                SpriteRenderer match = null;
                float best = 0.35f;
                for (int j = 0; j < BranchState.Cap; j++)
                {
                    var other = upper.Birds[j];
                    if (other == null || !other.enabled) continue;
                    float dx = Mathf.Abs(other.transform.position.x - bird.transform.position.x);
                    if (dx < best) { best = dx; match = other; }
                }
                if (match == null) { continue; }
                var lifted = OpaqueBounds(bird);
                var above = OpaqueBounds(match);
                float limit = above.min.y - 0.012f;
                if (lifted.max.y < limit) continue;
                float pivot = bird.transform.position.y;
                float extent = lifted.max.y - pivot;
                float allowed = limit - pivot;
                if (extent <= 0.001f || allowed <= 0.001f) continue;
                float scale = Mathf.Clamp(allowed / extent, 0.55f, 1f);
                idle.SelectionScale = scale;
                var rest = idle.RestScale;
                bird.transform.localScale = new Vector3(rest.x * scale, rest.y * scale, rest.z);
            }
        }

        static Bounds OpaqueBounds(SpriteRenderer bird)
        {
            var sprite = bird.sprite;
            if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
                return bird.bounds;
            var rect = sprite.rect;
            int x0 = Mathf.RoundToInt(rect.x);
            int y0 = Mathf.RoundToInt(rect.y);
            int w = Mathf.RoundToInt(rect.width);
            int h = Mathf.RoundToInt(rect.height);
            var pixels = sprite.texture.GetPixels32();
            int tw = sprite.texture.width;
            int minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[(y0 + y) * tw + (x0 + x)].a <= 16) continue;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxY < minY) return bird.bounds;
            float ppu = sprite.pixelsPerUnit;
            float ly0 = (minY - sprite.pivot.y) / ppu;
            float ly1 = (maxY + 1 - sprite.pivot.y) / ppu;
            var tr = bird.transform;
            var a = tr.TransformPoint(new Vector3(0f, ly0, 0f));
            var b = tr.TransformPoint(new Vector3(0f, ly1, 0f));
            var bounds = new Bounds(a, Vector3.zero);
            bounds.Encapsulate(b);
            return bounds;
        }

        public void SetKeepInFront(bool on)
        {
            for (int i = 0; i < BranchState.Cap; i++)
            {
                if (Birds[i] == null) continue;
                var idle = Birds[i].GetComponent<BirdIdle>();
                if (idle == null) continue;
                idle.KeepInFront = on;
                if (on) FlockSort.Apply(Birds[i], FlockSort.Lift + 1);
                else if (idle.Lift <= 0.05f)
                    FlockSort.Apply(Birds[i], idle.Shrouded ? FlockSort.Shroud : FlockSort.Perch);
            }
        }

        public void SetReady(bool on)
        {
            if (_sleeping) on = false;
            if (!on) ResetSelectionScale();
            Highlight(on);
            int run = on ? ReadyRun() : 0;
            for (int i = 0; i < BranchState.Cap; i++)
            {
                if (Birds[i] == null) continue;
                var idle = Birds[i].GetComponent<BirdIdle>();
                if (idle == null) continue;
                if (idle.Sleeping || idle.Shrouded)
                {
                    idle.Lift = 0f;
                    idle.Flapping = false;
                    continue;
                }
                bool tip = on && i >= _count - run && i < _count;
                idle.Lift = tip ? 1.15f : 0f;
                idle.Flapping = tip;
                if (!tip) idle.SettleShownLift();
                // Lift draws the selection aura. Skip the extra feathers when rain and a scrap
                // are already filling the screen.
                if (tip && !RainScrap())
                    Wow.Shed(Birds[i].transform.position, idle.Color, transform.parent);
            }
        }

        static bool RainScrap()
        {
            if (GardenStorm.Wet < 0.2f) return false;
            var sp = SparrowView.Live;
            if (sp != null && sp.InScrap) return true;
            var hk = HawkView.Live;
            if (hk != null && hk.InScrap) return true;
            return false;
        }

        int ReadyRun()
        {
            if (_count <= 0) return 0;
            var idle = Birds[_count - 1] != null ? Birds[_count - 1].GetComponent<BirdIdle>() : null;
            if (idle == null || idle.Shrouded) return 0;
            var tip = idle.AsBird();
            int n = 1;
            for (int i = _count - 2; i >= 0; i--)
            {
                var o = Birds[i] != null ? Birds[i].GetComponent<BirdIdle>() : null;
                if (o == null || o.Shrouded || !o.AsBird().SameFlock(tip)) break;
                n++;
            }
            return n;
        }

        public void Highlight(bool on)
        {
            if (Wood == null) return;
            if (_sleeping) { Wood.color = new Color(0.78f, 0.74f, 0.92f); return; }
            Wood.color = on ? new Color(1f, 0.82f, 0.15f) : Color.white;
        }

        void Awake()
        {
            _planted = transform.position;
            RememberWood();
            EnsureZzz();
        }

        public void RememberWood()
        {
            if (_woodRemembered || Wood == null) return;
            _woodScale = Wood.transform.localScale;
            _woodPos = Wood.transform.localPosition;
            _woodRemembered = true;
        }

        public void RetakeWood()
        {
            _woodRemembered = false;
            RememberWood();
        }

        // Drop snap-off copies and extra colliders left by a break or a rebuild.
        public void ClearDebris()
        {
            HaltBreak();
            _breaking = false;
            RememberWood();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == null) continue;
                if (Wood != null && child == Wood.transform) continue;
                if (child.name.StartsWith("Wood"))
                    Destroy(child.gameObject);
            }
            var cols = GetComponents<BoxCollider2D>();
            for (int i = 1; i < cols.Length; i++)
                Destroy(cols[i]);
            transform.rotation = Quaternion.identity;
            if (Wood != null)
            {
                Wood.color = Color.white;
                Wood.transform.localScale = _woodScale;
                Wood.transform.localPosition = _woodPos;
                Wood.transform.localRotation = Quaternion.identity;
            }
        }

        void EnsureZzz()
        {
            if (_zz[0] != null) return;
            for (int i = 0; i < 3; i++)
            {
                var go = WorldBuilder.Sprite("Z" + i, SpriteCatalog.Zee, transform.position, 0.14f + 0.04f * i, 12, transform);
                go.transform.localPosition = new Vector3(FromRight ? 0.55f - 0.45f * i : -0.55f + 0.45f * i, 1.12f + 0.22f * i, 0f);
                _zz[i] = go.transform;
                _zzSr[i] = go.GetComponent<SpriteRenderer>();
                go.SetActive(false);
            }
        }

        void ShowZzz(bool on)
        {
            // Bubbles live on each bird now. The old tip-only trio stays off.
            EnsureZzz();
            for (int i = 0; i < 3; i++)
                if (_zz[i] != null) _zz[i].gameObject.SetActive(false);
            if (!on && _calm != null) _calm.enabled = false;
        }

        void LateUpdate()
        {
            if (GamePause.Paused)
            {
                if (!_breaking)
                {
                    transform.position = _planted;
                    transform.rotation = Quaternion.identity;
                }
                return;
            }
            if (_breaking) return;
            if (_shake > 0f)
            {
                _shake -= AdPause.UnscaledDelta;
                float u = Mathf.Clamp01(_shake / 0.22f);
                transform.position = _planted + new Vector3(Mathf.Sin(Time.time * 48f) * 0.08f * u, 0f, 0f);
                transform.rotation = Quaternion.identity;
            }
            else if (_land > 0f)
            {
                _land -= AdPause.UnscaledDelta;
                float u = Mathf.Clamp01(_land / 0.28f);
                float dip = Mathf.Sin(u * Mathf.PI) * 0.045f * u;
                float tilt = Mathf.Sin(u * Mathf.PI) * 1.6f * (FromRight ? -1f : 1f);
                transform.position = _planted + new Vector3(0f, -dip, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            }
            else ApplyIdle();

            if (!_sleeping)
            {
                if (_calm != null) _calm.enabled = false;
                return;
            }
            // Scaled time so an ad pause freezes the snore instead of dumping one on resume.
            if (Time.time >= _nextSnooze)
            {
                Sfx.Snooze();
                _nextSnooze = Time.time + Random.Range(1.35f, 2.7f);
            }
            PlaceCalmGlow();
        }

        // One wind path for every limb: play rows, open gifts, and locked
        // bonus wood+sign. The sign is a child, so it rides this pose.
        void ApplyIdle()
        {
            WindPose(_planted, Index, FromRight, Time.time, GardenStorm.Wet,
                transform.localScale.x, out var pos, out var rot);
            transform.position = pos;
            transform.rotation = rot;
        }

        static void WindPose(Vector3 planted, int index, bool fromRight, float t, float wet, float scaleX, out Vector3 pos, out Quaternion rot)
        {
            float wind = 1f + 1.15f * Mathf.Clamp01(wet);
            float phase = index * 0.37f;
            float sway = Mathf.Sin(t * 0.55f + phase);
            float bob = Mathf.Sin(t * 0.82f + phase * 0.6f);
            float wiggle = Mathf.Sin(t * 1.15f + phase * 1.4f);
            float ang = (sway * 0.70f + wiggle * 0.22f) * wind;
            var lift = new Vector3(0f, (bob * 0.016f + Mathf.Abs(sway) * 0.004f) * wind, 0f);
            float hingeX = (fromRight ? 1f : -1f) * WorldBuilder.WoodHalf * scaleX;
            var hinge = new Vector3(hingeX, 0f, 0f);
            rot = Quaternion.Euler(0f, 0f, ang);
            pos = planted + lift + hinge - rot * hinge;
        }

        void EnsureCalm()
        {
            if (_calm != null) return;
            var glow = SpriteCatalog.Glow;
            if (glow == null) return;
            var go = WorldBuilder.Sprite("RowCalm", glow, transform.position, 1f, 3, transform);
            _calm = go.GetComponent<SpriteRenderer>();
            _calm.enabled = false;
        }

        // Soft wash behind a finished row. One sprite, not a halo per bird.
        void PlaceCalmGlow()
        {
            if (_count <= 0 || Seats[0] == null)
            {
                if (_calm != null) _calm.enabled = false;
                return;
            }
            EnsureCalm();
            if (_calm == null) return;
            int last = _count - 1;
            if (Seats[last] == null) last = 0;
            float x0 = Seats[0].localPosition.x;
            float x1 = Seats[last].localPosition.x;
            float y = 0f;
            int n = 0;
            for (int i = 0; i < _count && i < Seats.Length; i++)
            {
                if (Seats[i] == null) continue;
                y += Seats[i].localPosition.y;
                n++;
            }
            if (n > 0) y /= n;
            float span = Mathf.Abs(x1 - x0) + 1.55f;
            float breathe = 0.82f + 0.18f * Mathf.Sin(Time.time * 1.35f);
            _calm.transform.localPosition = new Vector3((x0 + x1) * 0.5f, y + RestLift + 0.12f, 0f);
            _calm.transform.localScale = new Vector3(span * 0.42f, 0.72f * breathe, 1f);
            _calm.color = new Color(0.78f, 0.70f, 0.98f, 0.20f * breathe);
            _calm.sortingOrder = 3;
            _calm.enabled = true;
        }

        // Restart takes the flock. Stop a limb break so it cannot deactivate the
        // branch after the birds have already been sent off and the round restored.
        public bool Breaking => _breaking;

        public void HaltBreak()
        {
            _act++;
            DropFly();
        }

        void DropFly()
        {
            if (_fly == null) return;
            var go = _fly;
            _fly = null;
            Object.Destroy(go);
        }

        void OnDisable()
        {
            DropFly();
            DropFlames();
            if (!_breaking) return;
            _breaking = false;
            transform.rotation = Quaternion.identity;
            if (Wood != null && _woodRemembered)
            {
                Wood.color = Color.white;
                Wood.transform.localScale = _woodScale;
                Wood.transform.localPosition = _woodPos;
                Wood.transform.localRotation = Quaternion.identity;
            }
        }

        // b113 (Brandon): the burning phase was 0.58 s; it is now ScorchSeconds (1.5 s, about 2.6x) of charred wood with
        // live flames, during which the branch is already unusable (Burn() marks it Broken the moment it is struck).
        // Then the shared limb drop (BreakAway, 0.62 s). Total struck-to-gone: 0.58+0.62=1.2 s before, 1.5+0.62=2.12 s now.
        public const float ScorchSeconds = 1.5f;
        const int FlameN = 24; // v2: two overlapping rows (back row odd, front row even) for a dense wall
        SpriteRenderer[] _flames;

        // Char, a burn with animated flames, then the shared limb drop. Sync skips a breaking limb.
        public void BeginScorch(Transform fxRoot)
        {
            _breaking = true;
            if (Sign != null) Sign.gameObject.SetActive(false);
            if (Wood != null) Wood.color = new Color(0.18f, 0.12f, 0.09f, 1f);
            var root = fxRoot != null ? fxRoot : transform.parent;
            StrikeFx.Play(root, transform.position);
            Sfx.Crackle();
            BuildFlames();
            BuildFlameGlow();
            StartCoroutine(ScorchDrop());
        }

        void BuildFlames()
        {
            DropFlames();
            _flames = new SpriteRenderer[FlameN];
            for (int i = 0; i < FlameN; i++)
            {
                var go = WorldBuilder.Sprite("BurnFlame" + i, SpriteCatalog.FlameTongue, transform.position, 0.4f, 16 + (i & 1), transform);
                _flames[i] = go.GetComponent<SpriteRenderer>();
            }
        }

        // v2 (mockup A): warm glow pooled along the burning limb, under the tongues.
        SpriteRenderer _flameGlow;
        void BuildFlameGlow()
        {
            if (_flameGlow != null) Object.Destroy(_flameGlow.gameObject);
            var go = WorldBuilder.Sprite("BurnGlow", SpriteCatalog.Glow, transform.position, 1f, 15, transform);
            _flameGlow = go.GetComponent<SpriteRenderer>();
        }

        void DropFlames()
        {
            if (_flameGlow != null) { Object.Destroy(_flameGlow.gameObject); _flameGlow = null; }
            if (_flames == null) return;
            for (int i = 0; i < _flames.Length; i++)
                if (_flames[i] != null) Object.Destroy(_flames[i].gameObject);
            _flames = null;
        }

        // b119 (Brandon picked Flames A): flame tongues rooted on the wood replace the rising round glows. Each tongue
        // stands on the branch (pivot at its base), flickers in height and leans, taller toward the middle of the limb.
        public static Vector3 FlameTongueScale(int i, int n, float t)
        {
            float u = (i + 0.5f) / n;
            float mid = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.7f);
            float flick = 0.78f + 0.22f * Mathf.Sin(t * 13f + i * 1.9f) + 0.08f * Mathf.Sin(t * 29f + i * 0.7f);
            float grow = Mathf.Clamp01(t / 0.18f);
            float fade = Mathf.Clamp01((ScorchSeconds - t) / 0.25f);
            float h = (0.55f + 0.6f * mid) * flick * grow * fade;
            if ((i & 1) == 1) h *= 1.12f; // back row a little taller, peeking between the front tongues
            float w = 1.25f + 0.18f * Mathf.Sin(i * 2.3f);
            return new Vector3(w, h, 1f);
        }

        void AnimateFlames(float t)
        {
            if (_flames == null) return;
            float x0 = -0.9f, x1 = 0.9f, y = 0f;
            if (Wood != null)
            {
                var b = Wood.bounds;
                var lo = transform.InverseTransformPoint(new Vector3(b.min.x, b.center.y, transform.position.z));
                var hi = transform.InverseTransformPoint(new Vector3(b.max.x, b.center.y, transform.position.z));
                x0 = Mathf.Min(lo.x, hi.x);
                x1 = Mathf.Max(lo.x, hi.x);
                y = lo.y;
            }
            int n = _flames.Length;
            for (int i = 0; i < n; i++)
            {
                var sr = _flames[i];
                if (sr == null) continue;
                bool back = (i & 1) == 1;
                float fx = Mathf.Lerp(x0, x1, (i + 0.5f) / n) + 0.03f * Mathf.Sin(i * 3.7f);
                sr.transform.localPosition = new Vector3(fx, y - (back ? 0f : 0.04f), 0f);
                sr.transform.localScale = FlameTongueScale(i, n, t);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 5f + i * 1.3f) - 4f);
                sr.color = back ? new Color(1f, 0.7f, 0.55f, 0.9f) : new Color(1f, 1f, 1f, 0.97f);
            }
            if (_flameGlow != null)
            {
                float grow = Mathf.Clamp01(t / 0.18f), fade = Mathf.Clamp01((ScorchSeconds - t) / 0.25f);
                float pulse = 0.85f + 0.15f * Mathf.Sin(t * 11f);
                var gs = _flameGlow.sprite != null ? _flameGlow.sprite.bounds.size : Vector3.one;
                float span = Mathf.Max(0.4f, x1 - x0) * 1.15f;
                _flameGlow.transform.localPosition = new Vector3((x0 + x1) * 0.5f, y + 0.12f, 0f);
                _flameGlow.transform.localScale = new Vector3(span / Mathf.Max(0.01f, gs.x), 0.75f * pulse / Mathf.Max(0.01f, gs.y), 1f);
                _flameGlow.color = new Color(1f, 0.55f, 0.15f, 0.55f * grow * fade * pulse);
            }
        }

        IEnumerator ScorchDrop()
        {
            int act = _act;
            float t = 0f;
            while (t < ScorchSeconds)
            {
                if (act != _act)
                {
                    DropFlames();
                    _breaking = false;
                    yield break;
                }
                t += Time.deltaTime;
                AnimateFlames(t);
                yield return null;
            }
            DropFlames();
            if (act != _act)
            {
                _breaking = false;
                yield break;
            }
            yield return BreakAway();
        }

        public IEnumerator BreakAway()
        {
            int act = _act;
            _breaking = true;
            Sfx.Break();
            Haptics.BranchBreak();
            RememberWood();
            float dir = FromRight ? 1f : -1f;
            SpriteRenderer fly = null;
            GameObject flyGo = null;
            Vector3 stubScale = _woodScale;
            Vector3 stubPos = _woodPos;
            if (Wood != null)
            {
                flyGo = Object.Instantiate(Wood.gameObject, transform);
                _fly = flyGo;
                fly = flyGo.GetComponent<SpriteRenderer>();
                var stub = new Vector3(_woodScale.x * 0.52f, _woodScale.y, _woodScale.z);
                Wood.transform.localScale = stub;
                flyGo.transform.localScale = stub;
                Wood.transform.localPosition = new Vector3(-dir * 0.62f, 0f, 0f);
                flyGo.transform.localPosition = new Vector3(dir * 0.62f, 0.04f, 0f);
            }

            float t = 0f;
            const float dur = 0.62f;
            var start = transform.position;
            while (t < dur)
            {
                if (act != _act)
                {
                    RestoreBreak(flyGo, stubScale, stubPos);
                    yield break;
                }
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float k = u * u;
                if (Wood != null)
                    Wood.transform.localRotation = Quaternion.Euler(0f, 0f, dir * -32f * k);
                if (fly != null)
                {
                    fly.transform.localPosition += new Vector3(dir * 6.2f, -9.5f, 0f) * Time.deltaTime * (0.35f + u);
                    fly.transform.Rotate(0f, 0f, dir * 260f * Time.deltaTime);
                    var c = fly.color;
                    c.a = 1f - u;
                    fly.color = c;
                }
                if (Wood != null)
                {
                    var c = Wood.color;
                    c.a = 1f - u * 0.85f;
                    Wood.color = c;
                }
                transform.position = start + new Vector3(0f, -1.15f * k, 0f);
                yield return null;
            }
            if (act != _act)
            {
                RestoreBreak(flyGo, stubScale, stubPos);
                yield break;
            }
            if (_fly == flyGo) _fly = null;
            if (flyGo != null) Object.Destroy(flyGo);
            gameObject.SetActive(false);
            transform.position = _planted;
            transform.rotation = Quaternion.identity;
            if (Wood != null)
            {
                Wood.color = Color.white;
                Wood.transform.localScale = stubScale;
                Wood.transform.localPosition = stubPos;
                Wood.transform.localRotation = Quaternion.identity;
            }
            _breaking = false;
        }

        void RestoreBreak(GameObject flyGo, Vector3 stubScale, Vector3 stubPos)
        {
            if (_fly == flyGo) _fly = null;
            if (flyGo != null) Object.Destroy(flyGo);
            _breaking = false;
            gameObject.SetActive(true);
            transform.position = _planted;
            transform.rotation = Quaternion.identity;
            if (Wood != null)
            {
                Wood.color = Color.white;
                Wood.transform.localScale = stubScale;
                Wood.transform.localPosition = stubPos;
                Wood.transform.localRotation = Quaternion.identity;
            }
        }

        public void Revive()
        {
            ClearDebris();
            _shake = 0f;
            gameObject.SetActive(true);
            transform.position = _planted;
        }
    }
}

