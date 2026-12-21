using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Native Armored Core 4 / For Answer styled tactical HUD (integrated from AC4HudPlus).
    /// Features dynamic AP/EN/PA arcs, speed & altitude tapes, heading ribbon, FCS lock progress
    /// brackets, radar scope with hostile/ally IFF blips, combat telemetry log, and CRT scanlines.
    /// </summary>
    internal static class AC4HudPlus
    {
        internal struct Opts
        {
            public Color Main;
            public bool Scanlines;
            public bool Controls;
            public bool Radar;
            public float RadarRange;
        }

        private static readonly Color Warn = new Color(1f, 0.7f, 0.15f);
        private static readonly Color Danger = new Color(1f, 0.22f, 0.2f);
        private static readonly string[] FontCandidates = new string[4] { "Agency FB", "Bahnschrift", "Consolas", "Arial" };
        private static readonly string[] StatusLabels = new string[5] { "BOOST", "Q.BOOST", "OVERED", "GROUND", "A.ARMOR" };

        private static float _lastAP = -1f;
        private static float _dmgFlash;
        private static float _apShown;
        private static float _enShown;
        private static float _paShown;
        private static float _sweep;
        private static float _unitScan;
        private static float _clock;
        private static float _bootT;
        private static bool _wasPaBroken;
        private static string _cachedRawName;
        private static string _cachedUpperName = "NEXT";

        private struct RadarUnitEntry
        {
            public Unit unit;
            public bool hostile;
            public bool isAircraft;
        }

        private static readonly List<RadarUnitEntry> _units = new List<RadarUnitEntry>(128);
        private static readonly List<Unit> _radarScanScratch = new List<Unit>(128);
        private static readonly List<string> _log = new List<string>(8);

        private static float _lastS = -1f;
        private static bool _wasPiloting;

        private static Matrix4x4 _renderedVP;
        private static Rect _renderedRect;
        private static int _renderedFrame = -1;
        private static Camera _renderedCam;

        private static float Blink(float hz) => (Mathf.Repeat(Time.unscaledTime * hz, 1f) < 0.5f) ? 1f : 0.25f;

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        internal static void ResetPiloting()
        {
            _wasPiloting = false;
        }

        internal static void Tick(float dt)
        {
            var res = AC4Session.PlayerResources;
            if (res == null) return;

            if (!_wasPiloting)
            {
                _bootT = 0f;
                _clock = 0f;
                _lastAP = res.currentAP;
                _apShown = res.currentAP;
                _enShown = res.currentEN;
                _paShown = res.currentPA;
                _dmgFlash = 0f;
                _wasPaBroken = res.paBroken;
                _unitScan = 0f;
                _log.Clear();
                Push("NEXT SYSTEM BOOT");
                Push("COMBAT MODE ENGAGED");
                _wasPiloting = true;
            }

            _bootT += dt;
            _clock += dt;
            _sweep = Mathf.Repeat(_sweep + dt * 120f, 360f);

            if (_lastAP >= 0f && res.currentAP < _lastAP - 0.5f)
            {
                _dmgFlash = 1f;
                Push($"DAMAGE  -{_lastAP - res.currentAP:F0} AP");
            }
            _lastAP = res.currentAP;
            _dmgFlash = Mathf.Max(0f, _dmgFlash - dt * 2.5f);

            if (res.paBroken && !_wasPaBroken)
                Push("PRIMAL ARMOR DEPLETED");
            else if (!res.paBroken && _wasPaBroken)
                Push("PRIMAL ARMOR RESTORED");
            _wasPaBroken = res.paBroken;

            _apShown = Mathf.Lerp(_apShown, res.currentAP, 1f - Mathf.Exp(-dt * 12f));
            _enShown = Mathf.Lerp(_enShown, res.currentEN, 1f - Mathf.Exp(-dt * 15f));
            _paShown = Mathf.Lerp(_paShown, res.currentPA, 1f - Mathf.Exp(-dt * 10f));

            _unitScan -= dt;
            if (_unitScan <= 0f)
            {
                _unitScan = 0.5f;
                _units.Clear();
                var playerUnit = AC4Session.PlayerUnit;
                List<Unit> pool = UnitRegistry.allUnits;
                if (NetworkSceneSingleton<LevelInfo>.i != null && playerUnit != null)
                {
                    BattlefieldGrid.GetUnitsInRangeNonAlloc(playerUnit.GlobalPosition(), 22000f, _radarScanScratch);
                    pool = _radarScanScratch;
                }
                if (pool != null)
                {
                    for (int i = 0; i < pool.Count; i++)
                    {
                        Unit u = pool[i];
                        if (u != null && !(u is Missile) && !(u is PilotDismounted) && u.gameObject.activeInHierarchy && !u.disabled && !u.Networkdisabled &&
                            u.unitState != Unit.UnitState.Destroyed && u != playerUnit)
                        {
                            bool isHostile = AC4Session.IsTargetableHostile(u);
                            bool isAlly = !isHostile && AC4Session.IsSelfOrAlly(u);
                            if (isHostile || isAlly)
                            {
                                _units.Add(new RadarUnitEntry
                                {
                                    unit = u,
                                    hostile = isHostile,
                                    isAircraft = u is Aircraft
                                });
                            }
                        }
                    }
                    if (pool == _radarScanScratch) _radarScanScratch.Clear();
                }
                for (int i = 0; i < AC4ArmsFortUnit.ActiveAFs.Count; i++)
                {
                    var af = AC4ArmsFortUnit.ActiveAFs[i];
                    if (af == null || !af.gameObject.activeInHierarchy || af.disabled || af.Networkdisabled || af.unitState == Unit.UnitState.Destroyed)
                        continue;
                    bool dup = false;
                    for (int k = 0; k < _units.Count; k++) { if (_units[k].unit == af) { dup = true; break; } }
                    if (dup) continue;
                    bool isHostile = AC4Session.IsTargetableHostile(af);
                    bool isAlly = !isHostile && AC4Session.IsSelfOrAlly(af);
                    if (isHostile || isAlly)
                        _units.Add(new RadarUnitEntry { unit = af, hostile = isHostile, isAircraft = af.Def != null && af.Def.CruiseAlt > 10f });
                }
            }
        }

        internal static void Push(string line)
        {
            _log.Add(TimeStamp() + "  " + line);
            while (_log.Count > 6)
                _log.RemoveAt(0);
        }

        private static string TimeStamp()
        {
            TimeSpan span = TimeSpan.FromSeconds(_clock);
            return $"{(int)span.TotalMinutes:00}:{span.Seconds:00}.{span.Milliseconds / 10:00}";
        }

        internal static void CaptureRenderedCamera(Camera cam)
        {
            if (cam == null) return;
            Camera main = AC4Camera.MainCam ?? Camera.main;
            if (main == null || cam != main) return;

            _renderedVP = cam.projectionMatrix * cam.worldToCameraMatrix;
            _renderedRect = cam.pixelRect;
            _renderedFrame = Time.frameCount;
            _renderedCam = cam;
        }

        internal static void Render(Opts o)
        {
            AC4HudDraw.Frame();
            AC4HudDraw.ResetStylesIfResized(_lastS);
            _lastS = AC4HudDraw.S;
            AC4HudDraw.InitFont(FontCandidates);

            var res = AC4Session.PlayerResources;
            var specs = AC4Session.PlayerSpecs;
            var motor = AC4Session.PlayerMotor;
            var fcs = AC4Session.PlayerFCS;
            var wep = AC4Session.PlayerWeapons;
            if (res == null) return;

            Camera main = AC4Camera.MainCam ?? Camera.main;

            float w = AC4HudDraw.W;
            const float h = AC4HudDraw.H;
            float cx = w * 0.5f;
            float cy = h * 0.5f;

            Color mainCol = o.Main;
            Color dimCol = A(mainCol, 0.35f);
            float bootAlpha = Mathf.Clamp01(_bootT / 0.8f);
            if (bootAlpha < 1f)
            {
                mainCol = A(mainCol, bootAlpha);
                dimCol = A(dimCol, bootAlpha);
            }

            float apFrac = res.maxAP > 0f ? Mathf.Clamp01(res.currentAP / res.maxAP) : 0f;
            float enFrac = res.maxEN > 0f ? Mathf.Clamp01(_enShown / res.maxEN) : 0f;
            float paFrac = res.maxPA > 0f ? Mathf.Clamp01(_paShown / res.maxPA) : 0f;

            Color apCol = (apFrac < 0.25f) ? Danger : (apFrac < 0.5f ? Warn : mainCol);

            float speedKph = motor != null ? motor.velocity.magnitude * 3.6f : 0f;
            float altM = motor != null ? motor.AltAboveGround : 0f;

            float heading = 0f;
            if (main != null)
            {
                Vector3 fwd = main.transform.forward;
                heading = Mathf.Repeat(Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 360f);
            }

            bool[] statusFlags = new bool[5]
            {
                motor != null && motor.boostActive,
                motor != null && motor.isQuickBoosting,
                motor != null && (motor.isOveredBoosting || motor.obChargeTimer > 0f),
                motor != null && motor.isGrounded,
                res.aaCooldown <= 0f && !res.paBroken
            };

            if (!AC4HudDraw.BeginShapes()) return;
            try
            {
                if (o.Scanlines)
                {
                    for (float sy = 0f; sy < h; sy += 3f)
                        AC4HudDraw.Rect(0f, sy, w, 1f, new Color(0f, 0f, 0f, 0.07f));
                    AC4HudDraw.Brackets(18f, 18f, w - 36f, h - 36f, 70f, 2f, A(mainCol, 0.5f));
                }

                if (_dmgFlash > 0f)
                {
                    Color fEdge = new Color(1f, 0.1f, 0.05f, 0.35f * _dmgFlash);
                    Color fZero = new Color(1f, 0.1f, 0.05f, 0f);
                    AC4HudDraw.RectGrad(0f, 0f, 160f, h, fEdge, fZero);
                    AC4HudDraw.RectGrad(w - 160f, 0f, 160f, h, fZero, fEdge);
                }

                // Compass bar
                const float compW = 640f;
                float compX = cx - compW * 0.5f;
                const float compY = 34f;
                AC4HudDraw.Rect(compX, compY, compW, 30f, new Color(0f, 0.05f, 0.08f, 0.35f * bootAlpha));
                AC4HudDraw.Rect(compX, compY + 30f, compW, 1.5f, dimCol);
                for (int i = -60; i <= 60; i += 5)
                {
                    float tickDeg = Mathf.Floor(heading / 5f) * 5f + i;
                    float tx = cx + (tickDeg - heading) * (compW / 120f);
                    if (tx < compX || tx > compX + compW) continue;
                    bool major = Mathf.Repeat(tickDeg, 30f) < 0.01f || Mathf.Repeat(tickDeg, 30f) > 29.99f;
                    AC4HudDraw.Rect(tx - 0.75f, compY + (major ? 14f : 22f), 1.5f, major ? 16f : 8f, major ? mainCol : dimCol);
                }
                AC4HudDraw.Tri(new Vector2(cx, compY + 33f), new Vector2(cx - 7f, compY + 44f), new Vector2(cx + 7f, compY + 44f), mainCol);

                // Segmented AP gauge
                const float apBarW = 440f;
                float apBarX = cx - apBarW * 0.5f;
                const float apBarY = 166f;
                const int segCount = 44;
                float segW = apBarW / segCount;
                for (int j = 0; j < segCount; j++)
                {
                    bool filled = ((j + 0.5f) / segCount) <= apFrac;
                    AC4HudDraw.Rect(apBarX + j * segW + 1f, apBarY, segW - 2f, 9f, filled ? apCol : A(dimCol, 0.5f));
                }
                AC4HudDraw.Rect(apBarX - 12f, apBarY - 52f, 2f, 64f, dimCol);
                AC4HudDraw.Rect(apBarX + apBarW + 10f, apBarY - 52f, 2f, 64f, dimCol);

                // Center FCS reticle brackets & crosshair
                const float boxW = 300f;
                const float boxH = 210f;
                AC4HudDraw.Brackets(cx - boxW * 0.5f, cy - boxH * 0.5f, boxW, boxH, 26f, 2f, A(mainCol, 0.8f));

                // Second-stage Quick Boost timing flash arc right under reticle
                if (motor != null && motor.secondStageWindow > 0.01f && motor.secondStageWindow < 0.22f)
                {
                    float qbPulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 36f);
                    Color qbCol = new Color(1f, 0.62f, 0.18f, 0.85f * qbPulse);
                    AC4HudDraw.Rect(cx - 48f, cy + boxH * 0.5f + 10f, 96f, 4f, qbCol);
                }

                // VOB / Kojima Contamination edge warnings
                if (motor != null && motor.isVobActive)
                {
                    float vobFrac = Mathf.Clamp01(motor.vobTimer / Mathf.Max(0.1f, motor.vobMaxDuration));
                    AC4HudDraw.Rect(cx - 120f, 198f, 240f * vobFrac, 5f, new Color(0.35f, 0.92f, 1f, 0.90f));
                }
                if (AC4KojimaZone.PlayerInsideZone)
                {
                    Color kEdge = new Color(0.15f, 1f, 0.55f, 0.22f * Blink(4f));
                    Color kZero = new Color(0.15f, 1f, 0.55f, 0f);
                    AC4HudDraw.RectGrad(0f, 0f, 120f, h, kEdge, kZero);
                    AC4HudDraw.RectGrad(w - 120f, 0f, 120f, h, kZero, kEdge);
                }
                AC4HudDraw.Rect(cx - 14f, cy - 0.75f, 9f, 1.5f, mainCol);
                AC4HudDraw.Rect(cx + 5f, cy - 0.75f, 9f, 1.5f, mainCol);
                AC4HudDraw.Rect(cx - 0.75f, cy - 14f, 1.5f, 9f, mainCol);
                AC4HudDraw.Rect(cx - 0.75f, cy + 5f, 1.5f, 9f, mainCol);
                AC4HudDraw.Disc(cx, cy, 1.8f, mainCol, 12);
                AC4HUD.DrawHitMarkerAtCenter(cx, cy);
                for (int k = 1; k < 6; k++)
                {
                    float ty = cy - boxH * 0.5f + k * (boxH / 6f);
                    AC4HudDraw.Rect(cx - boxW * 0.5f - 8f, ty, 6f, 1.5f, dimCol);
                    AC4HudDraw.Rect(cx + boxW * 0.5f + 2f, ty, 6f, 1.5f, dimCol);
                }

                // EN & PA radial arcs
                const float arcR = 205f;
                AC4HudDraw.Arc(cx, cy, arcR, 5f, 130f, 230f, A(dimCol, 0.6f));
                Color enCol = enFrac < 0.2f ? A(Danger, Blink(4f)) : mainCol;
                AC4HudDraw.Arc(cx, cy, arcR, 5f, 230f - 100f * enFrac, 230f, enCol);
                AC4HudDraw.Arc(cx, cy, arcR + 9f, 1.5f, 130f, 230f, dimCol);

                AC4HudDraw.Arc(cx, cy, arcR, 5f, -50f, 50f, A(dimCol, 0.6f));
                Color paCol = res.paBroken ? A(Danger, Blink(3f)) : new Color(0.55f, 0.85f, 1f, mainCol.a);
                AC4HudDraw.Arc(cx, cy, arcR, 5f, 50f - 100f * paFrac, 50f, paCol);
                AC4HudDraw.Arc(cx, cy, arcR + 9f, 1.5f, -50f, 50f, dimCol);

                // Screen-projected hostile markers and FCS locks
                if (fcs != null && main != null)
                {
                    var lockedTargets = fcs.lockedTargets;
                    for (int i = 0; i < _units.Count; i++)
                    {
                        var entry = _units[i];
                        Unit unit = entry.unit;
                        if (unit == null || !entry.hostile) continue;
                        if (lockedTargets != null && lockedTargets.Contains(unit)) continue;
                        Vector3 delta = unit.transform.position - main.transform.position;
                        if (delta.sqrMagnitude > 81000000f) continue; // > 9 km
                        if (Project(main, AC4FCS.GetTargetAimPoint(unit), out Vector2 sp))
                            AC4HudDraw.Diamond(sp.x, sp.y, 7f, 1.5f, A(Danger, 0.75f));
                    }

                    if (lockedTargets != null)
                    {
                        for (int i = 0; i < lockedTargets.Count; i++)
                        {
                            Unit locked = lockedTargets[i];
                            if (locked == null) continue;
                            if (!Project(main, AC4FCS.GetTargetAimPoint(locked), out Vector2 sp)) continue;
                            bool isPrimary = locked == fcs.primaryTarget;
                            float size = isPrimary ? 46f : 34f;
                            AC4HudDraw.Brackets(sp.x - size * 0.5f, sp.y - size * 0.5f, size, size, 10f, 2f, isPrimary ? Danger : Warn);
                            if (isPrimary)
                            {
                                float prog = LockProgress(fcs, specs);
                                float spin = Time.unscaledTime * 90f;
                                AC4HudDraw.Arc(sp.x, sp.y, 38f, 2f, spin, spin + 360f * prog, prog >= 1f ? Danger : Warn, 40);
                                AC4HudDraw.Arc(sp.x, sp.y, 44f, 1f, -spin, -spin + 60f, A(Danger, 0.6f), 10);
                                AC4HudDraw.Arc(sp.x, sp.y, 44f, 1f, -spin + 180f, -spin + 240f, A(Danger, 0.6f), 10);
                            }
                        }
                    }
                }

                // Speed & Altitude tapes
                Tape(cx - 420f, cy, speedKph, 50f, mainCol, dimCol, left: true);
                Tape(cx + 420f, cy, altM, 25f, mainCol, dimCol, left: false);

                // Sub-reticle mode pills
                float pillY = cy + 250f;
                const float pillW = 96f;
                const float pillGap = 8f;
                float pillsTotalW = StatusLabels.Length * pillW + (StatusLabels.Length - 1) * pillGap;
                for (int l = 0; l < StatusLabels.Length; l++)
                {
                    float px = cx - pillsTotalW * 0.5f + l * (pillW + pillGap);
                    AC4HudDraw.Rect(px, pillY, pillW, 22f, statusFlags[l] ? A(mainCol, 0.85f) : new Color(0f, 0.04f, 0.06f, 0.45f * bootAlpha));
                    AC4HudDraw.Box(px, pillY, pillW, 22f, 1.5f, statusFlags[l] ? mainCol : dimCol);
                }

                if (res.aaCooldown > 0f)
                {
                    float aaX = cx - pillsTotalW * 0.5f + 4f * (pillW + pillGap);
                    float aaReadyFrac = 1f - Mathf.Clamp01(res.aaCooldown / Mathf.Max(0.01f, AC4Resources.AACooldownMax));
                    AC4HudDraw.Rect(aaX, pillY + 22f, pillW * aaReadyFrac, 3f, Warn);
                }

                if (motor != null && motor.obChargeTimer > 0f && !motor.isOveredBoosting)
                {
                    float obFrac = Mathf.Clamp01(motor.obChargeTimer);
                    AC4HudDraw.Rect(cx - 160f, cy + 160f, 320f, 6f, A(dimCol, 0.6f));
                    AC4HudDraw.Rect(cx - 160f, cy + 160f, 320f * obFrac, 6f, Warn);
                }

                // Weapons panel shapes
                if (wep != null)
                {
                    float wx = w - 470f;
                    float wy = h - 300f;
                    WeaponShapes(wx, wy + 0f, wep.slotArmR, mainCol, dimCol);
                    WeaponShapes(wx, wy + 52f, wep.slotArmL, mainCol, dimCol);
                    WeaponShapes(wx, wy + 104f, wep.slotBackR, mainCol, dimCol);
                    WeaponShapes(wx, wy + 156f, wep.slotBackL, mainCol, dimCol);
                    WeaponShapes(wx, wy + 208f, wep.slotShoulder, mainCol, dimCol);
                }

                // Radar scope
                if (o.Radar && main != null)
                    RadarShapes(150f, h - 175f, 120f, o.RadarRange, heading, mainCol, dimCol);

                // Warning box background
                if (CurrentWarning(res, specs, apFrac, enFrac) != null)
                {
                    float pulse = Blink(2.5f);
                    AC4HudDraw.Rect(cx - 230f, 214f, 460f, 34f, new Color(0.35f, 0.02f, 0.02f, 0.55f * pulse));
                    AC4HudDraw.Box(cx - 230f, 214f, 460f, 34f, 2f, A(Danger, pulse));
                }
            }
            finally
            {
                AC4HudDraw.EndShapes();
            }

            // Text pass (must run after EndShapes)
            const float compWText = 640f;
            float compXText = cx - compWText * 0.5f;
            const float compYText = 34f;
            for (int m = -60; m <= 60; m += 30)
            {
                float hDeg = Mathf.Floor(heading / 30f) * 30f + m;
                float hx = cx + (hDeg - heading) * (compWText / 120f);
                if (hx >= compXText + 10f && hx <= compXText + compWText - 10f)
                    AC4HudDraw.Text(HeadingLabel(hDeg), hx, compYText + 2f, 15, mainCol, TextAnchor.UpperCenter, bold: true);
            }
            AC4HudDraw.Text($"HDG {heading:000}", compXText + compWText + 14f, compYText + 15f, 17, mainCol, TextAnchor.MiddleLeft, bold: true);

            AC4HudDraw.Text("AP", cx - 220f, 128f, 18, A(mainCol, 0.8f), TextAnchor.LowerLeft, bold: true);
            AC4HudDraw.Text($"{_apShown:00000}", cx, 158f, 50, apCol, TextAnchor.LowerCenter, bold: true);
            AC4HudDraw.Text($"/ {res.maxAP:0}", cx + 220f, 158f, 16, A(mainCol, 0.7f), TextAnchor.LowerRight);

            const float arcTextR = 205f;
            AC4HudDraw.Text("EN", cx - arcTextR - 30f, cy - 92f, 16, mainCol, TextAnchor.MiddleRight, bold: true);
            AC4HudDraw.Text($"{_enShown:0}", cx - arcTextR - 30f, cy + 92f, 16, enFrac < 0.2f ? Danger : mainCol, TextAnchor.MiddleRight, bold: true);
            AC4HudDraw.Text("PA", cx + arcTextR + 30f, cy - 92f, 16, mainCol, TextAnchor.MiddleLeft, bold: true);
            AC4HudDraw.Text(res.paBroken ? $"BROKEN {res.paBreakCooldown:F1}" : $"{_paShown:0}",
                cx + arcTextR + 30f, cy + 92f, 16, res.paBroken ? Danger : mainCol, TextAnchor.MiddleLeft, bold: true);

            float mach = speedKph / (3.6f * 340.3f);
            AC4HudDraw.Text("SPD km/h", cx - 420f, cy - 118f, 14, A(mainCol, 0.75f), TextAnchor.LowerCenter);
            AC4HudDraw.Text($"{speedKph:0}", cx - 420f, cy, 26, mainCol, TextAnchor.MiddleCenter, bold: true);
            AC4HudDraw.Text($"M {mach:F2}", cx - 420f, cy + 28f, 14, mach >= 1.0f ? Warn : A(mainCol, 0.72f), TextAnchor.UpperCenter, bold: mach >= 1.0f);
            AC4HudDraw.Text("ALT m", cx + 420f, cy - 118f, 14, A(mainCol, 0.75f), TextAnchor.LowerCenter);
            AC4HudDraw.Text($"{altM:0}", cx + 420f, cy, 26, mainCol, TextAnchor.MiddleCenter, bold: true);

            const float pillWText = 96f;
            const float pillGapText = 8f;
            float pillsTotalWText = StatusLabels.Length * pillWText + (StatusLabels.Length - 1) * pillGapText;
            for (int n = 0; n < StatusLabels.Length; n++)
            {
                float px = cx - pillsTotalWText * 0.5f + n * (pillWText + pillGapText) + pillWText * 0.5f;
                Color labelCol = statusFlags[n] ? new Color(0f, 0.08f, 0.1f, mainCol.a) : dimCol;
                AC4HudDraw.Text(StatusLabels[n], px, cy + 261f, 14, labelCol, TextAnchor.MiddleCenter, bold: true, shadow: false);
            }

            if (motor != null && motor.obChargeTimer > 0f && !motor.isOveredBoosting)
                AC4HudDraw.Text("OVERED BOOST  CHARGING", cx, cy + 150f, 16, A(Warn, Blink(6f)), TextAnchor.LowerCenter, bold: true);
            if (motor != null && motor.isOveredBoosting)
                AC4HudDraw.Text("OVERED BOOST", cx, cy + 150f, 22, A(Warn, Blink(4f)), TextAnchor.LowerCenter, bold: true);

            if (fcs != null)
            {
                int lockCount = fcs.lockedTargets?.Count ?? 0;
                int lockMax = specs?.lockMax ?? 0;
                AC4HudDraw.Text($"LOCK {lockCount}/{Mathf.Max(lockMax, 1)} [Y]", cx - 150f, cy + 112f, 14, A(mainCol, 0.85f), TextAnchor.UpperLeft, bold: true);

                Unit primary = fcs.primaryTarget;
                if (primary != null)
                {
                    float prog = LockProgress(fcs, specs);
                    string targetName = primary.definition != null ? primary.definition.unitName : primary.name;
                    AC4HudDraw.Text($"{fcs.primaryDist:0} m", cx + 150f, cy + 112f, 14, A(mainCol, 0.85f), TextAnchor.UpperRight, bold: true);

                    float tx = w - 60f;
                    AC4HudDraw.Text("TARGET", tx, 80f, 15, A(Danger, 0.9f), TextAnchor.UpperRight, bold: true);
                    AC4HudDraw.Text(targetName?.ToUpperInvariant() ?? "UNKNOWN", tx, 100f, 26, Danger, TextAnchor.UpperRight, bold: true);
                    AC4HudDraw.Text($"DIST {fcs.primaryDist:0} m   {(prog >= 1f ? "LOCKED" : $"LOCKING {prog * 100f:0}%")}",
                        tx, 134f, 15, prog >= 1f ? Danger : Warn, TextAnchor.UpperRight, bold: true);
                    if (primary is AC4ArmsFortUnit afTgt)
                    {
                        int aliveParts = 0;
                        for (int k = 0; k < afTgt.SubParts.Count; k++)
                            if (afTgt.SubParts[k] != null && !afTgt.SubParts[k].Destroyed) aliveParts++;
                        float corePct = (afTgt.CoreAP / Mathf.Max(1f, afTgt.MaxCoreAP)) * 100f;
                        string focusPart = fcs.PrimarySubPart != null && !fcs.PrimarySubPart.Destroyed
                            ? fcs.PrimarySubPart.DisplayName
                            : (afTgt.Def != null && afTgt.Def.GreatWallNextNukeOnly ? "ATTACK REACTOR CAR" : $"{aliveParts}/{afTgt.SubParts.Count} PARTS");
                        AC4HudDraw.Text($"CORE {corePct:0}%  //  {focusPart}", tx, 156f, 13, Warn, TextAnchor.UpperRight, bold: true);
                    }

                    if (main != null && Project(main, AC4FCS.GetTargetAimPoint(primary), out Vector2 sp))
                        AC4HudDraw.Text(prog >= 1f ? "LOCK" : "", sp.x, sp.y + 30f, 14, A(Danger, Blink(5f)), TextAnchor.UpperCenter, bold: true);

                    if (prog >= 0.4f && main != null)
                    {
                        Vector3 acPos = AC4Session.PlayerNext != null ? AC4Session.PlayerNext.transform.position + Vector3.up * 5.2f : main.transform.position;
                        Vector3 sVel = AC4Session.PlayerMotor != null ? AC4Session.PlayerMotor.velocity : Vector3.zero;
                        float pipSpd = wep?.slotArmR != null && wep.slotArmR.Profile.ProjectileSpeed > 120f
                            ? wep.slotArmR.Profile.ProjectileSpeed
                            : (wep?.slotArmL != null && wep.slotArmL.Profile.ProjectileSpeed > 120f ? wep.slotArmL.Profile.ProjectileSpeed : 1600f);
                        Vector3 leadPt = fcs.GetAimPoint(acPos, pipSpd, sVel, inheritShooterVel: true);
                        if (Project(main, leadPt, out Vector2 lp))
                        {
                            AC4HudDraw.Box(lp.x - 5f, lp.y - 5f, 10f, 10f, 1.5f, A(Warn, 0.9f));
                            if (Project(main, AC4FCS.GetTargetAimPoint(primary), out Vector2 tp))
                                AC4HudDraw.Line(tp.x, tp.y, lp.x, lp.y, 1f, A(Warn, 0.45f));
                        }
                    }
                }
            }

            if (AC4Camera.TargetFixation)
                AC4HudDraw.Text("TARGET FIXATION [T/MMB]", cx, cy + 128f, 15, A(Warn, 0.95f), TextAnchor.UpperCenter, bold: true);

            if (AC4Session.PlayerUnit != null && AC4Session.PlayerUnit.HasIncomingMissileAlert)
                AC4HudDraw.Text("MISSILE INBOUND  [V: FLARES]", cx, cy + 184f, 16, A(Danger, Blink(7f)), TextAnchor.UpperCenter, bold: true);

            string flrStr = res.flareCooldown <= 0f
                ? $"FLARE {(res.autoFlareEnabled ? "AUTO" : "RDY")} [V]"
                : $"FLARE {res.flareCooldown:F1}s";
            AC4HudDraw.Text(flrStr, cx + 292f, cy + 261f, 13, res.flareCooldown <= 0f ? mainCol : Warn, TextAnchor.MiddleLeft, bold: true);

            if (wep != null && wep.HasEmpShoulder)
            {
                string empStr = wep.EmpHackCooldown <= 0f
                    ? $"EMP HACK {(AC4Weapons.EmpAutoInterceptEnabled ? "ARMED" : "RDY")} [H/R]"
                    : $"EMP {wep.EmpHackCooldown:F1}s";
                AC4HudDraw.Text(empStr, cx - 292f, cy + 261f, 13, wep.EmpHackCooldown <= 0f ? new Color(0.35f, 0.92f, 1f, mainCol.a) : Warn, TextAnchor.MiddleRight, bold: true);
            }

            if (wep != null)
            {
                float wx = w - 470f;
                float wy = h - 300f;
                WeaponText(wx, wy + 0f, "R-ARM", "LMB", wep.slotArmR, mainCol, dimCol);
                WeaponText(wx, wy + 52f, "L-ARM", "RMB", wep.slotArmL, mainCol, dimCol);
                WeaponText(wx, wy + 104f, "R-BACK", "Q", wep.slotBackR, mainCol, dimCol);
                WeaponText(wx, wy + 156f, "L-BACK", "E", wep.slotBackL, mainCol, dimCol);
                WeaponText(wx, wy + 208f, "SHOULDER", "R", wep.slotShoulder, mainCol, dimCol);
            }

            if (o.Radar)
            {
                AC4HudDraw.Text($"RADAR  {o.RadarRange / 1000f:0.#} km", 150f, h - 175f - 140f, 14, A(mainCol, 0.8f), TextAnchor.LowerCenter, bold: true);
                int hostileCount = 0;
                for (int i = 0; i < _units.Count; i++)
                {
                    var e = _units[i];
                    if (e.unit != null && e.hostile)
                        hostileCount++;
                }
                AC4HudDraw.Text($"HOSTILE {hostileCount}", 150f, h - 175f + 138f, 14, hostileCount > 0 ? Danger : A(mainCol, 0.8f), TextAnchor.UpperCenter, bold: true);
            }

            // Live NEXT name directly from active loadout
            string rawName = AC4SaveData.Current?.activeLoadout?.name ?? "NEXT";
            if (!string.Equals(rawName, _cachedRawName, StringComparison.Ordinal))
            {
                _cachedRawName = rawName;
                _cachedUpperName = string.IsNullOrEmpty(rawName) ? "NEXT" : rawName.ToUpperInvariant();
            }

            const float infoX = 48f;
            const float infoY = 44f;
            AC4HudDraw.Text("NEXT  " + _cachedUpperName, infoX, infoY, 22, mainCol, TextAnchor.UpperLeft, bold: true);
            AC4HudDraw.Text("COMBAT MODE   T+" + TimeStamp(), infoX, infoY + 28f, 14, A(mainCol, 0.8f), TextAnchor.UpperLeft);
            if (specs != null)
            {
                AC4HudDraw.Text($"GEN {specs.enOutput}  LOAD {specs.enLoadRatio * 100f:F0}%  REC {specs.enRecovery}  CAP {specs.enCapacity}", infoX, infoY + 46f, 13, specs.enDeficit ? Warn : dimCol, TextAnchor.UpperLeft);
                AC4HudDraw.Text($"WT {specs.totalWeight}/{specs.maxPayload}  CoG({specs.cogX:+0;-0;0},{specs.cogZ:+0;-0;0})  STAB {specs.stabilityFactor * 100f:F0}%  AI:{AC4SaveData.Current?.difficulty}", infoX, infoY + 62f, 13, specs.overweight ? Warn : dimCol, TextAnchor.UpperLeft);
            }

            for (int i = 0; i < _log.Count; i++)
                AC4HudDraw.Text(_log[i], infoX, infoY + 90f + i * 16f, 13, A(mainCol, 0.4f + 0.6f * (i + 1) / _log.Count), TextAnchor.UpperLeft);
            AC4HudDraw.Text(Blink(1.5f) > 0.5f ? "_" : "", infoX, infoY + 90f + _log.Count * 16f, 13, mainCol, TextAnchor.UpperLeft);

            string warn = CurrentWarning(res, specs, apFrac, enFrac);
            if (warn != null)
                AC4HudDraw.Text(warn, cx, 231f, 22, A(Danger, Blink(2.5f)), TextAnchor.MiddleCenter, bold: true);

            string toast = AC4Session.CurrentToast;
            if (!string.IsNullOrEmpty(toast))
                AC4HudDraw.Text(toast, cx, h - 150f, 20, Warn, TextAnchor.MiddleCenter, bold: true);

            string radioSub = AC4VoiceManager.CurrentSubtitle;
            if (!string.IsNullOrEmpty(radioSub))
                AC4HudDraw.Text(radioSub, cx, h - 102f, 17, mainCol, TextAnchor.MiddleCenter, bold: true);

            if (o.Controls)
                AC4HudDraw.Text("WASD MOVE   SPACE ASCEND   SHIFT QB   G BOOST   B OB   Y CYCLE LOCK   T/MMB FIXATION   X AA   V FLARES (C AUTO)   H/R EMP   SHIFT+7 GARAGE   SHIFT+9 AF CHEATS   F5 HUD", cx, h - 40f, 12, dimCol, TextAnchor.MiddleCenter);
        }

        private static void Tape(float x, float cy, float value, float step, Color M, Color dim, bool left)
        {
            const float height = 220f;
            const float width = 92f;
            AC4HudDraw.Rect(x - width * 0.5f, cy - height * 0.5f, width, height, new Color(0f, 0.04f, 0.06f, 0.25f * M.a));

            float pxPerUnit = 22f / step;
            float baseVal = Mathf.Floor(value / step) * step;
            for (int i = -6; i <= 6; i++)
            {
                float v = baseVal + i * step;
                float py = cy - (v - value) * pxPerUnit;
                if (py < cy - height * 0.5f || py > cy + height * 0.5f) continue;

                float mod = Mathf.Repeat(v, step * 2f);
                bool major = mod < 0.01f || mod > step * 2f - 0.01f;
                float tickLen = major ? 14f : 8f;
                AC4HudDraw.Rect(left ? (x + width * 0.5f - tickLen) : (x - width * 0.5f), py - 0.75f, tickLen, 1.5f, major ? M : dim);
            }

            AC4HudDraw.Rect(left ? (x + width * 0.5f) : (x - width * 0.5f - 1.5f), cy - height * 0.5f, 1.5f, height, dim);
            AC4HudDraw.Rect(x - width * 0.5f, cy - 17f, width, 34f, new Color(0f, 0.05f, 0.08f, 0.8f * M.a));
            AC4HudDraw.Box(x - width * 0.5f, cy - 17f, width, 34f, 1.5f, M);
        }

        private static void WeaponShapes(float x, float y, AC4WeaponSlotState s, Color M, Color dim)
        {
            const float w = 430f;
            const float h = 44f;
            bool empty = s == null || s.part == null;
            AC4HudDraw.RectGrad(x, y, w, h, new Color(0f, 0.04f, 0.06f, 0.1f * M.a), new Color(0f, 0.05f, 0.08f, 0.55f * M.a));
            AC4HudDraw.Rect(x, y + h - 1.5f, w, 1.5f, empty ? A(dim, 0.4f) : dim);
            AC4HudDraw.Rect(x + w - 3f, y, 3f, h, empty ? A(dim, 0.4f) : M);
            if (empty) return;

            bool busy = s.cooldown > 0f || s.chargeTimer > 0f;
            AC4HudDraw.Rect(x, y, 4f, h, busy ? Warn : A(M, 0.7f));
            if (s.maxMag > 0)
            {
                float magFrac = Mathf.Clamp01((float)s.magAmmo / s.maxMag);
                const float barW = 220f;
                AC4HudDraw.Rect(x + 72f, y + 32f, barW, 4f, A(dim, 0.5f));
                AC4HudDraw.Rect(x + 72f, y + 32f, barW * magFrac, 4f, magFrac < 0.25f ? Warn : M);
            }
            if (s.magReloadTimer > 0f)
            {
                float reloadSec = (s.part.weapon != null && s.part.weapon.magReloadFrames > 0)
                    ? s.part.weapon.magReloadFrames / 60f
                    : 3f;
                float prog = 1f - Mathf.Clamp01(s.magReloadTimer / Mathf.Max(0.05f, reloadSec));
                AC4HudDraw.Rect(x + 72f, y + 32f, 220f * prog, 4f, Warn);
            }
        }

        private static void WeaponText(float x, float y, string slot, string key, AC4WeaponSlotState s, Color M, Color dim)
        {
            bool empty = s == null || s.part == null;
            AC4HudDraw.Text(slot, x + 12f, y + 5f, 12, empty ? A(dim, 0.6f) : A(M, 0.75f), TextAnchor.UpperLeft, bold: true);
            AC4HudDraw.Text("[" + key + "]", x + 12f, y + 21f, 13, empty ? A(dim, 0.6f) : M, TextAnchor.UpperLeft, bold: true);
            if (empty)
            {
                AC4HudDraw.Text("-- NO UNIT --", x + 72f, y + 8f, 17, A(dim, 0.6f), TextAnchor.UpperLeft);
                return;
            }

            AC4HudDraw.Text(s.part.name?.ToUpperInvariant() ?? "UNKNOWN", x + 72f, y + 5f, 19, M, TextAnchor.UpperLeft, bold: true);
            string state = s.magReloadTimer > 0f ? "RELOAD"
                         : s.chargeTimer > 0f ? "CHARGE"
                         : (s.cooldown > 0f ? "FIRE" : "READY");
            AC4HudDraw.Text(state, x + 300f, y + 27f, 12, state == "READY" ? A(M, 0.6f) : Warn, TextAnchor.MiddleLeft, bold: true);

            Color ammoCol = s.ammo <= 0 ? Danger : ((s.maxMag > 0 && s.magAmmo <= s.maxMag / 4) ? Warn : M);
            AC4HudDraw.Text(s.ammo.ToString(), x + 418f, y + 22f, 28, ammoCol, TextAnchor.MiddleRight, bold: true);
        }

        private static void RadarShapes(float cx, float cy, float r, float range, float heading, Color M, Color dim)
        {
            AC4HudDraw.Disc(cx, cy, r, new Color(0f, 0.05f, 0.07f, 0.45f * M.a), 48);
            AC4HudDraw.Arc(cx, cy, r, 2f, 0f, 360f, M, 64);
            AC4HudDraw.Arc(cx, cy, r * 0.66f, 1f, 0f, 360f, dim);
            AC4HudDraw.Arc(cx, cy, r * 0.33f, 1f, 0f, 360f, dim, 32);
            AC4HudDraw.Rect(cx - r, cy - 0.5f, r * 2f, 1f, A(dim, 0.6f));
            AC4HudDraw.Rect(cx - 0.5f, cy - r, 1f, r * 2f, A(dim, 0.6f));

            for (int i = 0; i < 12; i++)
            {
                float ang = _sweep - i * 3f;
                AC4HudDraw.Arc(cx, cy, r * 0.5f, r, ang - 3f, ang, A(M, 0.22f * (1f - i / 12f)), 2);
            }
            float sweepRad = Mathf.Deg2Rad * _sweep;
            AC4HudDraw.Line(cx, cy, cx + Mathf.Cos(sweepRad) * r, cy + Mathf.Sin(sweepRad) * r, 1.5f, A(M, 0.8f));
            AC4HudDraw.Tri(new Vector2(cx, cy - 8f), new Vector2(cx - 6f, cy + 6f), new Vector2(cx + 6f, cy + 6f), M);

            Camera cam = AC4Camera.MainCam ?? Camera.main;
            Transform origin = AC4Session.PlayerUnit != null ? AC4Session.PlayerUnit.transform : (cam != null ? cam.transform : null);
            if (origin == null) return;

            float hRad = heading * Mathf.Deg2Rad;
            float cosH = Mathf.Cos(hRad);
            float sinH = Mathf.Sin(hRad);

            for (int i = 0; i < _units.Count; i++)
            {
                var entry = _units[i];
                Unit u = entry.unit;
                if (u == null) continue;
                Vector3 d = u.transform.position - origin.position;
                float distXZ = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (distXZ > range) continue;

                float rx = d.x * cosH - d.z * sinH;
                float rz = d.x * sinH + d.z * cosH;
                float bx = cx + (rx / range) * r;
                float by = cy - (rz / range) * r;

                Color col = entry.hostile ? Danger : A(new Color(0.4f, 0.8f, 1f), 0.9f);
                if (entry.isAircraft)
                    AC4HudDraw.Tri(new Vector2(bx, by - 5f), new Vector2(bx - 4f, by + 4f), new Vector2(bx + 4f, by + 4f), col);
                else
                    AC4HudDraw.Rect(bx - 2.5f, by - 2.5f, 5f, 5f, A(col, 0.8f));
            }
        }

        private static string CurrentWarning(AC4Resources res, AC4Specs specs, float apFrac, float enFrac)
        {
            if (apFrac < 0.2f) return "WARNING  AP CRITICAL";
            if (AC4ArmsFortManager.WanderingBannerTimer > 0f) return "WANDERING  //  ARMS FORT DETECTED";
            if (res.paBroken) return "PRIMAL ARMOR DEPLETED";
            if (enFrac < 0.1f) return "ENERGY LOW";
            if (specs != null && specs.overweight) return "OVERWEIGHT";
            return null;
        }

        private static float LockProgress(AC4FCS fcs, AC4Specs specs)
        {
            float prog = fcs.lockProgress;
            if (prog > 1.001f && specs != null && specs.lockTime > 0f)
                prog /= specs.lockTime;
            return Mathf.Clamp01(prog);
        }

        private static string HeadingLabel(float deg)
        {
            int d = Mathf.RoundToInt(Mathf.Repeat(deg, 360f));
            return d switch
            {
                0 => "N",
                90 => "E",
                180 => "S",
                270 => "W",
                _ => (d / 10).ToString("00")
            };
        }

        private static bool Project(Camera cam, Vector3 world, out Vector2 p)
        {
            if (_renderedCam == cam && _renderedFrame == Time.frameCount)
            {
                Vector4 clip = _renderedVP * new Vector4(world.x, world.y, world.z, 1f);
                if (clip.w <= 0.0001f)
                {
                    p = default;
                    return false;
                }
                float ndcX = clip.x / clip.w;
                float ndcY = clip.y / clip.w;
                float sx = _renderedRect.x + (ndcX * 0.5f + 0.5f) * _renderedRect.width;
                float sy = _renderedRect.y + (ndcY * 0.5f + 0.5f) * _renderedRect.height;
                p = new Vector2(sx / AC4HudDraw.S, (Screen.height - sy) / AC4HudDraw.S);
                return true;
            }

            Vector3 sp = cam.WorldToScreenPoint(world);
            p = new Vector2(sp.x / AC4HudDraw.S, (Screen.height - sp.y) / AC4HudDraw.S);
            return sp.z > 0f;
        }
    }
}
