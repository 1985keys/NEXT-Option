using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArmoredCore4NO
{
    public class AC4GarageUI : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static bool _loggedGuiErr;

        private int _tabIdx; // 0=Assembly, 1=Schematics(75), 2=Paint/Palettes, 3=FRS Tuning, 4=Stabilizers
        private int _selectedSlotIdx;
        private Vector2 _partScroll;
        private Vector2 _presetScroll;
        private Vector2 _stabScroll;

        private static readonly (string label, string cat, int variant)[] _asmSlots =
        {
            ("HEAD",          "head",          0),
            ("CORE",          "core",          0),
            ("ARMS",          "arms",          0),
            ("LEGS",          "legs",          0),
            ("FCS",           "fcs",           0),
            ("GENERATOR",     "generator",     0),
            ("MAIN BOOSTER",  "booster",       0),
            ("BACK BOOSTER",  "backbooster",   0),
            ("SIDE BOOSTER",  "sidebooster",   0),
            ("OVERED BOOST",  "overedbooster", 0),
            ("R ARM UNIT",    "arm_unit",      0),
            ("L ARM UNIT",    "arm_unit",      1),
            ("R BACK UNIT",   "back_unit",     0),
            ("L BACK UNIT",   "back_unit",     1),
            ("SHOULDERS",     "shoulder",      0),
            ("R HANGAR [4]",  "arm_unit",      2),
            ("L HANGAR [5]",  "arm_unit",      3),
        };

        private string _makerFilter = "ALL";
        private string _shareCodeBuf = "";
        private string _shareStatus = "";
        private bool _orderTwoVsTwo;
        private Vector2 _orderScroll;

        private static readonly (string label, string cat, int variant, string key)[] _stabSlots =
        {
            ("HEAD TOP",      "sub_head_top",    0, "headTop"),
            ("HEAD SIDE R",   "sub_head_side",   0, "headSideR"),
            ("HEAD SIDE L",   "sub_head_side",   1, "headSideL"),
            ("CORE UPPER R",  "sub_core_upper",  0, "coreUpperR"),
            ("CORE UPPER L",  "sub_core_upper",  1, "coreUpperL"),
            ("CORE LOWER R",  "sub_core_lower",  0, "coreLowerR"),
            ("CORE LOWER L",  "sub_core_lower",  1, "coreLowerL"),
            ("ARMS R",        "sub_arms",        0, "armsR"),
            ("ARMS L",        "sub_arms",        1, "armsL"),
            ("LEGS BACK",     "sub_legs_back",   0, "legsBack"),
            ("LEGS UPPER R",  "sub_legs_upper",  0, "legsUpperR"),
            ("LEGS UPPER L",  "sub_legs_upper",  1, "legsUpperL"),
            ("LEGS MID R",    "sub_legs_middle", 0, "legsMidR"),
            ("LEGS MID L",    "sub_legs_middle", 1, "legsMidL"),
        };

        private int _selStabIdx;
        private int _paintSlotIdx;
        private float _paintH, _paintS, _paintV;
        private int _paintCachedSlot = -1;
        private string _paintCachedHex;
        private float _svTexHue = -1f;
        private Texture2D _svPickerTex;
        private Texture2D _hueBarTex;
        private Texture2D _swatchWhiteTex;
        private string _copiedColorHex = "#3D444C";
        private string _hexInputBuf = "#3D444C";
        private static EventSystem _pausedEventSystem;

        private static void SetMenuEventSystemEnabled(bool enabled)
        {
            if (!enabled)
            {
                if (_pausedEventSystem == null && EventSystem.current != null && EventSystem.current.enabled)
                {
                    _pausedEventSystem = EventSystem.current;
                    _pausedEventSystem.enabled = false;
                }
            }
            else if (_pausedEventSystem != null)
            {
                _pausedEventSystem.enabled = true;
                _pausedEventSystem = null;
            }
        }

        public static void CloseWithoutRebuild()
        {
            if (!IsOpen) return;
            IsOpen = false;
            AC4GarageLogic.DestroyPreview();
            AC4Camera.RestoreMenuCamera();
            SetMenuEventSystemEnabled(true);
            if (AC4Session.PlayerNext != null)
                AC4Session.PlayerNext.SetActive(true);
            AC4Session.SyncFlightControlsAndCursor();
        }

        public static void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen)
            {
                AC4GarageLogic.EnsurePreview();
                if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                    SetMenuEventSystemEnabled(false);
                if (AC4Session.PlayerNext != null) AC4Session.PlayerNext.SetActive(false);
                AC4Plugin.Log?.LogInfo($"AC4GarageUI opened (state={GameManager.gameState}, studioRT={AC4GarageLogic.UseStudioRenderTexture})");
            }
            else
            {
                AC4GarageLogic.DestroyPreview();
                AC4Camera.RestoreMenuCamera();
                SetMenuEventSystemEnabled(true);
                if (AC4Session.PlayerNext != null)
                {
                    AC4Session.PlayerNext.SetActive(true);
                    AC4Session.RebuildPlayerNext(boardImmediately: AC4Session.IsPiloting);
                }
            }
            AC4Session.SyncFlightControlsAndCursor();
        }

        private void Update()
        {
            if (IsOpen)
            {
                if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                AC4GarageLogic.TickPreview(Time.unscaledDeltaTime);
            }
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            GUI.depth = -60;

            // Dedicated 3D Studio Hangar Viewport on the right half when in Main Menu / off-mission
            if (AC4GarageLogic.UseStudioRenderTexture && Screen.width > 820)
            {
                Rect studioRect = new Rect(726, 18, Screen.width - 744, Screen.height - 36);
                AC4GarageLogic.EnsureStudioCameraSize((int)studioRect.width, (int)studioRect.height);

                GUI.color = new Color(0.02f, 0.04f, 0.05f, 0.96f);
                GUI.DrawTexture(studioRect, Texture2D.whiteTexture);
                GUI.color = Color.white;

                var rt = AC4GarageLogic.StudioRenderTexture;
                if (rt != null && rt.IsCreated())
                    GUI.DrawTexture(studioRect, rt, ScaleMode.StretchToFill, alphaBlend: false);

                GUI.backgroundColor = new Color(0.18f, 0.35f, 0.30f, 1f);
                GUI.Box(studioRect, "");
                GUI.backgroundColor = Color.white;

                GUI.Label(new Rect(studioRect.x + 14, studioRect.y + 10, studioRect.width - 28, 26),
                    $"<b><size=14>HANGAR PREVIEW  //  {(AC4SaveData.Current?.activeLoadout?.name ?? "NEXT")}</size></b>");

                float botY = studioRect.yMax - 34f;
                GUI.Label(new Rect(studioRect.x + 14, botY + 5f, 360f, 24f),
                    "LMB / RMB DRAG: ROTATE   |   SCROLL: ZOOM");
                if (GUI.Button(new Rect(studioRect.xMax - 332f, botY, 104f, 24f), "TEST FIRE"))
                    AC4GarageLogic.TriggerPreviewFireAnim();
                if (GUI.Button(new Rect(studioRect.xMax - 220f, botY, 102f, 24f), AC4GarageLogic.PauseSpin ? "RESUME SPIN" : "PAUSE SPIN"))
                    AC4GarageLogic.PauseSpin = !AC4GarageLogic.PauseSpin;
                if (GUI.Button(new Rect(studioRect.xMax - 110f, botY, 96f, 24f), "RESET VIEW"))
                    AC4GarageLogic.ResetPreviewView();

                float topBtnY = studioRect.y + 36f;
                AC4GarageLighting curLight = AC4SaveData.Current?.garageLighting ?? AC4GarageLighting.LineArkDaylight;
                (AC4GarageLighting mode, string lbl)[] lightModes = {
                    (AC4GarageLighting.LineArkDaylight, "LINE ARK"),
                    (AC4GarageLighting.CradleOvercast, "CRADLE"),
                    (AC4GarageLighting.RedHangar, "RED HANGAR"),
                };
                for (int li = 0; li < lightModes.Length; li++)
                {
                    bool sel = curLight == lightModes[li].mode;
                    GUI.backgroundColor = sel ? new Color(0.32f, 0.88f, 0.65f) : new Color(0.2f, 0.25f, 0.25f, 0.85f);
                    if (GUI.Button(new Rect(studioRect.x + 14 + li * 98f, topBtnY, 92f, 22f), lightModes[li].lbl))
                    {
                        AC4SaveData.Current.garageLighting = lightModes[li].mode;
                        AC4SaveData.Save();
                        AC4GarageLogic.ApplyStudioLighting(lightModes[li].mode);
                    }
                }
                GUI.backgroundColor = Color.white;
            }

            GUI.color = new Color(0.03f, 0.06f, 0.05f, 0.94f);
            GUI.DrawTexture(new Rect(18, 18, 700, Screen.height - 36), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.backgroundColor = new Color(0.18f, 0.28f, 0.24f, 1f);
            GUI.Box(new Rect(18, 18, 700, Screen.height - 36), "");
            GUI.backgroundColor = Color.white;
            GUILayout.BeginArea(new Rect(28, 26, 680, Screen.height - 52));
            try
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b><size=17>ARMORED CORE 4  //  NEXT GARAGE</size></b>  |  COAM: {AC4SaveData.Current.credits:N0}");
                GUILayout.FlexibleSpace();
                bool freeBuild = AC4SaveData.Current.unlockAllParts;
                GUI.backgroundColor = freeBuild ? new Color(0.35f, 0.85f, 0.65f) : Color.white;
                if (GUILayout.Button(freeBuild ? "FREE BUILD: ON" : "FREE BUILD: OFF", GUILayout.Width(116), GUILayout.Height(26)))
                {
                    AC4SaveData.Current.unlockAllParts = !freeBuild;
                    AC4SaveData.Save();
                }
                GUI.backgroundColor = Color.white;
                if (AC4Session.PlayerMotor != null && GUILayout.Button("UNSTUCK [K]", GUILayout.Width(96), GUILayout.Height(26)))
                {
                    AC4Session.PlayerMotor.Unstuck();
                }
                if (GameManager.gameState != GameState.Menu && GameManager.gameState != GameState.Uninitialized
                    && GUILayout.Button("TEST DEPLOY [Shift+8]", GUILayout.Width(156), GUILayout.Height(26)))
                {
                    Toggle();
                    if (!AC4Session.IsPiloting) AC4Session.ToggleDeployOrBoard();
                }
                if (GUILayout.Button("CLOSE [Shift+7]", GUILayout.Width(116), GUILayout.Height(26)))
                    Toggle();
                GUILayout.EndHorizontal();

                // Row 2: Mech Name Editor & Engagement Difficulty selector
                GUILayout.BeginHorizontal();
                GUILayout.Label("NEXT NAME:", GUILayout.Width(78));
                var activeLo = AC4SaveData.Current.activeLoadout;
                string curName = activeLo.name ?? "NEXT";
                string editedName = GUILayout.TextField(curName, 28, GUILayout.Width(205), GUILayout.Height(22));
                if (!string.Equals(editedName, curName, StringComparison.Ordinal))
                {
                    activeLo.name = editedName;
                    AC4SaveData.MarkDirty();
                }
                GUILayout.Space(12);
                GUILayout.Label("ENEMY AI:", GUILayout.Width(66));
                AC4Difficulty curDiff = AC4SaveData.Current.difficulty;
                AC4Difficulty[] diffs = { AC4Difficulty.Easy, AC4Difficulty.Normal, AC4Difficulty.Hard, AC4Difficulty.Raven, AC4Difficulty.HeIsHim };
                for (int d = 0; d < diffs.Length; d++)
                {
                    var diff = diffs[d];
                    bool sel = curDiff == diff;
                    GUI.backgroundColor = sel
                        ? (diff == AC4Difficulty.HeIsHim ? new Color(1f, 0.16f, 0.42f)
                         : diff == AC4Difficulty.Raven ? new Color(1f, 0.35f, 0.3f)
                         : diff == AC4Difficulty.Hard ? new Color(1f, 0.72f, 0.25f)
                         : diff == AC4Difficulty.Normal ? new Color(0.3f, 0.88f, 0.62f)
                         : new Color(0.38f, 0.82f, 1f))
                        : Color.white;
                    string dLbl = diff == AC4Difficulty.HeIsHim ? "HE IS HIM" : diff.ToString().ToUpperInvariant();
                    if (GUILayout.Button(dLbl, GUILayout.Width(diff == AC4Difficulty.HeIsHim ? 76 : 56), GUILayout.Height(22)))
                    {
                        AC4SaveData.Current.difficulty = diff;
                        AC4SaveData.Save();
                    }
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                int pCnt = AC4Catalog.Data?.presets?.Count ?? 74;
                string[] tabs = { "ASSEMBLY", $"PRESETS ({pCnt})", "PAINT", "REG & FRS", "STABS", "AF BOSSES", "ARENA & MORE" };
                _tabIdx = GUILayout.Toolbar(_tabIdx, tabs, GUILayout.Height(28));
                GUILayout.Space(6);

                var specs = AC4Catalog.ComputeSpecs(AC4SaveData.Current.activeLoadout);

                if (_tabIdx == 0) DrawAssemblyTab(specs);
                else if (_tabIdx == 1) DrawSchematicsTab();
                else if (_tabIdx == 2) DrawPaintTab();
                else if (_tabIdx == 3) DrawTuningTab();
                else if (_tabIdx == 4) DrawStabilizersTab();
                else if (_tabIdx == 5) DrawArmsFortsTab();
                else DrawArenaAndMoreTab();

                GUILayout.Space(6);
                DrawFooterSpecs(specs);
            }
            catch (Exception ex)
            {
                if (!_loggedGuiErr)
                {
                    _loggedGuiErr = true;
                    AC4Plugin.Log?.LogError($"AC4GarageUI.OnGUI error: {ex}");
                }
            }
            finally
            {
                GUILayout.EndArea();
            }
        }

        private void DrawAssemblyTab(AC4Specs specs)
        {
            var lo = AC4SaveData.Current.activeLoadout;
            GUILayout.BeginHorizontal();

            // Left: Slots
            GUILayout.BeginVertical(GUILayout.Width(210));
            for (int i = 0; i < _asmSlots.Length; i++)
            {
                var sl = _asmSlots[i];
                int curId = GetCurrentSlotPartId(lo, sl.cat, sl.variant);
                var p = AC4Catalog.GetPart(sl.cat, curId);
                string btnText = $"{sl.label}: {(p != null ? p.name : "NONE")}";
                GUI.backgroundColor = (i == _selectedSlotIdx) ? new Color(0.3f, 0.85f, 0.65f) : Color.white;
                if (GUILayout.Button(btnText, GUILayout.Height(25)))
                    _selectedSlotIdx = i;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndVertical();

            // Right: Part list for selected slot
            GUILayout.BeginVertical();
            var curSlot = _asmSlots[_selectedSlotIdx];
            var parts = AC4Catalog.GetParts(curSlot.cat);
            var makers = new List<string> { "ALL" };
            foreach (var mp in parts)
            {
                if (!string.IsNullOrWhiteSpace(mp.maker) && !makers.Contains(mp.maker))
                    makers.Add(mp.maker);
            }
            if (!makers.Contains(_makerFilter)) _makerFilter = "ALL";
            GUILayout.BeginHorizontal();
            for (int mi = 0; mi < Mathf.Min(makers.Count, 6); mi++)
            {
                GUI.backgroundColor = _makerFilter == makers[mi] ? new Color(0.32f, 0.85f, 0.65f) : Color.white;
                if (GUILayout.Button(makers[mi], GUILayout.Height(20)))
                    _makerFilter = makers[mi];
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            _partScroll = GUILayout.BeginScrollView(_partScroll, GUILayout.Height(Screen.height - 320));
            if (curSlot.cat == "arm_unit" || curSlot.cat == "back_unit" || curSlot.cat == "shoulder")
            {
                if (GUILayout.Button("-- UNEQUIP / EMPTY --", GUILayout.Height(24)))
                {
                    if (curSlot.cat == "arm_unit" && curSlot.variant == 0) lo.armUnitRId = 0;
                    else if (curSlot.cat == "arm_unit" && curSlot.variant == 1) lo.armUnitLId = 0;
                    else if (curSlot.cat == "arm_unit" && curSlot.variant == 2) lo.hangerRId = 0;
                    else if (curSlot.cat == "arm_unit" && curSlot.variant == 3) lo.hangerLId = 0;
                    else if (curSlot.cat == "back_unit" && curSlot.variant == 0) lo.backUnitRId = 0;
                    else if (curSlot.cat == "back_unit" && curSlot.variant == 1) lo.backUnitLId = 0;
                    else if (curSlot.cat == "shoulder") lo.shoulderId = 0;
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
            }
            foreach (var p in parts)
            {
                if (_makerFilter != "ALL" && !string.Equals(p.maker, _makerFilter, StringComparison.OrdinalIgnoreCase))
                    continue;
                bool eq = p.id == GetCurrentSlotPartId(lo, curSlot.cat, curSlot.variant);
                bool owned = AC4SaveData.IsOwned(p.category, p.id);
                bool afford = AC4SaveData.Current.credits >= p.price;
                GUI.backgroundColor = eq ? new Color(0.25f, 0.9f, 0.55f)
                                    : (!owned && !afford) ? new Color(0.85f, 0.38f, 0.35f)
                                    : Color.white;
                string costTag = owned ? "[OWNED]" : $"[BUY: {p.price:N0}]";
                string extra = p.weapon != null
                    ? $"{costTag} [{p.subCategory}] DMG:{p.weapon.damagePower} RNG:{p.weapon.effectiveRange} AMMO:{p.weapon.magBullets * p.weapon.magCartridges}"
                    : $"{costTag} WT:{p.weight} EN:{p.enDrain} {(p.ap > 0 ? "AP:" + p.ap : "")}";
                if (GUILayout.Button($"{p.name} ({p.maker})\n<size=10>{extra}</size>", GUILayout.Height(40)))
                    AC4GarageLogic.EquipPart(p, curSlot.variant);
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        private void DrawSchematicsTab()
        {
            var presets = AC4Catalog.Data?.presets;
            var bps = AC4SaveData.Current.customBlueprints;

            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>CUSTOM BLUEPRINTS ({bps.Count})</b>");
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.32f, 0.88f, 0.62f);
            if (GUILayout.Button("SAVE CURRENT AS BLUEPRINT", GUILayout.Width(210), GUILayout.Height(24)))
            {
                var snap = AC4SaveData.CloneLoadout(AC4SaveData.Current.activeLoadout);
                if (string.IsNullOrWhiteSpace(snap.name)) snap.name = $"NEXT-{bps.Count + 1}";
                bps.Add(snap);
                AC4SaveData.Save();
                AC4SfxBank.Play2D("se_menu", 1, 0.7f);
                AC4Session.SetToast($"Saved Blueprint: {snap.name}", 2.2f);
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(Screen.height - 320));
            for (int i = bps.Count - 1; i >= 0; i--)
            {
                var bp = bps[i];
                if (bp == null) continue;
                GUILayout.BeginHorizontal();
                GUI.backgroundColor = new Color(0.28f, 0.72f, 0.92f);
                if (GUILayout.Button($"[CUSTOM] {bp.name}", GUILayout.Height(28)))
                {
                    AC4SaveData.Current.activeLoadout = AC4SaveData.CloneLoadout(bp);
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                    AC4SfxBank.Play2D("se_menu", 1, 0.7f);
                }
                GUI.backgroundColor = new Color(0.88f, 0.35f, 0.32f);
                if (GUILayout.Button("DEL", GUILayout.Width(48), GUILayout.Height(28)))
                {
                    bps.RemoveAt(i);
                    AC4SaveData.Save();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>OFFICIAL AC4 SCHEMATICS:</b>");
            if (presets != null)
            {
                foreach (var pr in presets)
                {
                    int cost = AC4SaveData.ComputePresetMissingCost(pr);
                    string costStr = cost <= 0 ? "OWNED" : $"{cost:N0} COAM";
                    string tag = pr.rank > 0 ? $"[RANK {pr.rank}] {pr.pilot} // {pr.name} ({pr.org})  [{costStr}]" : $"[SCHEMATIC] {pr.name} ({pr.pilot})  [{costStr}]";
                    if (GUILayout.Button(tag, GUILayout.Height(28)))
                    {
                        if (AC4SaveData.TryBuyAndEquipPreset(pr))
                        {
                            AC4GarageLogic.RefreshPreview();
                            AC4SfxBank.Play2D("se_menu", 1, 0.7f);
                        }
                    }
                }
            }
            GUILayout.EndScrollView();
        }

        private static readonly string[] _paintChannelLabels =
        {
            "MAIN ARMOR", "SUB / AID", "SUPPORT", "OPTIONAL", "JOINT / FRAME", "EYE & KOJIMA"
        };

        private static readonly (string name, string hex)[] _quickSwatches =
        {
            ("ANATOLIA GREY", "#525A63"), ("WHITE GLINT", "#E6EAEE"), ("AALIYAH DARK", "#1E2228"),
            ("SUPPLICE RED",  "#8F2224"), ("COBALT LYNX", "#2A5896"), ("DESERT SAND",  "#B69A6B"),
            ("OLIVE MIL",     "#4B573A"), ("ROYAL GOLD",  "#D4A338"), ("KOJIMA MINT",  "#36FFAA"),
            ("CYBER CYAN",    "#32D8FF"), ("CRIMSON EYE", "#FF2A3C"), ("OBSIDIAN",     "#111317")
        };

        private string GetPaintChannelHex(AC4ColorConfig cols, int idx) => idx switch
        {
            0 => cols.baseHex,
            1 => cols.aidHex,
            2 => cols.supportHex,
            3 => cols.optionalHex,
            4 => cols.jointHex,
            _ => cols.eyeHex
        };

        private void SetPaintChannelHex(AC4ColorConfig cols, int idx, string hex)
        {
            switch (idx)
            {
                case 0: cols.baseHex = hex; break;
                case 1: cols.aidHex = hex; break;
                case 2: cols.supportHex = hex; break;
                case 3: cols.optionalHex = hex; break;
                case 4: cols.jointHex = hex; break;
                default: cols.eyeHex = hex; break;
            }
        }

        private void EnsurePaintTextures(float h)
        {
            if (_swatchWhiteTex == null)
            {
                _swatchWhiteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
                _swatchWhiteTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                _swatchWhiteTex.Apply();
            }
            if (_hueBarTex == null)
            {
                const int hw = 24, hh = 148;
                _hueBarTex = new Texture2D(hw, hh, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                var cols = new Color[hw * hh];
                for (int y = 0; y < hh; y++)
                {
                    Color hc = Color.HSVToRGB((float)y / (hh - 1), 1f, 1f);
                    for (int x = 0; x < hw; x++) cols[y * hw + x] = hc;
                }
                _hueBarTex.SetPixels(cols);
                _hueBarTex.Apply();
            }
            if (_svPickerTex == null || Mathf.Abs(_svTexHue - h) > 0.004f)
            {
                const int sz = 148;
                if (_svPickerTex == null)
                    _svPickerTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                _svTexHue = h;
                var cols = new Color[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float v = (float)y / (sz - 1);
                    for (int x = 0; x < sz; x++)
                    {
                        float s = (float)x / (sz - 1);
                        cols[y * sz + x] = Color.HSVToRGB(h, s, v);
                    }
                }
                _svPickerTex.SetPixels(cols);
                _svPickerTex.Apply();
            }
        }

        private void DrawPaintTab()
        {
            var cols = AC4SaveData.Current.activeLoadout.colors;

            GUILayout.Label("<b>OFFICIAL AC4 COLOR SCHEMES:</b>");
            _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(112));
            if (AC4Catalog.Data?.palettes != null)
            {
                GUILayout.BeginHorizontal();
                int cnt = 0;
                foreach (var pal in AC4Catalog.Data.palettes)
                {
                    if (GUILayout.Button($"SCHEME {pal.id}", GUILayout.Width(96), GUILayout.Height(24)))
                    {
                        cols.baseHex = pal.@base; cols.aidHex = pal.aid;
                        cols.supportHex = pal.support; cols.optionalHex = pal.optional;
                        cols.jointHex = pal.joint; cols.eyeHex = pal.eye;
                        _paintCachedSlot = -1;
                        AC4SaveData.Save();
                        AC4GarageLogic.RefreshPreview();
                    }
                    cnt++;
                    if (cnt % 6 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.Label("<b>1. SELECT ARMOR ZONE:</b>");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < _paintChannelLabels.Length; i++)
            {
                Color slotCol = AC4ColorConfig.ParseHex(GetPaintChannelHex(cols, i), Color.gray);
                GUI.backgroundColor = _paintSlotIdx == i ? new Color(0.45f, 0.95f, 0.78f) : Color.white;
                if (GUILayout.Button(_paintChannelLabels[i], GUILayout.Height(26)))
                {
                    _paintSlotIdx = i;
                    _paintCachedSlot = -1;
                }
                GUI.backgroundColor = Color.white;
                Rect lastR = GUILayoutUtility.GetLastRect();
                Color oldC = GUI.color;
                GUI.color = slotCol;
                GUI.DrawTexture(new Rect(lastR.x + 3, lastR.yMax - 5, lastR.width - 6, 3), Texture2D.whiteTexture);
                GUI.color = oldC;
            }
            GUILayout.EndHorizontal();

            string curHex = GetPaintChannelHex(cols, _paintSlotIdx);
            if (_paintCachedSlot != _paintSlotIdx || !string.Equals(_paintCachedHex, curHex, StringComparison.OrdinalIgnoreCase))
            {
                Color c = AC4ColorConfig.ParseHex(curHex, Color.gray);
                Color.RGBToHSV(c, out _paintH, out _paintS, out _paintV);
                _paintCachedSlot = _paintSlotIdx;
                _paintCachedHex = curHex;
                _hexInputBuf = curHex;
            }

            EnsurePaintTextures(_paintH);

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();

            // Left: Interactive 2D SV Box + Hue Bar
            Rect svRect = GUILayoutUtility.GetRect(156, 152, GUILayout.Width(156), GUILayout.Height(152));
            GUI.DrawTexture(svRect, _svPickerTex, ScaleMode.StretchToFill);
            float dotX = svRect.x + _paintS * svRect.width;
            float dotY = svRect.y + (1f - _paintV) * svRect.height;
            GUI.color = _paintV > 0.5f ? Color.black : Color.white;
            GUI.Box(new Rect(dotX - 5, dotY - 5, 10, 10), "");
            GUI.color = Color.white;

            GUILayout.Space(6);
            Rect hueRect = GUILayoutUtility.GetRect(26, 152, GUILayout.Width(26), GUILayout.Height(152));
            GUI.DrawTexture(hueRect, _hueBarTex, ScaleMode.StretchToFill);
            float hY = hueRect.y + (1f - _paintH) * hueRect.height;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(hueRect.x - 2, hY - 2, hueRect.width + 4, 4), _swatchWhiteTex);

            bool hsvEdited = false;
            bool hsvReleased = false;
            Event ev = Event.current;
            if (ev != null && ev.button == 0 && (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag || ev.type == EventType.MouseUp))
            {
                if (svRect.Contains(ev.mousePosition))
                {
                    _paintS = Mathf.Clamp01((ev.mousePosition.x - svRect.x) / svRect.width);
                    _paintV = Mathf.Clamp01(1f - (ev.mousePosition.y - svRect.y) / svRect.height);
                    hsvEdited = true;
                    hsvReleased = ev.type == EventType.MouseUp;
                    if (ev.type != EventType.MouseUp) ev.Use();
                }
                else if (hueRect.Contains(ev.mousePosition))
                {
                    _paintH = Mathf.Clamp01(1f - (ev.mousePosition.y - hueRect.y) / hueRect.height);
                    hsvEdited = true;
                    hsvReleased = ev.type == EventType.MouseUp;
                    if (ev.type != EventType.MouseUp) ev.Use();
                }
            }

            if (hsvEdited)
            {
                Color picked = Color.HSVToRGB(_paintH, _paintS, _paintV);
                string newHex = "#" + ColorUtility.ToHtmlStringRGB(picked);
                SetPaintChannelHex(cols, _paintSlotIdx, newHex);
                _paintCachedHex = newHex;
                _hexInputBuf = newHex;
                if (hsvReleased)
                {
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
            }

            GUILayout.Space(12);

            // Right: Live Preview Swatch, Hex Code Box, Copy/Paste, RGB fine tuning, Quick Swatches
            GUILayout.BeginVertical();
            Color liveCol = Color.HSVToRGB(_paintH, _paintS, _paintV);
            GUILayout.BeginHorizontal();
            Color oldGui = GUI.color;
            GUI.color = liveCol;
            GUILayout.Box("", GUILayout.Width(54), GUILayout.Height(28));
            GUI.color = oldGui;
            GUILayout.Space(6);
            _hexInputBuf = GUILayout.TextField(_hexInputBuf ?? curHex, 9, GUILayout.Width(84), GUILayout.Height(26));
            if (GUILayout.Button("SET HEX", GUILayout.Width(70), GUILayout.Height(26)))
            {
                string fmt = _hexInputBuf.StartsWith("#") ? _hexInputBuf : "#" + _hexInputBuf;
                if (ColorUtility.TryParseHtmlString(fmt, out var parsed))
                {
                    string cleanHex = "#" + ColorUtility.ToHtmlStringRGB(parsed);
                    SetPaintChannelHex(cols, _paintSlotIdx, cleanHex);
                    _paintCachedSlot = -1;
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
            }
            if (GUILayout.Button("COPY", GUILayout.Width(52), GUILayout.Height(26)))
                _copiedColorHex = GetPaintChannelHex(cols, _paintSlotIdx);
            if (GUILayout.Button("PASTE", GUILayout.Width(56), GUILayout.Height(26)))
            {
                SetPaintChannelHex(cols, _paintSlotIdx, _copiedColorHex);
                _paintCachedSlot = -1;
                AC4SaveData.Save();
                AC4GarageLogic.RefreshPreview();
            }
            if (GUILayout.Button("APPLY ALL", GUILayout.Width(76), GUILayout.Height(26)))
            {
                AC4SaveData.Save();
                AC4GarageLogic.RefreshPreview();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            int r255 = Mathf.RoundToInt(liveCol.r * 255f);
            int g255 = Mathf.RoundToInt(liveCol.g * 255f);
            int b255 = Mathf.RoundToInt(liveCol.b * 255f);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"R {r255:000}", GUILayout.Width(46));
            float nr = GUILayout.HorizontalSlider(liveCol.r, 0f, 1f, GUILayout.Width(100));
            GUILayout.Label($"G {g255:000}", GUILayout.Width(46));
            float ng = GUILayout.HorizontalSlider(liveCol.g, 0f, 1f, GUILayout.Width(100));
            GUILayout.Label($"B {b255:000}", GUILayout.Width(46));
            float nb = GUILayout.HorizontalSlider(liveCol.b, 0f, 1f, GUILayout.Width(100));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(nr - liveCol.r) > 0.004f || Mathf.Abs(ng - liveCol.g) > 0.004f || Mathf.Abs(nb - liveCol.b) > 0.004f)
            {
                Color rgbCol = new Color(nr, ng, nb, 1f);
                Color.RGBToHSV(rgbCol, out _paintH, out _paintS, out _paintV);
                string newHex = "#" + ColorUtility.ToHtmlStringRGB(rgbCol);
                SetPaintChannelHex(cols, _paintSlotIdx, newHex);
                _paintCachedHex = newHex;
                _hexInputBuf = newHex;
                if (ev != null && ev.type == EventType.MouseUp)
                {
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
            }

            GUILayout.Space(6);
            GUILayout.Label("QUICK TACTICAL SWATCHES:");
            GUILayout.BeginHorizontal();
            for (int si = 0; si < _quickSwatches.Length; si++)
            {
                var sw = _quickSwatches[si];
                Color swCol = AC4ColorConfig.ParseHex(sw.hex, Color.gray);
                GUI.backgroundColor = swCol;
                if (GUILayout.Button("", GUILayout.Width(32), GUILayout.Height(22)))
                {
                    SetPaintChannelHex(cols, _paintSlotIdx, sw.hex);
                    _paintCachedSlot = -1;
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
                if ((si + 1) % 12 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawTuningTab()
        {
            GUILayout.Label("<b>REGULATION PRESET</b>");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < AC4RegulationDB.All.Length; i++)
            {
                var rp = AC4RegulationDB.All[i];
                bool sel = AC4SaveData.Current.regulation == rp.id;
                GUI.backgroundColor = sel ? new Color(0.32f, 0.90f, 0.65f) : Color.white;
                if (GUILayout.Button(rp.label, GUILayout.Height(24)))
                {
                    AC4SaveData.Current.regulation = rp.id;
                    AC4SaveData.Save();
                    AC4Session.SetToast($"{rp.label}: {rp.summary}", 2.8f);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.Label($"<size=11>{AC4RegulationDB.Current.summary}</size>");

            GUILayout.Space(6);
            GUILayout.Label($"<b>FRS MEMORY TUNING</b>  <size=11>(COAM: {AC4SaveData.Current.credits:N0}{(AC4SaveData.Current.unlockAllParts ? " [FREE]" : "")})</size>");
            var frs = AC4SaveData.Current.activeLoadout.frsTuning;
            if (frs == null || frs.Length < 32) { frs = new int[32]; AC4SaveData.Current.activeLoadout.frsTuning = frs; }
            for (int i = 0; i < AC4FrsDB.Slots.Length; i++)
            {
                var sl = AC4FrsDB.Slots[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{sl.label} ({frs[sl.index]}/50)", GUILayout.Width(190));
                int v = Mathf.RoundToInt(GUILayout.HorizontalSlider(frs[sl.index], 0, 50));
                GUILayout.Label($"<size=10>{sl.coamPerPoint:N0}/pt</size>", GUILayout.Width(68));
                if (v != frs[sl.index])
                    AC4FrsDB.TrySetPoint(sl.index, v, out _);
                GUILayout.EndHorizontal();
            }
        }

        private void DrawArenaAndMoreTab()
        {
            _orderScroll = GUILayout.BeginScrollView(_orderScroll, GUILayout.Height(Screen.height - 295));
            var st = AC4SaveData.Current;
            var lo = st.activeLoadout;

            GUILayout.BeginVertical("box");
            GUILayout.Label("<b>GAMEPLAY &amp; OST OPTIONS</b>");
            GUILayout.BeginHorizontal();
            st.vobOnDeploy = GUILayout.Toggle(st.vobOnDeploy, "VOB Drop-In [J]");
            st.allowWallKick = GUILayout.Toggle(st.allowWallKick, "Wall-Kick QB");
            st.killRecoveryEnabled = GUILayout.Toggle(st.killRecoveryEnabled, "Kill AP/Ammo Recovery");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            st.bgmEnabled = GUILayout.Toggle(st.bgmEnabled, $"Dynamic BGM ({(AC4MusicManager.HasAnyTracks ? AC4MusicManager.CurrentTrackName : "no tracks in Assets/bgm")})", GUILayout.Width(330));
            st.bgmVolume = GUILayout.HorizontalSlider(st.bgmVolume, 0f, 1f, GUILayout.Width(160));
            if (GUILayout.Button("RESCAN", GUILayout.Width(72))) AC4MusicManager.EnsureScanned(true);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(6);
            GUILayout.BeginVertical("box");
            GUILayout.Label("<b>EMBLEMS / DECALS</b> <size=10>(Drop PNGs into Assets/emblems/)</size>");
            AC4EmblemManager.EnsureScanned();
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = string.IsNullOrEmpty(lo.emblemName) ? new Color(0.32f, 0.90f, 0.65f) : Color.white;
            if (GUILayout.Button("NONE", GUILayout.Width(72))) { lo.emblemName = ""; AC4SaveData.Save(); AC4GarageLogic.RefreshPreview(); }
            foreach (var en in AC4EmblemManager.AvailableNames)
            {
                GUI.backgroundColor = lo.emblemName == en ? new Color(0.32f, 0.90f, 0.65f) : Color.white;
                if (GUILayout.Button(en, GUILayout.Width(96))) { lo.emblemName = en; AC4SaveData.Save(); AC4GarageLogic.RefreshPreview(); }
            }
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("REFRESH", GUILayout.Width(72))) AC4EmblemManager.EnsureScanned(true);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(6);
            GUILayout.BeginVertical("box");
            GUILayout.Label("<b>LOADOUT SHARE CODE</b>");
            _shareCodeBuf = GUILayout.TextField(_shareCodeBuf);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("EXPORT TO BOX / CLIPBOARD", GUILayout.Height(22)))
            {
                _shareCodeBuf = AC4ShareCode.Export(lo);
                GUIUtility.systemCopyBuffer = _shareCodeBuf;
                _shareStatus = "Exported to clipboard!";
            }
            if (GUILayout.Button("IMPORT CODE", GUILayout.Height(22)))
            {
                if (AC4ShareCode.TryImport(_shareCodeBuf, out var imp, out var err))
                {
                    AC4SaveData.UnlockLoadoutParts(imp);
                    st.activeLoadout = imp;
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                    _shareStatus = $"Imported '{imp.name}'!";
                }
                else _shareStatus = err;
            }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_shareStatus)) GUILayout.Label($"<size=10>{_shareStatus}</size>");
            GUILayout.EndVertical();

            GUILayout.Space(6);
            GUILayout.BeginVertical("box");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>ORDER MATCH (ARENA)</b>  —  YOUR RANK: #{st.orderMatchRank}  |  WINS: {st.orderMatchWins}");
            _orderTwoVsTwo = GUILayout.Toggle(_orderTwoVsTwo, "2v2 WINGMAN", GUILayout.Width(110));
            GUILayout.EndHorizontal();
            foreach (var op in AC4OrderMatchManager.Roster)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>#{op.rank}</b> {op.callsign} — {op.nextName} <size=10>[{op.org}]  {op.reward:N0} COAM</size>");
                GUI.backgroundColor = op.rank <= 3 ? new Color(1f, 0.45f, 0.35f) : new Color(0.32f, 0.85f, 0.65f);
                if (GUILayout.Button("LAUNCH DUEL", GUILayout.Width(110), GUILayout.Height(22)))
                    AC4OrderMatchManager.StartMatch(op.rank, _orderTwoVsTwo);
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            GUILayout.EndScrollView();
        }

        private void DrawStabilizersTab()
        {
            var lo = AC4SaveData.Current.activeLoadout;
            var sp = AC4Catalog.ComputeSpecs(lo);

            // Live 2D Center of Gravity (CoG) Visualizer Banner
            GUILayout.BeginHorizontal(GUI.skin.box);
            Rect cogBox = GUILayoutUtility.GetRect(92f, 92f, GUILayout.Width(92f), GUILayout.Height(92f));
            GUI.color = new Color(0.05f, 0.08f, 0.07f, 0.95f);
            GUI.DrawTexture(cogBox, Texture2D.whiteTexture);
            float midX = cogBox.x + cogBox.width * 0.5f;
            float midY = cogBox.y + cogBox.height * 0.5f;
            GUI.color = new Color(0.25f, 0.55f, 0.45f, 0.65f);
            GUI.DrawTexture(new Rect(cogBox.x + 4f, midY - 0.5f, cogBox.width - 8f, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(midX - 0.5f, cogBox.y + 4f, 1f, cogBox.height - 8f), Texture2D.whiteTexture);
            float rawDotX = midX + Mathf.Clamp(sp.cogRawX / 100f, -1f, 1f) * 38f;
            float rawDotY = midY - Mathf.Clamp(sp.cogRawZ / 100f, -1f, 1f) * 38f;
            GUI.color = new Color(1f, 0.68f, 0.22f, 0.65f);
            GUI.DrawTexture(new Rect(rawDotX - 3f, rawDotY - 3f, 6f, 6f), Texture2D.whiteTexture);
            float finDotX = midX + Mathf.Clamp(sp.cogX / 100f, -1f, 1f) * 38f;
            float finDotY = midY - Mathf.Clamp(sp.cogZ / 100f, -1f, 1f) * 38f;
            GUI.color = sp.stabilityFactor >= 0.90f ? new Color(0.32f, 1f, 0.62f, 1f) : new Color(1f, 0.35f, 0.3f, 1f);
            GUI.DrawTexture(new Rect(finDotX - 4f, finDotY - 4f, 8f, 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginVertical();
            GUILayout.Label($"<b>CENTER OF GRAVITY (CoG) &amp; STABILITY</b>");
            GUILayout.Label($"Balanced CoG: X={sp.cogX:+0.0;-0.0;0.0} (L/R)   Z={sp.cogZ:+0.0;-0.0;0.0} (Aft/Fore)   |   Offset: {sp.cogOffset:F1}");
            GUILayout.Label($"Raw Chassis CoG: X={sp.cogRawX:+0.0;-0.0;0.0}, Z={sp.cogRawZ:+0.0;-0.0;0.0}   |   Stability: {sp.stabilityFactor * 100f:F0}%   |   Stab WT: {sp.stabilizerWeight}");
            GUILayout.Label("<size=10>Equip L/R or Fore/Aft Stabilizers to pull the bright CoG dot back onto the center crosshairs.</size>");
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(205));
            for (int i = 0; i < _stabSlots.Length; i++)
            {
                GUI.backgroundColor = (i == _selStabIdx) ? new Color(0.3f, 0.85f, 0.65f) : Color.white;
                lo.stabilizers.TryGetValue(_stabSlots[i].key, out int curId);
                var p = AC4Catalog.GetPart(_stabSlots[i].cat, curId);
                string dInfo = "";
                if (p != null && AC4Catalog.GetStabilizerContribution(_stabSlots[i].key, p, out float sx, out float sz))
                    dInfo = $" ({sx:+0;-0;0},{sz:+0;-0;0})";
                if (GUILayout.Button($"{_stabSlots[i].label}: {(p != null ? p.name + dInfo : "NONE")}", GUILayout.Height(22)))
                    _selStabIdx = i;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndVertical();

            GUILayout.BeginVertical();
            var s = _stabSlots[_selStabIdx];
            var list = AC4Catalog.GetParts(s.cat);
            _stabScroll = GUILayout.BeginScrollView(_stabScroll, GUILayout.Height(Screen.height - 390));
            if (GUILayout.Button("-- NONE --", GUILayout.Height(24)))
            {
                lo.stabilizers[s.key] = 0; AC4SaveData.Save(); AC4GarageLogic.RefreshPreview();
            }
            foreach (var p in list)
            {
                bool owned = AC4SaveData.IsOwned(p.category, p.id);
                string tag = owned ? "[OWNED]" : $"[BUY: {p.price:N0}]";
                AC4Catalog.GetStabilizerContribution(s.key, p, out float dx, out float dz);
                if (GUILayout.Button($"{p.name}  {tag} (WT:{p.weight}  dX:{dx:+0.0;-0.0;0.0}  dZ:{dz:+0.0;-0.0;0.0})", GUILayout.Height(26)))
                    AC4GarageLogic.EquipPart(p, s.variant);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private Vector2 _afScroll;

        private void DrawArmsFortsTab()
        {
            _afScroll = GUILayout.BeginScrollView(_afScroll, GUILayout.Height(Screen.height - 295));
            AC4AfCheatWindow.DrawArmsFortPanelContents();
            GUILayout.EndScrollView();
        }

        private void DrawFooterSpecs(AC4Specs sp)
        {
            GUILayout.Box(
                $"AP: {sp.totalAP}  |  WT: {sp.totalWeight}/{sp.maxPayload} (STAB {sp.stabilizerWeight}){(sp.overweight ? " [OVERWEIGHT]" : "")}  |  " +
                $"EN LOAD: {sp.totalEnDrain}/{sp.enOutput} ({sp.enLoadRatio * 100f:F0}%)  REC: {sp.enRecovery}{(sp.enDeficit ? " [EN DEFICIT]" : "")}\n" +
                $"CoG: ({sp.cogX:+0;-0;0}, {sp.cogZ:+0;-0;0})  STAB: {sp.stabilityFactor * 100f:F0}%  |  PA: {sp.paMax:F0}  |  " +
                $"CRUISE: {sp.maxMoveSpeed * 3.6f:F0} km/h  |  OB CAP: {sp.obMaxSpeed * 3.6f:F0} km/h (M {sp.obMaxSpeed / 340.3f:F2})");
        }

        private int GetCurrentSlotPartId(AC4Loadout lo, string cat, int variant)
        {
            return cat switch
            {
                "head" => lo.headId,
                "core" => lo.coreId,
                "arms" => lo.armsId,
                "legs" => lo.legsId,
                "fcs" => lo.fcsId,
                "generator" => lo.generatorId,
                "booster" => lo.boosterId,
                "backbooster" => lo.backBoosterId,
                "sidebooster" => lo.sideBoosterId,
                "overedbooster" => lo.overedBoosterId,
                "arm_unit" => variant == 1 ? lo.armUnitLId : (variant == 2 ? lo.hangerRId : (variant == 3 ? lo.hangerLId : lo.armUnitRId)),
                "back_unit" => variant == 1 ? lo.backUnitLId : lo.backUnitRId,
                "shoulder" => lo.shoulderId,
                _ => 0,
            };
        }
    }
}
