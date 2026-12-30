using UnityEngine;

namespace FlockFive
{
    // One static scorch left where lightning took a gift limb. Subtle burned wood:
    // charcoal grain, no glow, no particles. Parented to the garden root so it stays
    // after the branch view hides, and so a garden rebuild drops it with the root.
    public static class BurnMark
    {
        public const string Prefix = "BurnMark";
        public const int TexW = 160;
        public const int TexH = 56;
        public const float WorldW = 1.18f;
        public const float WorldH = 0.32f;
        public const int SortOrder = 3;

        static Sprite _sprite;
        static Texture2D _tex;

        public static Sprite Sprite
        {
            get
            {
                if (_sprite == null) _sprite = MakeSprite();
                return _sprite;
            }
        }

        public static void Place(Transform root, Vector3 center, bool fromRight)
        {
            if (root == null) return;
            var go = new GameObject(Prefix);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(center.x, center.y, 0f);
            float sx = WorldW / Mathf.Max(0.01f, Sprite.bounds.size.x);
            float sy = WorldH / Mathf.Max(0.01f, Sprite.bounds.size.y);
            go.transform.localScale = new Vector3(fromRight ? -sx : sx, sy, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite;
            sr.color = Color.white;
            FlockSort.Apply(sr, SortOrder);
        }

        public static void Clear(Transform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (child != null && child.name.StartsWith(Prefix))
                {
                    child.gameObject.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(child.gameObject);
                    else Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        public static int Count(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child != null && child.gameObject.activeSelf && child.name.StartsWith(Prefix))
                    n++;
            }
            return n;
        }

        // GUI box of a scorch at `center`, same world size Place uses.
        public static Rect GuiRect(float fieldW, float fieldH, Vector3 center)
        {
            float hw = WorldW * 0.5f;
            float hh = WorldH * 0.5f;
            var a = CornerAnchor.WorldToGui(fieldW, fieldH, center.x - hw, center.y + hh);
            var b = CornerAnchor.WorldToGui(fieldW, fieldH, center.x + hw, center.y - hh);
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x);
            float y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        // Scorch is shown only while that gift is burned on the live board.
        public static bool Wanted(bool burned) => burned;

        public static Texture2D MakeTexture()
        {
            var t = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            var px = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH * 2f - 1f;
                for (int x = 0; x < TexW; x++)
                    px[y * TexW + x] = Pixel(x, y, v);
            }
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }

        // Exposed so a test can read one texel without a live renderer.
        public static Color32 Pixel(int x, int y, float v)
        {
            float u = (x + 0.5f) / TexW * 2f - 1f;
            float nx = u / 0.92f;
            float ny = v / 0.78f;
            float r = nx * nx + ny * ny * 1.15f;
            if (r >= 1f) return new Color32(0, 0, 0, 0);

            float grain = Hash(x, y);
            float streak = 0.55f + 0.45f * Mathf.Sin(x * 0.37f + y * 0.11f);
            float crack = Mathf.Abs(Mathf.Sin(x * 0.19f + Hash(x, 3) * 2.4f));
            float charAmt = Mathf.Clamp01(0.42f + 0.38f * streak + 0.20f * grain - 0.18f * crack);

            // Burned wood: umber core, cooler charcoal rim. No orange, no lift.
            var core = new Color(0.13f, 0.09f, 0.07f, 1f);
            var rim = new Color(0.22f, 0.16f, 0.12f, 1f);
            var c = Color.Lerp(rim, core, charAmt);
            float edge = Mathf.Clamp01((1f - r) / 0.28f);
            float alpha = edge * edge * (0.38f + 0.34f * charAmt);
            if (alpha < 0.02f) return new Color32(0, 0, 0, 0);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
        }

        static Sprite MakeSprite()
        {
            _tex = MakeTexture();
            var spr = Sprite.Create(_tex, new Rect(0f, 0f, TexW, TexH), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            spr.hideFlags = HideFlags.HideAndDontSave;
            return spr;
        }

        static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            n ^= n >> 16;
            return (n & 0x7fffffff) / 2147483647f;
        }
    }
}
