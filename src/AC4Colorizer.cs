using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Colorizer
    {
        private static Shader _cachedShader;
        private static Shader _cachedAdditiveShader;
        private static Shader _cachedAlphaParticleShader;
        private static readonly Dictionary<string, Texture2D> _paintedAlbedoCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> _paintedEmissiveCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> _additiveVfxTexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public static Shader GetMeshShader()
        {
            if (_cachedShader != null) return _cachedShader;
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

        public static Material GetMaterial(string texPrefix, bool alphaBlend, AC4ColorConfig colors)
        {
            string colHash = colors?.HashKey ?? "default";
            string matKey = $"{texPrefix}|{alphaBlend}|{colHash}";
            if (_matCache.TryGetValue(matKey, out var cached) && cached != null)
                return cached;

            var sh = GetMeshShader();
            var mat = new Material(sh) { name = $"AC4_{matKey}" };

            Texture2D diff = AC4BinaryLoader.LoadTexture(texPrefix, "_diff", false);
            Texture2D mask = AC4BinaryLoader.LoadTexture(texPrefix, "_mask", true);
            Texture2D norm = AC4BinaryLoader.LoadTexture(texPrefix, "_n", true);

            Texture2D finalAlbedo = diff;
            Texture2D finalEmissive = null;

            if (diff != null && mask != null && colors != null)
                BuildPaintedTextures(texPrefix, diff, mask, colors, out finalAlbedo, out finalEmissive);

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

            if (finalEmissive != null && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", finalEmissive);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * 2.4f);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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

            _matCache[matKey] = mat;
            return mat;
        }

        private static void BuildPaintedTextures(string texPrefix, Texture2D diff, Texture2D mask, AC4ColorConfig colors, out Texture2D albedoOut, out Texture2D emissiveOut)
        {
            string key = $"{texPrefix}|{colors.HashKey}";
            if (_paintedAlbedoCache.TryGetValue(key, out albedoOut) && albedoOut != null)
            {
                _paintedEmissiveCache.TryGetValue(key, out emissiveOut);
                return;
            }

            int w = diff.width, h = diff.height;
            if (mask.width != w || mask.height != h)
            {
                albedoOut = diff;
                emissiveOut = null;
                return;
            }

            Color32[] dp = diff.GetPixels32();
            Color32[] mp = mask.GetPixels32();
            Color32[] outAlb = new Color32[dp.Length];
            Color32[] outEmis = null;

            Color cBase = colors.BaseColor;
            Color cAid = colors.AidColor;
            Color cSup = colors.SupportColor;
            Color cOpt = colors.OptionalColor;
            Color cJnt = colors.JointColor;
            Color cEye = colors.EyeColor;

            bool anyEmis = false;
            for (int i = 0; i < dp.Length; i++)
            {
                float lum = Mathf.Max(dp[i].r, Mathf.Max(dp[i].g, dp[i].b)) / 255f; // high-res AO & wear baked in _diff
                float fr = mp[i].r / 255f;
                float fg = mp[i].g / 255f;
                float fb = mp[i].b / 255f;
                float fa = mp[i].a / 255f;

                Color zoneCol;
                if (fa > 0.08f)
                {
                    anyEmis = true;
                    zoneCol = Color.Lerp(cJnt, cEye, fa);
                }
                else
                {
                    float wOpt = Mathf.Min(fr, fg);
                    float wBase = Mathf.Clamp01(fr - wOpt);
                    float wAid = Mathf.Clamp01(fg - wOpt);
                    float wSup = fb;
                    float wSum = wOpt + wBase + wAid + wSup;
                    float wJnt = Mathf.Clamp01(1f - wSum);
                    float norm = wSum > 1f ? (1f / wSum) : 1f;
                    zoneCol = cBase * (wBase * norm)
                            + cAid * (wAid * norm)
                            + cSup * (wSup * norm)
                            + cOpt * (wOpt * norm)
                            + cJnt * wJnt;
                }

                // Multiply by base AO + subtle specular contrast so dark joints stay crisp & painted plates stay true to color
                float shade = fa > 0.08f ? 1.0f : Mathf.Lerp(0.52f, 1.12f, lum);
                outAlb[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(zoneCol.r * shade * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(zoneCol.g * shade * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(zoneCol.b * shade * 255f), 0, 255),
                    255
                );
            }

            albedoOut = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = $"AC4_Alb_{key}" };
            albedoOut.SetPixels32(outAlb);
            albedoOut.Apply(true, true);
            _paintedAlbedoCache[key] = albedoOut;

            if (anyEmis)
            {
                outEmis = new Color32[dp.Length];
                for (int i = 0; i < dp.Length; i++)
                {
                    float e = mp[i].a / 255f;
                    outEmis[i] = e > 0.08f
                        ? new Color32((byte)(cEye.r * e * 255f), (byte)(cEye.g * e * 255f), (byte)(cEye.b * e * 255f), 255)
                        : new Color32(0, 0, 0, 255);
                }
                emissiveOut = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = $"AC4_Emis_{key}" };
                emissiveOut.SetPixels32(outEmis);
                emissiveOut.Apply(true, true);
                _paintedEmissiveCache[key] = emissiveOut;
            }
            else
            {
                emissiveOut = null;
            }
        }
    }
}
