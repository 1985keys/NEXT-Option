using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Low-level GL / IMGUI immediate-mode drawing helpers for the integrated AC4 HUD Plus overlay.
    /// </summary>
    internal static class AC4HudDraw
    {
        private static Material _mat;
        private static readonly Dictionary<long, GUIStyle> _styles = new Dictionary<long, GUIStyle>();
        private static Font _font;
        private static bool _fontInitialized;

        internal static float S = 1f;
        internal static float W = 1920f;
        internal const float H = 1080f;

        internal static void Frame()
        {
            S = Mathf.Max(0.25f, (float)Screen.height / H);
            W = (float)Screen.width / S;
        }

        private static bool EnsureMat()
        {
            if (_mat != null) return true;

            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                var loaded = Resources.FindObjectsOfTypeAll<Shader>();
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null && loaded[i].name == "Hidden/Internal-Colored")
                    {
                        shader = loaded[i];
                        break;
                    }
                }
            }
            if (shader == null) return false;

            _mat = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _mat.SetInt("_Cull", (int)CullMode.Off);
            _mat.SetInt("_ZWrite", 0);
            _mat.SetInt("_ZTest", (int)CompareFunction.Always);
            return true;
        }

        internal static bool BeginShapes()
        {
            if (!EnsureMat()) return false;
            _mat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            return true;
        }

        internal static void EndShapes()
        {
            GL.PopMatrix();
        }

        private static void V(float x, float y)
        {
            GL.Vertex3(x * S, y * S, 0f);
        }

        internal static void Rect(float x, float y, float w, float h, Color c)
        {
            GL.Begin(GL.QUADS);
            GL.Color(c);
            V(x, y);
            V(x + w, y);
            V(x + w, y + h);
            V(x, y + h);
            GL.End();
        }

        internal static void RectGrad(float x, float y, float w, float h, Color left, Color right)
        {
            GL.Begin(GL.QUADS);
            GL.Color(left);
            V(x, y);
            GL.Color(right);
            V(x + w, y);
            V(x + w, y + h);
            GL.Color(left);
            V(x, y + h);
            GL.End();
        }

        internal static void Line(float x1, float y1, float x2, float y2, float t, Color c)
        {
            Vector2 delta = new Vector2(x2 - x1, y2 - y1);
            float mag = delta.magnitude;
            if (mag < 0.001f) return;

            Vector2 perp = new Vector2(-delta.y, delta.x) / mag * (t * 0.5f);
            GL.Begin(GL.QUADS);
            GL.Color(c);
            V(x1 + perp.x, y1 + perp.y);
            V(x2 + perp.x, y2 + perp.y);
            V(x2 - perp.x, y2 - perp.y);
            V(x1 - perp.x, y1 - perp.y);
            GL.End();
        }

        internal static void Box(float x, float y, float w, float h, float t, Color c)
        {
            Rect(x, y, w, t, c);
            Rect(x, y + h - t, w, t, c);
            Rect(x, y, t, h, c);
            Rect(x + w - t, y, t, h, c);
        }

        internal static void Brackets(float x, float y, float w, float h, float arm, float t, Color c)
        {
            Rect(x, y, arm, t, c);
            Rect(x, y, t, arm, c);
            Rect(x + w - arm, y, arm, t, c);
            Rect(x + w - t, y, t, arm, c);
            Rect(x, y + h - t, arm, t, c);
            Rect(x, y + h - arm, t, arm, c);
            Rect(x + w - arm, y + h - t, arm, t, c);
            Rect(x + w - t, y + h - arm, t, arm, c);
        }

        internal static void Arc(float cx, float cy, float r, float t, float a0, float a1, Color c, int segs = 48)
        {
            if (Mathf.Abs(a1 - a0) < 0.01f) return;

            float rIn = r - t * 0.5f;
            float rOut = r + t * 0.5f;
            GL.Begin(GL.QUADS);
            GL.Color(c);
            for (int i = 0; i < segs; i++)
            {
                float rad0 = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (float)i / segs);
                float rad1 = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (float)(i + 1) / segs);
                float c0 = Mathf.Cos(rad0);
                float s0 = Mathf.Sin(rad0);
                float c1 = Mathf.Cos(rad1);
                float s1 = Mathf.Sin(rad1);
                V(cx + c0 * rIn, cy + s0 * rIn);
                V(cx + c0 * rOut, cy + s0 * rOut);
                V(cx + c1 * rOut, cy + s1 * rOut);
                V(cx + c1 * rIn, cy + s1 * rIn);
            }
            GL.End();
        }

        internal static void Disc(float cx, float cy, float r, Color c, int segs = 40)
        {
            GL.Begin(GL.TRIANGLES);
            GL.Color(c);
            for (int i = 0; i < segs; i++)
            {
                float rad0 = (Mathf.PI * 2f * i) / segs;
                float rad1 = (Mathf.PI * 2f * (i + 1)) / segs;
                V(cx, cy);
                V(cx + Mathf.Cos(rad0) * r, cy + Mathf.Sin(rad0) * r);
                V(cx + Mathf.Cos(rad1) * r, cy + Mathf.Sin(rad1) * r);
            }
            GL.End();
        }

        internal static void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            GL.Begin(GL.TRIANGLES);
            GL.Color(col);
            V(a.x, a.y);
            V(b.x, b.y);
            V(c.x, c.y);
            GL.End();
        }

        internal static void Diamond(float cx, float cy, float r, float t, Color c)
        {
            Line(cx, cy - r, cx + r, cy, t, c);
            Line(cx + r, cy, cx, cy + r, t, c);
            Line(cx, cy + r, cx - r, cy, t, c);
            Line(cx - r, cy, cx, cy - r, t, c);
        }

        internal static void InitFont(string[] names)
        {
            if (_fontInitialized) return;
            _fontInitialized = true;
            try
            {
                string[] osFonts = Font.GetOSInstalledFontNames();
                if (osFonts != null && osFonts.Length > 0 && names != null)
                {
                    var installed = new HashSet<string>(osFonts, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < names.Length; i++)
                    {
                        string candidate = names[i];
                        if (string.IsNullOrEmpty(candidate) || !installed.Contains(candidate))
                            continue;
                        Font f = Font.CreateDynamicFontFromOSFont(candidate, 32);
                        if (f != null)
                        {
                            _font = f;
                            _styles.Clear();
                            break;
                        }
                    }
                }
            }
            catch
            {
                _font = null;
            }
        }

        private static GUIStyle Style(int size, TextAnchor anchor, bool bold)
        {
            long key = (long)size * 100L + (long)((int)anchor * 2) + (bold ? 1 : 0);
            if (_styles.TryGetValue(key, out var style))
                return style;

            style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(6, Mathf.RoundToInt(size * S)),
                alignment = anchor,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = false,
                clipping = TextClipping.Clip,
                richText = false
            };
            if (_font != null) style.font = _font;

            _styles[key] = style;
            return style;
        }

        internal static void ResetStylesIfResized(float lastS)
        {
            if (!Mathf.Approximately(lastS, S))
                _styles.Clear();
        }

        internal static void Text(string s, float x, float y, int size, Color c, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false, bool shadow = true)
        {
            if (string.IsNullOrEmpty(s)) return;
            GUIStyle style = Style(size, anchor, bold);
            float px = x * S;
            float py = y * S;
            float rx;
            switch ((int)anchor)
            {
                case 0:
                case 3:
                case 6:
                    rx = px;
                    break;
                case 2:
                case 5:
                case 8:
                    rx = px - 2000f;
                    break;
                default:
                    rx = px - 1000f;
                    break;
            }

            float ry = ((int)anchor <= 2) ? py : (((int)anchor <= 5) ? (py - 200f) : (py - 400f));
            Rect rect = new Rect(rx, ry, 2000f, 400f);

            if (shadow)
            {
                style.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.75f);
                GUI.Label(new Rect(rect.x + 1.5f * S, rect.y + 1.5f * S, 2000f, 400f), new GUIContent(s), style);
            }

            style.normal.textColor = c;
            GUI.Label(rect, new GUIContent(s), style);
        }
    }
}
