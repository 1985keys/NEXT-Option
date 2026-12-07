using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Colorizer
    {
        private struct RawPixelBuf
        {
            public int w;
            public int h;
            public Color32[] pixels;
        }

        private static Shader _cachedShader;
        private static Shader _cachedAdditiveShader;
        private static Shader _cachedAlphaParticleShader;
        private static readonly Dictionary<string, Texture2D> _paintedAlbedoCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, RawPixelBuf> _rawDiffPixels = new Dictionary<string, RawPixelBuf>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, RawPixelBuf> _rawMaskPixels = new Dictionary<string, RawPixelBuf>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> _additiveVfxTexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public static Shader GetMeshShader()
        {
            if (_cachedShader != null && _cachedShader.passCount >= 4) return _cachedShader;
            // Prefer the game's full unstripped URP/Lit shader over stripped mod-bundle copies
            try
            {
                var allShaders = Resources.FindObjectsOfTypeAll<Shader>();
                Shader bestUrpLit = null;
                for (int i = 0; i < allShaders.Length; i++)
                {
                    var sh = allShaders[i];
                    if (sh != null && sh.isSupported && string.Equals(sh.name, "Universal Render Pipeline/Lit", StringComparison.Ordinal))
                    {
                        if (sh.passCount >= 4)
                        {
                            _cachedShader = sh;
                            return _cachedShader;
                        }
                        if (bestUrpLit == null) bestUrpLit = sh;
                    }
                }
                if (bestUrpLit != null)
                {
                    _cachedShader = bestUrpLit;
                    return _cachedShader;
                }
            }
            catch { }
            string[] candidates =
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Simple Lit",
                "Standard",
                "Mobile/Diffuse",
                "Sprites/Default"
            };
            foreach (string name in candidates)
            {
                var sh = Shader.Find(name);
                if (sh != null && sh.isSupported)
                {
                    _cachedShader = sh;
                    break;
                }
            }
            if (_cachedShader == null)
                _cachedShader = Shader.Find("Hidden/InternalErrorShader") ?? Shader.Find("Diffuse");
            return _cachedShader;
        }

        public static Shader GetAdditiveVfxShader()
        {
            if (_cachedAdditiveShader != null) return _cachedAdditiveShader;
            string[] candidates =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Unlit",
                "Particles/Standard Unlit",
                "Sprites/Default"
            };
            foreach (string name in candidates)
            {
                var sh = Shader.Find(name);
                if (sh != null && sh.isSupported)
                {
                    _cachedAdditiveShader = sh;
                    break;
                }
            }
            if (_cachedAdditiveShader == null)
                _cachedAdditiveShader = GetMeshShader();
            return _cachedAdditiveShader;
        }

        public static Shader GetAlphaParticleShader()
        {
            if (_cachedAlphaParticleShader != null) return _cachedAlphaParticleShader;
            string[] candidates =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Particles/Standard Unlit",
                "Sprites/Default",
                "Universal Render Pipeline/Unlit"
            };
            foreach (string name in candidates)
            {
                var sh = Shader.Find(name);
                if (sh != null && sh.isSupported)
                {
                    _cachedAlphaParticleShader = sh;
                    break;
                }
            }
            if (_cachedAlphaParticleShader == null)
                _cachedAlphaParticleShader = GetAdditiveVfxShader();
            return _cachedAlphaParticleShader;
        }

        /// <summary>
        /// Converts raw AC4 DXT1/DXT5 SFX textures into clean additive-ready RGBA32 textures:
        /// - Textures with shaped DXT5 alpha preserve their alpha channel directly.
        /// - DXT1/solid-alpha textures (and A=0 DXT5 like s0303) convert RGB luminance into Alpha
        ///   so black pixels vanish completely under SrcAlpha+One additive blending.
        /// </summary>
        public static Texture2D LoadAdditiveVfxTexture(string texPrefix)
        {
            if (string.IsNullOrEmpty(texPrefix)) return null;
            if (_additiveVfxTexCache.TryGetValue(texPrefix, out var cached) && cached != null)
                return cached;

            Texture2D src = AC4BinaryLoader.LoadTexture(texPrefix, "_diff", false);
            if (src == null) return null;

            Color32[] px = src.GetPixels32();
            byte minA = 255, maxA = 0;
            for (int i = 0; i < px.Length; i++)
            {
                byte a = px[i].a;
                if (a < minA) minA = a;
                if (a > maxA) maxA = a;
            }
            bool shapedAlpha = minA < 40 && maxA > 140;

            if (!shapedAlpha)
            {
                for (int i = 0; i < px.Length; i++)
                {
                    Color32 c = px[i];
                    byte lum = c.r > c.g ? (c.r > c.b ? c.r : c.b) : (c.g > c.b ? c.g : c.b);
                    px[i] = new Color32(c.r, c.g, c.b, lum);
                }
            }

            var outTex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, false)
            {
                name = $"AC4_VFX_{texPrefix}",
                wrapMode = src.wrapMode,
                filterMode = FilterMode.Bilinear
            };
            outTex.SetPixels32(px);
            outTex.Apply(true, true);
            _additiveVfxTexCache[texPrefix] = outTex;
            return outTex;
        }

        public static Material CreateAdditiveVfxMaterial(string texPrefix, Color hdrTint, int renderQueue = 3150, bool clampWrap = false)
        {
            var m = new Material(GetAdditiveVfxShader()) { name = $"AC4_AddVFX_{texPrefix}" };
            Texture2D tex = LoadAdditiveVfxTexture(texPrefix);
            if (tex != null)
            {
                if (clampWrap && tex.wrapMode != TextureWrapMode.Clamp)
                    tex.wrapMode = TextureWrapMode.Clamp;
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            }

            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // Additive
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", 0); // Double-sided
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_EMISSION");
            m.renderQueue = renderQueue;

            if (m.HasProperty("_Color")) m.SetColor("_Color", hdrTint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", hdrTint);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", hdrTint);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", hdrTint);
            return m;
        }

        public static Material GetCachedAdditiveVfxMaterial(string texPrefix, Color hdrTint, int renderQueue = 3150)
        {
            string key = $"ADD|{texPrefix}|{Mathf.RoundToInt(hdrTint.r * 100)}_{Mathf.RoundToInt(hdrTint.g * 100)}_{Mathf.RoundToInt(hdrTint.b * 100)}_{Mathf.RoundToInt(hdrTint.a * 100)}|{renderQueue}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var m = CreateAdditiveVfxMaterial(texPrefix, hdrTint, renderQueue);
            _matCache[key] = m;
            return m;
        }

        public static Material CreateAlphaParticleMaterial(string texPrefix, Color tint, int renderQueue = 3100)
        {
            var m = new Material(GetAlphaParticleShader()) { name = $"AC4_AlphaVFX_{texPrefix}" };
            Texture2D tex = LoadAdditiveVfxTexture(texPrefix);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f); // Alpha blend
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = renderQueue;
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
            return m;
        }

        public static Material GetCachedAlphaParticleMaterial(string texPrefix, Color tint, int renderQueue = 3100)
        {
            string key = $"ALP|{texPrefix}|{Mathf.RoundToInt(tint.r * 100)}_{Mathf.RoundToInt(tint.g * 100)}_{Mathf.RoundToInt(tint.b * 100)}_{Mathf.RoundToInt(tint.a * 100)}|{renderQueue}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var m = CreateAlphaParticleMaterial(texPrefix, tint, renderQueue);
            _matCache[key] = m;
            return m;
        }

        private static bool TryGetRawPixels(string texPrefix, out RawPixelBuf diffBuf, out RawPixelBuf maskBuf)
        {
            bool hasDiff = _rawDiffPixels.TryGetValue(texPrefix, out diffBuf);
            bool hasMask = _rawMaskPixels.TryGetValue(texPrefix, out maskBuf);
            if (hasDiff && hasMask) return diffBuf.pixels != null && maskBuf.pixels != null;

            bool maskExists = AC4BinaryLoader.HasTextureFile(texPrefix, "_mask");
            if (!maskExists)
            {
                _rawMaskPixels[texPrefix] = default;
                return false;
            }

            if (!hasDiff)
            {
                Texture2D diffTex = AC4BinaryLoader.LoadTexture(texPrefix, "_diff", linear: false, mipChain: false);
                diffBuf = diffTex != null ? new RawPixelBuf { w = diffTex.width, h = diffTex.height, pixels = diffTex.GetPixels32() } : default;
                _rawDiffPixels[texPrefix] = diffBuf;
            }
            if (!hasMask)
            {
                Texture2D maskTex = AC4BinaryLoader.LoadTexture(texPrefix, "_mask", linear: true, mipChain: false);
                maskBuf = maskTex != null ? new RawPixelBuf { w = maskTex.width, h = maskTex.height, pixels = maskTex.GetPixels32() } : default;
                _rawMaskPixels[texPrefix] = maskBuf;
            }
            return diffBuf.pixels != null && maskBuf.pixels != null && diffBuf.w == maskBuf.w && diffBuf.h == maskBuf.h;
        }

        public static IEnumerator PrewarmPaintedTexturesCoroutine(IEnumerable<string> texPrefixes, AC4ColorConfig colors, float budgetMs = 2.0f)
        {
            if (texPrefixes == null || colors == null) yield break;

            var sw = Stopwatch.StartNew();
            var jobs = new List<(string prefix, string key, RawPixelBuf diff, RawPixelBuf mask, Color32[] output)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string tp in texPrefixes)
            {
                if (string.IsNullOrEmpty(tp) || !seen.Add(tp)) continue;
                string key = $"{tp}|{colors.HashKey}";
                if (_paintedAlbedoCache.TryGetValue(key, out var existing) && existing != null) continue;

                // Ensure normal map is also loaded smoothly within per-frame budget
                if (AC4BinaryLoader.HasTextureFile(tp, "_n"))
                {
                    AC4BinaryLoader.LoadTexture(tp, "_n", true, mipChain: true);
                    if (sw.Elapsed.TotalMilliseconds >= budgetMs)
                    {
                        yield return null;
                        sw.Restart();
                    }
                }

                if (TryGetRawPixels(tp, out var diffBuf, out var maskBuf))
                {
                    jobs.Add((tp, key, diffBuf, maskBuf, null));
                }
                else
                {
                    AC4BinaryLoader.LoadTexture(tp, "_diff", false, mipChain: true);
                }

                if (sw.Elapsed.TotalMilliseconds >= budgetMs)
                {
                    yield return null;
                    sw.Restart();
                }
            }

            if (jobs.Count == 0) yield break;

            var paintTask = Task.Run(() =>
            {
                for (int i = 0; i < jobs.Count; i++)
                {
                    var j = jobs[i];
                    j.output = ComputePaintedPixelsFixed(j.diff.pixels, j.mask.pixels, colors);
                    jobs[i] = j;
                }
            });

            while (!paintTask.IsCompleted)
                yield return null;

            sw.Restart();
            for (int i = 0; i < jobs.Count; i++)
            {
                var j = jobs[i];
                if (j.output == null) continue;
                var albedoOut = new Texture2D(j.diff.w, j.diff.h, TextureFormat.RGBA32, true, false) { name = $"AC4_Alb_{j.key}" };
                albedoOut.SetPixels32(j.output);
                albedoOut.Apply(true, true);
                _paintedAlbedoCache[j.key] = albedoOut;

                if (sw.Elapsed.TotalMilliseconds >= budgetMs && i + 1 < jobs.Count)
                {
                    yield return null;
                    sw.Restart();
                }
            }
        }

        public static Material GetMaterial(string texPrefix, bool alphaBlend, AC4ColorConfig colors, bool doubleSided = false)
        {
            string colHash = colors?.HashKey ?? "default";
            string matKey = $"{texPrefix}|{alphaBlend}|{doubleSided}|{colHash}";
            if (_matCache.TryGetValue(matKey, out var cached) && cached != null)
                return cached;

            var sh = GetMeshShader();
            var mat = new Material(sh) { name = $"AC4_{matKey}" };

            bool hasMask = colors != null && AC4BinaryLoader.HasTextureFile(texPrefix, "_mask");
            Texture2D finalAlbedo = null;
            if (hasMask)
            {
                BuildPaintedTextures(texPrefix, colors, out finalAlbedo);
            }
            if (finalAlbedo == null)
            {
                finalAlbedo = AC4BinaryLoader.LoadTexture(texPrefix, "_diff", false, mipChain: true);
            }
            Texture2D norm = AC4BinaryLoader.LoadTexture(texPrefix, "_n", true, mipChain: true);

            if (finalAlbedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", finalAlbedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", finalAlbedo);
            }
            Color baseCol = alphaBlend ? new Color(1f, 1f, 1f, 0.32f) : Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);

            // Metallic / Smoothness for rich painted armor sheen (glossy glass if alphaBlend)
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", alphaBlend ? 0.15f : 0.36f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", alphaBlend ? 0.88f : 0.54f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", alphaBlend ? 0.88f : 0.54f);

            if (norm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", norm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.85f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (alphaBlend)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            else
            {
                // Explicit opaque URP defaults matching cr*/am*/lg* parts; eye glow is baked into finalAlbedo
                // and paired with MountHeadMonoeye additive VFX so _EMISSION shader stripping never hides heads.
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                mat.renderQueue = 2000;
            }
            if (doubleSided && mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 0f);
            }

            _matCache[matKey] = mat;
            return mat;
        }

        private static void BuildPaintedTextures(string texPrefix, AC4ColorConfig colors, out Texture2D albedoOut)
        {
            string key = $"{texPrefix}|{colors.HashKey}";
            if (_paintedAlbedoCache.TryGetValue(key, out albedoOut) && albedoOut != null)
                return;

            if (!TryGetRawPixels(texPrefix, out var diffBuf, out var maskBuf))
            {
                albedoOut = null;
                return;
            }

            Color32[] outAlb = ComputePaintedPixelsFixed(diffBuf.pixels, maskBuf.pixels, colors);
            albedoOut = new Texture2D(diffBuf.w, diffBuf.h, TextureFormat.RGBA32, true, false) { name = $"AC4_Alb_{key}" };
            albedoOut.SetPixels32(outAlb);
            albedoOut.Apply(true, true);
            _paintedAlbedoCache[key] = albedoOut;
        }

        private static Color32[] ComputePaintedPixelsFixed(Color32[] dp, Color32[] mp, AC4ColorConfig colors)
        {
            int len = dp.Length;
            Color32[] outAlb = new Color32[len];

            Color cBase = colors.BaseColor;
            Color cAid = colors.AidColor;
            Color cSup = colors.SupportColor;
            Color cOpt = colors.OptionalColor;
            Color cJnt = colors.JointColor;
            Color cEye = colors.EyeColor;

            int br = (int)(cBase.r * 255f + 0.5f), bg = (int)(cBase.g * 255f + 0.5f), bb = (int)(cBase.b * 255f + 0.5f);
            int ar = (int)(cAid.r * 255f + 0.5f), ag = (int)(cAid.g * 255f + 0.5f), ab = (int)(cAid.b * 255f + 0.5f);
            int sr = (int)(cSup.r * 255f + 0.5f), sg = (int)(cSup.g * 255f + 0.5f), sb = (int)(cSup.b * 255f + 0.5f);
            int or = (int)(cOpt.r * 255f + 0.5f), og = (int)(cOpt.g * 255f + 0.5f), ob = (int)(cOpt.b * 255f + 0.5f);
            int jr = (int)(cJnt.r * 255f + 0.5f), jg = (int)(cJnt.g * 255f + 0.5f), jb = (int)(cJnt.b * 255f + 0.5f);
            int er = (int)(cEye.r * 255f + 0.5f), eg = (int)(cEye.g * 255f + 0.5f), eb = (int)(cEye.b * 255f + 0.5f);

            for (int i = 0; i < len; i++)
            {
                Color32 m = mp[i];
                int fa = m.a;
                if (fa > 20)
                {
                    int inv = 255 - fa;
                    byte zr = (byte)((jr * inv + er * fa) / 255);
                    byte zg = (byte)((jg * inv + eg * fa) / 255);
                    byte zb = (byte)((jb * inv + eb * fa) / 255);
                    outAlb[i] = new Color32(zr, zg, zb, 255);
                    continue;
                }

                Color32 d = dp[i];
                int lum = d.r > d.g ? (d.r > d.b ? d.r : d.b) : (d.g > d.b ? d.g : d.b);

                int fr = m.r;
                int fg = m.g;
                int fb = m.b;
                int wOpt = fr < fg ? fr : fg;
                int wBase = fr - wOpt;
                int wAid = fg - wOpt;
                int wSup = fb;
                int wSum = wOpt + wBase + wAid + wSup;

                int zrI, zgI, zbI;
                if (wSum > 255)
                {
                    zrI = (br * wBase + ar * wAid + sr * wSup + or * wOpt) / wSum;
                    zgI = (bg * wBase + ag * wAid + sg * wSup + og * wOpt) / wSum;
                    zbI = (bb * wBase + ab * wAid + sb * wSup + ob * wOpt) / wSum;
                }
                else
                {
                    int wJnt = 255 - wSum;
                    zrI = (br * wBase + ar * wAid + sr * wSup + or * wOpt + jr * wJnt) / 255;
                    zgI = (bg * wBase + ag * wAid + sg * wSup + og * wOpt + jg * wJnt) / 255;
                    zbI = (bb * wBase + ab * wAid + sb * wSup + ob * wOpt + jb * wJnt) / 255;
                }

                // Fixed-point shade: Lerp(0.52, 1.12, lum/255) ~= (133 * 255 + 153 * lum) / 255 in 0..256
                int shade256 = 133 + ((153 * lum) >> 8);
                int rOut = (zrI * shade256) >> 8;
                int gOut = (zgI * shade256) >> 8;
                int bOut = (zbI * shade256) >> 8;
                outAlb[i] = new Color32(
                    (byte)(rOut > 255 ? 255 : rOut),
                    (byte)(gOut > 255 ? 255 : gOut),
                    (byte)(bOut > 255 ? 255 : bOut),
                    255);
            }

            return outAlb;
        }
    }
}
