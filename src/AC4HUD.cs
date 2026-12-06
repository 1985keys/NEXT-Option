using System;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4HUD : MonoBehaviour
    {
        private GUIStyle _boxStyle;
        private GUIStyle _txtGreen;
        private GUIStyle _txtAmber;
        private GUIStyle _txtSmall;
        private Texture2D _whiteTex;

        private void EnsureStyles()
        {
            if (_whiteTex != null) return;
            _whiteTex = Texture2D.whiteTexture;
            _txtGreen = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _txtGreen.normal.textColor = new Color(0.45f, 1f, 0.68f);
            _txtAmber = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _txtAmber.normal.textColor = new Color(1f, 0.78f, 0.25f);
            _txtSmall = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            _txtSmall.normal.textColor = new Color(0.82f, 0.95f, 0.88f);
            _boxStyle = new GUIStyle(GUI.skin.box);
        }

        private void OnGUI()
        {
            GUI.depth = -50;
            EnsureStyles();

            string toast = AC4Session.CurrentToast;
            if (!string.IsNullOrEmpty(toast))
            {
                GUI.color = new Color(0f, 0.08f, 0.06f, 0.85f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 260, 44, 520, 30), _whiteTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(Screen.width * 0.5f - 250, 49, 500, 24), toast, _txtAmber);
            }

            // Subtle unobtrusive corner prompt when not in garage (no bulky button bar)
            if (!AC4Session.IsPiloting && !AC4GarageUI.IsOpen)
            {
                if (GameManager.gameState != GameState.Uninitialized)
                {
                    string f9Label = AC4Session.PlayerNext != null ? "Board" : "Deploy";
                    DrawShadowLabel(18, Screen.height - 32, 620, 24,
                        $"[AC4 NEXT] F8 / Home: Garage   |   F9 / Ins: {f9Label} {AC4SaveData.Current?.activeLoadout?.name ?? "NEXT"}",
                        _txtGreen);
                }
                return;
            }

            if (!AC4Session.IsPiloting || AC4GarageUI.IsOpen || AC4Session.PlayerNext == null) return;

            var res = AC4Session.PlayerResources;
            var motor = AC4Session.PlayerMotor;
            var fcs = AC4Session.PlayerFCS;
            var wep = AC4Session.PlayerWeapons;
            if (res == null || motor == null) return;

            float sw = Screen.width, sh = Screen.height;
            Color hudG = new Color(0.35f, 1f, 0.65f, 0.9f);
            Color hudC = new Color(0.35f, 0.88f, 1f, 0.9f);
            Color hudWarn = new Color(1f, 0.35f, 0.25f, 0.95f);

            // Top-Left: AP & Primal Armor & EN Gauges (classic AC4 curved/stacked aesthetic)
            DrawBar(28, 28, 270, 18, res.currentAP / res.maxAP, new Color(0.45f, 1f, 0.62f), $"AP  {res.currentAP:F0} / {res.maxAP:F0}");
            DrawBar(28, 52, 270, 14, res.paBroken ? 0f : res.currentPA / res.maxPA,
                res.paBroken ? hudWarn : hudC,
                res.paBroken ? $"PA BROKEN ({res.paBreakCooldown:F1}s)" : $"PRIMAL ARMOR  {res.currentPA:F0}");
            DrawBar(28, 72, 270, 14, res.currentEN / res.maxEN, new Color(1f, 0.85f, 0.28f), $"EN  {res.currentEN:F0}");

            // Speed, Alt & Boost Mode
            float kph = new Vector2(motor.velocity.x, motor.velocity.z).magnitude * 3.6f;
            string mode = motor.isOveredBoosting ? "OVERED BOOST"
                        : motor.isQuickBoosting ? "QUICK BOOST"
                        : motor.boostActive ? "BOOST GLIDE" : "WALK";
            GUI.Label(new Rect(28, 94, 300, 22), $"SPD {kph:F0} km/h   |   MODE: {mode}   |   AA: {(res.aaCooldown <= 0f && !res.paBroken ? "READY [X]" : $"{res.aaCooldown:F1}s")}", _txtGreen);

            // Center AC4 Dual FCS Sight Box & Target Brackets
            float cx = sw * 0.5f, cy = sh * 0.5f;
            float boxW = 240f, boxH = 180f;
            DrawFrame(cx - boxW * 0.5f, cy - boxH * 0.5f, boxW, boxH, fcs?.primaryTarget != null ? hudWarn : hudG);
            DrawLineRect(cx - 10, cy, 20, 1, hudG);
            DrawLineRect(cx, cy - 10, 1, 20, hudG);

            var cam = AC4Camera.MainCam;
            if (fcs != null && cam != null)
            {
                if (fcs.primaryTarget != null)
                    GUI.Label(new Rect(cx - 100, cy + boxH * 0.5f + 8, 220, 24), $"LOCK [{fcs.primaryTarget.name}]  {fcs.primaryDist:F0}m", _txtAmber);

                foreach (var u in fcs.lockedTargets)
                {
                    if (u == null) continue;
                    Vector3 sp = cam.WorldToScreenPoint(u.transform.position + Vector3.up * 2f);
                    if (sp.z > 0f)
                    {
                        float sy = sh - sp.y;
                        DrawFrame(sp.x - 16, sy - 16, 32, 32, u == fcs.primaryTarget ? hudWarn : hudC);
                    }
                }
            }

            // Bottom-Right: Weapon Slots & Hatch / Ammo Status
            if (wep != null)
            {
                float wy = sh - 165f;
                DrawWeaponLine(sw - 310, wy, "R-ARM [LMB]", wep.slotArmR);
                DrawWeaponLine(sw - 310, wy + 26, "L-ARM [RMB]", wep.slotArmL);
                DrawWeaponLine(sw - 310, wy + 52, "R-BACK [Q/1]", wep.slotBackR);
                DrawWeaponLine(sw - 310, wy + 78, "L-BACK [E/2]", wep.slotBackL);
                DrawWeaponLine(sw - 310, wy + 104, "SHOULDER [R/3]", wep.slotShoulder);
            }

            // Bottom-Left: Controls reminder
            GUI.color = new Color(0f, 0.05f, 0.04f, 0.65f);
            GUI.DrawTexture(new Rect(22, sh - 34, 800, 22), _whiteTex);
            GUI.color = Color.white;
            DrawShadowLabel(28, sh - 32, 790, 22, "WASD Move | Space Ascend | Shift QuickBoost | G Boost | B OveredBoost | X AssaultArmor | K Unstuck | F8 Garage | F9 Exit", _txtSmall);
        }

        private void DrawShadowLabel(float x, float y, float w, float h, string text, GUIStyle style)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(x + 1, y + 1, w, h), text, style);
            style.normal.textColor = old;
            GUI.Label(new Rect(x, y, w, h), text, style);
        }

        private void DrawBar(float x, float y, float w, float h, float pct, Color fill, string label)
        {
            GUI.color = new Color(0f, 0.05f, 0.04f, 0.82f);
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);
            GUI.color = fill * 0.72f;
            GUI.DrawTexture(new Rect(x + 1, y + 1, Mathf.Max(0f, (w - 2) * Mathf.Clamp01(pct)), h - 2), _whiteTex);
            GUI.color = Color.white;
            DrawShadowLabel(x + 6, y - 1, w - 8, h + 4, label, _txtSmall);
        }

        private void DrawWeaponLine(float x, float y, string keyTag, AC4WeaponSlotState st)
        {
            GUI.color = new Color(0f, 0.06f, 0.05f, 0.72f);
            GUI.DrawTexture(new Rect(x, y, 290, 22), _whiteTex);
            GUI.color = Color.white;
            if (st == null || st.part == null)
            {
                GUI.Label(new Rect(x + 6, y + 2, 280, 20), $"{keyTag}: -- NONE --", _txtSmall);
                return;
            }
            string status = st.magReloadTimer > 0f ? "RELOAD" : (st.ammo <= 0 ? "EMPTY" : $"{st.ammo}");
            GUI.Label(new Rect(x + 6, y + 2, 280, 20), $"{keyTag}: {st.part.name}   [{status}]", st.ammo > 0 ? _txtGreen : _txtAmber);
        }

        private void DrawFrame(float x, float y, float w, float h, Color col)
        {
            DrawLineRect(x, y, w, 1.5f, col);
            DrawLineRect(x, y + h - 1.5f, w, 1.5f, col);
            DrawLineRect(x, y, 1.5f, h, col);
            DrawLineRect(x + w - 1.5f, y, 1.5f, h, col);
        }

        private void DrawLineRect(float x, float y, float w, float h, Color col)
        {
            GUI.color = col;
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);
            GUI.color = Color.white;
        }
    }
}
