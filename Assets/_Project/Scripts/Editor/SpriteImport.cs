#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace FlockFive.Editor
{
    public sealed class SpriteImport : AssetPostprocessor
    {
        // Bump forces a reimport so the platform overrides land without hand-editing metas.
        public override uint GetVersion() => 77;

        // Shift warm paint toward yellow gold and tangerine before platform compression.
        // Keep the painted highlights, shadows and alpha, with no extra runtime textures.
        void OnPostprocessTexture(Texture2D texture)
        {
            const string dir = "Assets/_Project/Art/Resources/Sprites/";
            if (!assetPath.StartsWith(dir, System.StringComparison.Ordinal)) return;
            string name = assetPath.Substring(dir.Length);
            bool glass = name == "feeder_gold.png" || name == "feeder_peach.png";
            if (!glass && !name.StartsWith("bird_gold") && !name.StartsWith("bird_peach")) return;

            var pixels = texture.GetPixels32();
            GradeWarmPaint(pixels, texture.width, texture.height, glass, name.Contains("gold"));
            texture.SetPixels32(pixels);
        }

        public static void GradeWarmPaint(Color32[] pixels, int width, int height, bool glass, bool gold)
        {
            // Bottom-up bounds of the liquid. Leave the wood, lid and cord alone.
            int start = glass ? height * 30 / 100 : 0;
            int end = glass ? height * 66 / 100 : height;
            for (int i = start * width; i < end * width; i++)
            {
                var p = pixels[i];
                if (p.r <= p.g || p.g < p.b || p.r - p.b < 12) continue;
                // In this hue sector green controls hue. Retain variation around
                // 49 and 21 degrees while keeping value and chroma unchanged.
                float target = Mathf.Lerp(p.b, p.r, gold ? 0.82f : 0.35f);
                pixels[i].g = (byte)Mathf.RoundToInt(Mathf.Lerp(p.g, target, gold ? 0.80f : 0.65f));
            }
        }

        void OnPreprocessTexture()
        {
            if (assetPath.IndexOf("/Art/Resources/SwayMasks/") >= 0)
            {
                // Build 85 foliage masks: single channel data, linear, no mips, clamped,
                // quarter-res (270x480) so they cost ~130 KB each.
                var m = (TextureImporter)assetImporter;
                m.textureType = TextureImporterType.SingleChannel;
                m.sRGBTexture = false;
                m.alphaSource = TextureImporterAlphaSource.None;
                m.mipmapEnabled = false;
                m.npotScale = TextureImporterNPOTScale.None;
                m.wrapMode = TextureWrapMode.Clamp;
                m.filterMode = FilterMode.Bilinear;
                m.textureCompression = TextureImporterCompression.Uncompressed;
                m.isReadable = false;
                var ts = new TextureImporterSettings();
                m.ReadTextureSettings(ts);
                ts.singleChannelComponent = TextureImporterSingleChannelComponent.Red; // shader reads .r
                m.SetTextureSettings(ts);
                return;
            }
            if (assetPath.IndexOf("/Art/Resources/Sprites/") < 0) return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            // NPOT plus a mip chain makes this Unity ignore the ASTC override and
            // store RGBA32. These sprites are drawn near screen size, so no mips.
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.isReadable = NeedsCpuPixels(assetPath);
            if (assetPath.Contains("bg_")) imp.spritePixelsPerUnit = 96f;
            else if (assetPath.Contains("branch")) imp.spritePixelsPerUnit = 140f;
            else if (assetPath.Contains("feeder")) imp.spritePixelsPerUnit = 180f;
            else if (assetPath.Contains("bird_")) imp.spritePixelsPerUnit = 220f;
            else if (assetPath.Contains("fx_")) imp.spritePixelsPerUnit = 200f;
            else imp.spritePixelsPerUnit = 256f;
            if (assetPath.Contains("fx_vine")) imp.spritePivot = new Vector2(0.5f, 0.94f);
            else if (assetPath.Contains("fx_leaf")) imp.spritePivot = new Vector2(0.5f, 0.08f);
            else imp.spritePivot = new Vector2(0.5f, 0.5f);
            if (assetPath.Contains("/Sprites/Badger/") && assetPath.Contains("_wear_"))
            {
                // leap_3 padded is 1117 wide; 1024 would shrink the canvas and the foot would jump.
                imp.maxTextureSize = 2048;
                SetPlatformMax(imp, "iPhone", 2048);
                SetPlatformMax(imp, "Android", 2048);
                SetPlatformMax(imp, "Standalone", 2048);
            }
            if (TryCompressedFormat(assetPath, out var format))
            {
                ApplyPlatformAstc(imp, "iPhone", format);
                ApplyPlatformAstc(imp, "Android", format);
            }
        }

        // CPU copy doubles imported size. Only the sprites whose pixels drive
        // behavior stay readable. Hands and letters already tolerate a miss.
        public static bool NeedsCpuPixels(string assetPath)
        {
            int slash = string.IsNullOrEmpty(assetPath) ? -1 : assetPath.LastIndexOf('/');
            string name = slash >= 0 ? assetPath.Substring(slash + 1) : assetPath;
            if (string.IsNullOrEmpty(name)) return false;
            if (name.StartsWith("bird_")) return true;
            if (name == "branch.png" || name == "branch_gift.png") return true;
            if (name.StartsWith("fx_flame_")) return true;
            if (name.StartsWith("fx_crown")) return true;
            if (name == "fx_bow.png") return true;
            return false;
        }

        public static bool IsAndroidOpaqueAstc(string assetPath)
        {
            return TryCompressedFormat(assetPath, out var format)
                && format == TextureImporterFormat.ASTC_6x6;
        }

        // Season backgrounds and bird pose sheets: ASTC 6x6. Poker faces: 6x6 since b92.
        public static bool TryCompressedFormat(string assetPath, out TextureImporterFormat format)
        {
            format = TextureImporterFormat.ASTC_6x6;
            if (string.IsNullOrEmpty(assetPath)) return false;
            int slash = assetPath.LastIndexOf('/');
            string name = slash >= 0 ? assetPath.Substring(slash + 1) : assetPath;
            if (name.StartsWith("fx_poker_face_"))
            {
                // b92 item 3: poker faces 4x4 -> 6x6 (cartoon art, PSNR >43 dB vs source).
                format = TextureImporterFormat.ASTC_6x6;
                return true;
            }
            if (name.StartsWith("ostrich_"))
            {
                // Painted ostrich rig parts (cut from the master): feather detail stays crisp.
                format = TextureImporterFormat.ASTC_4x4;
                return true;
            }
            if (name.StartsWith("studio_"))
            {
                // Boot studio card: logo strokes stay crisp.
                format = TextureImporterFormat.ASTC_4x4;
                return true;
            }
            if (name.StartsWith("bg_")) return true;
            if (name.StartsWith("bird_"))
                return name.EndsWith("_1.png") || name.EndsWith("_2.png")
                    || name.EndsWith("_3.png") || name.EndsWith("_4.png");
            return TrySizeB92Format(name, out format);
        }

        // b92 size pass (item 1): every remaining sprite gets ASTC. Alpha-edge UI,
        // logo, lettering, card/paper and hand art stay 4x4 (crisp); painted FX/props
        // use 6x6. Sprites whose pixels are read on the CPU stay uncompressed.
        // Revert this one method (and the version bump) to undo item 1.
        public static bool TrySizeB92Format(string name, out TextureImporterFormat format)
        {
            format = TextureImporterFormat.ASTC_6x6;
            if (string.IsNullOrEmpty(name) || !name.EndsWith(".png")) return false;
            if (NeedsCpuPixels("/" + name)) return false;
            string[] crisp =
            {
                "fx_logo", "fx_z.", "fx_let_", "fx_hand_", "fx_usa_", "fx_ad_", "fx_play_",
                "fx_restart", "fx_padlock", "fx_card_", "fx_clipboard", "fx_joker", "fx_poker.",
                "fx_coin", "fx_wax_seal", "fx_stamp_tool", "fx_chain", "fx_hawk", "fx_sparrow",
                "settings_gear", "fx_power_",
            };
            for (int i = 0; i < crisp.Length; i++)
                if (name.StartsWith(crisp[i])) { format = TextureImporterFormat.ASTC_4x4; return true; }
            return true;
        }

        // Batch entry: reimport under the policy above, verify every format, exit.
        public static void VerifyBatch()
        {
            try { EnsureAndroidOpaqueAstc(); EditorApplication.Exit(0); }
            catch (System.Exception e) { UnityEngine.Debug.LogError("SIZEB92 " + e); EditorApplication.Exit(1); }
        }

        public static void ApplyAndroidOpaqueAstc(TextureImporter imp)
        {
            ApplyPlatformAstc(imp, "Android", TextureImporterFormat.ASTC_6x6);
        }

        static void SetPlatformMax(TextureImporter imp, string platform, int max)
        {
            var settings = imp.GetPlatformTextureSettings(platform);
            settings.maxTextureSize = max;
            imp.SetPlatformTextureSettings(settings);
        }

        public static void ApplyPlatformAstc(TextureImporter imp, string platform, TextureImporterFormat format)
        {
            var settings = imp.GetPlatformTextureSettings(platform);
            int max = settings.maxTextureSize > 0 ? settings.maxTextureSize : 2048;
            settings.overridden = true;
            settings.format = format;
            settings.textureCompression = TextureImporterCompression.Compressed;
            settings.compressionQuality = 100;
            settings.crunchedCompression = false;
            settings.maxTextureSize = max;
            imp.SetPlatformTextureSettings(settings);
        }

        static bool PlatformReady(TextureImporter imp, string platform, TextureImporterFormat format)
        {
            var cur = imp.GetPlatformTextureSettings(platform);
            return cur.overridden && cur.format == format
                && cur.compressionQuality == 100 && !cur.crunchedCompression;
        }

        public static void EnsureAndroidOpaqueAstc()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Resources/Sprites" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!TryCompressedFormat(path, out var format)) continue;
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) throw new System.Exception("ANDROIDBUILD missing " + path);
                bool readable = NeedsCpuPixels(path);
                if (imp.mipmapEnabled || imp.isReadable != readable
                    || !PlatformReady(imp, "Android", format) || !PlatformReady(imp, "iPhone", format))
                {
                    imp.mipmapEnabled = false;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.isReadable = readable;
                    ApplyPlatformAstc(imp, "Android", format);
                    ApplyPlatformAstc(imp, "iPhone", format);
                    imp.SaveAndReimport();
                    imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) throw new System.Exception("ANDROIDBUILD reimport failed " + path);
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var want = format == TextureImporterFormat.ASTC_4x4 ? TextureFormat.ASTC_4x4 : TextureFormat.ASTC_6x6;
                if (tex == null || tex.format != want || tex.mipmapCount > 1)
                    throw new System.Exception("ANDROIDBUILD " + path
                        + " format=" + (tex == null ? "null" : tex.format.ToString())
                        + " mips=" + (tex == null ? 0 : tex.mipmapCount)
                        + " want=" + want);
                string tag = format == TextureImporterFormat.ASTC_4x4 ? "astc4x4" : "astc6x6";
                UnityEngine.Debug.Log("ANDROIDBUILD " + tag + " " + path
                    + " " + tex.width + "x" + tex.height
                    + " readable=" + tex.isReadable);
            }
        }

        void OnPreprocessAudio()
        {
            if (assetPath.IndexOf("/Art/Resources/Audio/") < 0) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            bool theme = assetPath.Contains("garden-theme") || assetPath.Contains("splash-theme");
            bool battle = assetPath.Contains("badger-battle");
            if (theme)
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f; // b92: music, mono, still transparent at this setting
            }
            else if (battle)
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
            }
            else if (assetPath.Contains("/Audio/Bed/"))
            {
                // b92: entrance/win/lose stingers (1.4 MB / 0.4 MB PCM): Vorbis, same load path.
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
            }
            else if (assetPath.Contains("/Audio/Squish/"))
            {
                // b112: honey squish takes stay PCM / Decompress On Load (the short-SFX ADPCM default below rewrote them).
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.quality = 0.7f;
                s.preloadAudioData = true;
            }
            else if (assetPath.Contains("/Audio/Ice/"))
            {
                // b129: badger thaw ice clips stay PCM / Decompress On Load (ADPCM hisses on these transients).
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.quality = 1f;
                s.preloadAudioData = true;
            }
            else if (assetPath.Contains("zfx_jingle"))
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.quality = 1f;
            }
            else
            {
                // b92: short SFX (whoosh, snore, select, break): ADPCM, ~3.5:1, same load path.
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                s.quality = 1f;
            }
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.forceToMono = true;
            imp.loadInBackground = theme;
            if (assetPath.Contains("/Audio/Squish/") || assetPath.Contains("/Audio/Ice/"))
            {
                imp.defaultSampleSettings = s;
                imp.loadInBackground = false;
                var sq = new SerializedObject(imp);
                var nm = sq.FindProperty("m_Normalize");
                if (nm != null) { nm.boolValue = false; sq.ApplyModifiedPropertiesWithoutUndo(); }
            }
            if (assetPath.Contains("zfx_jingle"))
            {
                // Studio card jingle: decompress on load, preloaded, stereo, not normalized.
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.preloadAudioData = true;
                imp.defaultSampleSettings = s;
                imp.forceToMono = false;
                imp.loadInBackground = false;
                var so = new SerializedObject(imp);
                var norm = so.FindProperty("m_Normalize");
                if (norm != null) { norm.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }
    }
}
#endif
