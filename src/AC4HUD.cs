using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArmoredCore4NO
{
    public class AC4HUD : MonoBehaviour
    {
        public enum HudMode
        {
            Plus = 0,
            Classic = 1,
            Hidden = 2
        }

        private static ConfigEntry<KeyboardShortcut> _cfgCycleKey;
        private static ConfigEntry<KeyboardShortcut> _cfgCycleLockKey;
        private static ConfigEntry<string> _cfgColorScheme;
        private static float _cycleLockHoldSec;
        private static ConfigEntry<bool> _cfgScanlines;
        private static ConfigEntry<bool> _cfgShowControls;
        private static ConfigEntry<bool> _cfgShowRadar;
        private static ConfigEntry<float> _cfgRadarRange;

        public static HudMode Mode { get; private set; } = HudMode.Plus;

        private GUIStyle _boxStyle;
        private GUIStyle _txtGreen;
        private GUIStyle _txtAmber;
        private GUIStyle _txtSmall;
        private Texture2D _whiteTex;

        private static float _hitMarkerTimer;
        private static float _hitMarkerMaxDur = 0.20f;
        private static bool _hitMarkerHeavy;

        public static void NotifyHitMarker(bool heavyOrKill = false)
        {
            _hitMarkerMaxDur = heavyOrKill ? 0.28f : 0.18f;
            _hitMarkerTimer = _hitMarkerMaxDur;
            _hitMarkerHeavy = heavyOrKill;
        }

        internal static void DrawHitMarkerAtCenter(float cx, float cy)
        {
            if (_hitMarkerTimer <= 0f) return;
            float u = Mathf.Clamp01(_hitMarkerTimer / Mathf.Max(0.01f, _hitMarkerMaxDur));
            float expand = (1f - u) * (_hitMarkerHeavy ? 6f : 3.5f);
            float inner = (_hitMarkerHeavy ? 10f : 8f) + expand;
            float outer = (_hitMarkerHeavy ? 21f : 16f) + expand;
            float thick = _hitMarkerHeavy ? 2.6f : 2.0f;
            Color c = _hitMarkerHeavy
                ? new Color(1f, 0.36f, 0.18f, u)
                : new Color(1f, 0.94f, 0.72f, u);

            AC4HudDraw.Line(cx - outer, cy - outer, cx - inner, cy - inner, thick, c);
            AC4HudDraw.Line(cx + outer, cy - outer, cx + inner, cy - inner, thick, c);
            AC4HudDraw.Line(cx - outer, cy + outer, cx - inner, cy + inner, thick, c);
            AC4HudDraw.Line(cx + outer, cy + outer, cx + inner, cy + inner, thick, c);
        }

        public static void BindConfig(ConfigFile config)
        {
            if (config == null || _cfgCycleKey != null) return;
            _cfgCycleKey = config.Bind("HUD", "Cycle HUD key", new KeyboardShortcut(KeyCode.F5),
                "Cycles HUD mode: AC4 HUD Plus -> Classic HUD -> Hidden.");
            _cfgCycleLockKey = config.Bind("FCS", "Cycle Lock Key", new KeyboardShortcut(KeyCode.Y),
                "Cycles locked hostile target (Shift+Key cycles Arms Fort subparts; hold >= 0.48s resets to auto lock).");
            _cfgColorScheme = config.Bind("HUD", "Colour scheme", "Cyan",
                new ConfigDescription("Primary colour scheme for AC4 HUD Plus.",
                    new AcceptableValueList<string>("Cyan", "Green", "Amber", "White", "Red")));
            _cfgScanlines = config.Bind("HUD", "Scanlines", true,
                "Faint CRT scanlines and screen-edge brackets.");
            _cfgShowControls = config.Bind("HUD", "Show controls line", false,
                "Show the bottom controls reminder line in AC4 HUD Plus.");
            _cfgShowRadar = config.Bind("HUD Radar", "Show radar", true,
                "Show bottom-left radar scope in AC4 HUD Plus.");
            _cfgRadarRange = config.Bind("HUD Radar", "Radar range (m)", 4000f,
                new ConfigDescription("Radius of the radar scope in meters.",
                    new AcceptableValueRange<float>(1000f, 20000f)));
        }

        private static Color GetSchemeColor()
        {
            string name = _cfgColorScheme != null ? _cfgColorScheme.Value : "Cyan";
            return name switch
            {
                "Green" => new Color(0.45f, 1f, 0.55f),
                "Amber" => new Color(1f, 0.72f, 0.25f),
                "White" => new Color(0.92f, 0.95f, 1f),
                "Red"   => new Color(1f, 0.32f, 0.28f),
                _       => new Color(0.45f, 0.92f, 1f)
            };
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            Camera.onPreRender += OnCameraPreRender;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Camera.onPreRender -= OnCameraPreRender;
        }

        private static void OnBeginCameraRendering(ScriptableRenderContext _, Camera cam)
        {
            AC4HudPlus.CaptureRenderedCamera(cam);
        }

        private static void OnCameraPreRender(Camera cam)
        {
            AC4HudPlus.CaptureRenderedCamera(cam);
        }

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

        private static bool _loggedGuiErr;

        private void Update()
        {
            if (_hitMarkerTimer > 0f)
                _hitMarkerTimer = Mathf.Max(0f, _hitMarkerTimer - Time.unscaledDeltaTime);

            bool cyclePressed = _cfgCycleKey != null ? _cfgCycleKey.Value.IsDown() : Input.GetKeyDown(KeyCode.F5);
            if (cyclePressed && AC4Session.IsPiloting && !AC4GarageUI.IsOpen)
            {
                Mode = (HudMode)(((int)Mode + 1) % 3);
                AC4Session.SetToast($"HUD MODE: {Mode.ToString().ToUpperInvariant()}", 2.0f);
            }

            var res = AC4Session.PlayerResources;
            bool pilotingLive = AC4Session.IsPiloting && !AC4GarageUI.IsOpen && res != null && AC4Session.PlayerNext != null;
            bool lowAp = pilotingLive && res.currentAP > 0f && res.currentAP < res.maxAP * 0.25f;
            AC4SfxBank.SetLoop(gameObject, "hud_low_ap", "se_fe", 4, lowAp, targetVolume: 0.26f, pitch: 1.0f, fadeSpeed: 10f, is2D: true);

            if (pilotingLive && !AC4BossIntro.IsActive && _cfgCycleLockKey != null)
            {
                var fcs = AC4Session.PlayerFCS;
                if (fcs != null)
                {
                    bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    KeyCode lockKey = _cfgCycleLockKey.Value.MainKey;
                    bool pressed = _cfgCycleLockKey.Value.IsDown() ||
                        (shiftHeld && lockKey != KeyCode.None && Input.GetKeyDown(lockKey));
                    if (pressed)
                    {
                        _cycleLockHoldSec = 0f;
                        fcs.CycleLock();
                    }
                    else if (lockKey != KeyCode.None && Input.GetKey(lockKey) && _cycleLockHoldSec >= 0f)
                    {
                        _cycleLockHoldSec += Time.unscaledDeltaTime;
                        if (_cycleLockHoldSec >= 0.48f)
                        {
                            fcs.ResetManualLock();
                            _cycleLockHoldSec = -1f;
                        }
                    }
                    else if (lockKey == KeyCode.None || !Input.GetKey(lockKey))
                    {
                        _cycleLockHoldSec = 0f;
                    }
                }
            }
            else
            {
                _cycleLockHoldSec = 0f;
            }

            if (pilotingLive)
                AC4HudPlus.Tick(Time.unscaledDeltaTime);
            else
                AC4HudPlus.ResetPiloting();
        }

        private void OnGUI()
        {
            try
            {
                GUI.depth = -50;
                GUI.color = Color.white;
                EnsureStyles();
                AC4BossIntro.DrawBannerGUI();

                // Subtle unobtrusive corner prompt when not piloting / not in garage
                if (!AC4Session.IsPiloting && !AC4GarageUI.IsOpen)
                {
                    string toast = AC4Session.CurrentToast;
                    if (!string.IsNullOrEmpty(toast))
                    {
                        GUI.color = new Color(0f, 0.08f, 0.06f, 0.85f);
                        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 260, 44, 520, 30), _whiteTex);
                        GUI.color = Color.white;
                        GUI.Label(new Rect(Screen.width * 0.5f - 250, 49, 500, 24), toast, _txtAmber);
                    }

                    if (GameManager.gameState != GameState.Uninitialized)
                    {
                        if (AC4Catalog.Data == null || AC4Catalog.Data.parts == null || AC4Catalog.Data.parts.Count == 0)
                        {
                            GUI.color = new Color(0f, 0.05f, 0.04f, 0.72f);
                            GUI.DrawTexture(new Rect(14, Screen.height - 60, 770, 24), _whiteTex);
                            GUI.color = Color.white;
                            DrawShadowLabel(18, Screen.height - 56, 760, 24,
                                $"[AC4 NEXT ERROR] Missing Assets folder at {AC4Plugin.AssetsDir}",
                                _txtAmber);
                        }
                        if (GameManager.gameState == GameState.Menu)
                        {
                            GUI.backgroundColor = new Color(0.12f, 0.38f, 0.30f, 0.92f);
                            string btnTxt = $"  OPEN AC4 GARAGE [Shift+7]   |   NEXT: {AC4SaveData.Current?.activeLoadout?.name ?? "NEXT"}   |   AI: {AC4SaveData.Current?.difficulty}";
                            if (GUI.Button(new Rect(14, Screen.height - 40, 620, 28), btnTxt))
                                AC4GarageUI.Toggle();
                            GUI.backgroundColor = Color.white;
                        }
                        else
                        {
                            string promptLine = $"[AC4 NEXT] Shift+7: Garage   |   Shift+8: {(AC4Session.PlayerNext != null ? "Board" : "Deploy")} {AC4SaveData.Current?.activeLoadout?.name ?? "NEXT"}";
                            GUI.color = new Color(0f, 0.05f, 0.04f, 0.68f);
                            GUI.DrawTexture(new Rect(14, Screen.height - 34, 650, 24), _whiteTex);
                            GUI.color = Color.white;
                            DrawShadowLabel(18, Screen.height - 31, 640, 24, promptLine, _txtGreen);
                        }
                    }
                    return;
                }

                if (!AC4Session.IsPiloting || AC4GarageUI.IsOpen || AC4Session.PlayerNext == null) return;

                if (Mode == HudMode.Hidden)
                {
                    if (Event.current.type == EventType.Repaint)
                    {
                        AC4HudDraw.Frame();
                        DrawHitMarkerAtCenter(AC4HudDraw.W * 0.5f, AC4HudDraw.H * 0.5f);
                    }
                    string toastHidden = AC4Session.CurrentToast;
                    if (!string.IsNullOrEmpty(toastHidden))
                    {
                        GUI.color = new Color(0f, 0.08f, 0.06f, 0.85f);
                        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 260, 44, 520, 30), _whiteTex);
                        GUI.color = Color.white;
                        GUI.Label(new Rect(Screen.width * 0.5f - 250, 49, 500, 24), toastHidden, _txtAmber);
                    }
                    return;
                }

                if (Mode == HudMode.Plus)
                {
                    if (Event.current.type != EventType.Repaint) return;
                    AC4HudPlus.Render(new AC4HudPlus.Opts
                    {
                        Main = GetSchemeColor(),
                        Scanlines = _cfgScanlines == null || _cfgScanlines.Value,
                        Controls = _cfgShowControls != null && _cfgShowControls.Value,
                        Radar = _cfgShowRadar == null || _cfgShowRadar.Value,
                        RadarRange = _cfgRadarRange != null ? _cfgRadarRange.Value : 4000f
                    });
                    return;
                }

                // Classic fallback HUD (HUD MODE: CLASSIC)
                string toastClassic = AC4Session.CurrentToast;
                if (!string.IsNullOrEmpty(toastClassic))
                {
                    GUI.color = new Color(0f, 0.08f, 0.06f, 0.85f);
                    GUI.DrawTexture(new Rect(Screen.width * 0.5f - 260, 44, 520, 30), _whiteTex);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(Screen.width * 0.5f - 250, 49, 500, 24), toastClassic, _txtAmber);
                }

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

            // Speed, Mach, Alt, Flare & Boost Mode
            float spdMs = motor.velocity.magnitude;
            float kph = new Vector2(motor.velocity.x, motor.velocity.z).magnitude * 3.6f;
            float mach = spdMs / 340.3f;
            string mode = motor.isOveredBoosting ? "OVERED BOOST"
                        : motor.isQuickBoosting ? "QUICK BOOST"
                        : motor.boostActive ? "BOOST GLIDE" : "WALK";
            string flareTxt = res.flareCooldown <= 0f
                ? $"FLARE {(res.autoFlareEnabled ? "AUTO" : "RDY")} [V]"
                : $"FLARE {res.flareCooldown:F1}s";
            GUI.Label(new Rect(28, 94, 590, 22), $"SPD {kph:F0} km/h (M {mach:F2})   |   MODE: {mode}   |   AA: {(res.aaCooldown <= 0f && !res.paBroken ? "READY [X]" : $"{res.aaCooldown:F1}s")}   |   {flareTxt}", _txtGreen);

            // Center AC4 Dual FCS Sight Box & Target Brackets
            float cx = sw * 0.5f, cy = sh * 0.5f;
            float boxW = 240f, boxH = 180f;
            DrawFrame(cx - boxW * 0.5f, cy - boxH * 0.5f, boxW, boxH, fcs?.primaryTarget != null ? hudWarn : hudG);
            DrawLineRect(cx - 10, cy, 20, 1, hudG);
            DrawLineRect(cx, cy - 10, 1, 20, hudG);
            if (Event.current.type == EventType.Repaint)
            {
                AC4HudDraw.Frame();
                DrawHitMarkerAtCenter(AC4HudDraw.W * 0.5f, AC4HudDraw.H * 0.5f);
            }

            var cam = AC4Camera.MainCam;
            if (fcs != null && cam != null)
            {
                if (fcs.primaryTarget != null)
                {
                    string subLabel = fcs.PrimarySubPart != null ? $" :: {fcs.PrimarySubPart.DisplayName}" : "";
                    GUI.Label(new Rect(cx - 140, cy + boxH * 0.5f + 8, 340, 24), $"LOCK [{fcs.primaryTarget.name}{subLabel}]  {fcs.primaryDist:F0}m  [Y]", _txtAmber);
                }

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
            GUI.DrawTexture(new Rect(22, sh - 34, 980, 22), _whiteTex);
            GUI.color = Color.white;
            DrawShadowLabel(28, sh - 32, 1060, 22, "WASD Move | Space Ascend | Shift QB | G Boost | B OveredBoost | X AssaultArmor | Y Cycle Lock | V Flares (C Auto) | K Unstuck | Shift+7 Garage | Shift+8 Exit", _txtSmall);
            }
            catch (Exception ex)
            {
                if (!_loggedGuiErr)
                {
                    _loggedGuiErr = true;
                    AC4Plugin.Log?.LogError($"AC4HUD.OnGUI error: {ex}");
                }
            }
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
