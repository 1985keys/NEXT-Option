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
        };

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
                if (GUI.Button(new Rect(studioRect.xMax - 220f, botY, 102f, 24f), AC4GarageLogic.PauseSpin ? "RESUME SPIN" : "PAUSE SPIN"))
                    AC4GarageLogic.PauseSpin = !AC4GarageLogic.PauseSpin;
                if (GUI.Button(new Rect(studioRect.xMax - 110f, botY, 96f, 24f), "RESET VIEW"))
                    AC4GarageLogic.ResetPreviewView();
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
                AC4Difficulty[] diffs = { AC4Difficulty.Easy, AC4Difficulty.Normal, AC4Difficulty.Hard, AC4Difficulty.Raven };
                for (int d = 0; d < diffs.Length; d++)
                {
                    var diff = diffs[d];
                    bool sel = curDiff == diff;
                    GUI.backgroundColor = sel
                        ? (diff == AC4Difficulty.Raven ? new Color(1f, 0.35f, 0.3f)
                         : diff == AC4Difficulty.Hard ? new Color(1f, 0.72f, 0.25f)
                         : diff == AC4Difficulty.Normal ? new Color(0.3f, 0.88f, 0.62f)
                         : new Color(0.38f, 0.82f, 1f))
                        : Color.white;
                    if (GUILayout.Button(diff.ToString().ToUpperInvariant(), GUILayout.Width(64), GUILayout.Height(22)))
                    {
                        AC4SaveData.Current.difficulty = diff;
                        AC4SaveData.Save();
                    }
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                int pCnt = AC4Catalog.Data?.presets?.Count ?? 74;
                string[] tabs = { "ASSEMBLY", $"SCHEMATICS ({pCnt})", "PAINT & CAMO", "FRS TUNING", "STABILIZERS" };
                _tabIdx = GUILayout.Toolbar(_tabIdx, tabs, GUILayout.Height(28));
                GUILayout.Space(6);

                var specs = AC4Catalog.ComputeSpecs(AC4SaveData.Current.activeLoadout);

                if (_tabIdx == 0) DrawAssemblyTab(specs);
                else if (_tabIdx == 1) DrawSchematicsTab();
                else if (_tabIdx == 2) DrawPaintTab();
                else if (_tabIdx == 3) DrawTuningTab();
                else DrawStabilizersTab();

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
            _partScroll = GUILayout.BeginScrollView(_partScroll, GUILayout.Height(Screen.height - 295));
            if (curSlot.cat == "arm_unit" || curSlot.cat == "back_unit" || curSlot.cat == "shoulder")
            {
                if (GUILayout.Button("-- UNEQUIP / EMPTY --", GUILayout.Height(24)))
                {
                    if (curSlot.cat == "arm_unit" && curSlot.variant == 0) lo.armUnitRId = 0;
                    else if (curSlot.cat == "arm_unit" && curSlot.variant == 1) lo.armUnitLId = 0;
                    else if (curSlot.cat == "back_unit" && curSlot.variant == 0) lo.backUnitRId = 0;
                    else if (curSlot.cat == "back_unit" && curSlot.variant == 1) lo.backUnitLId = 0;
                    else if (curSlot.cat == "shoulder") lo.shoulderId = 0;
                    AC4SaveData.Save();
                    AC4GarageLogic.RefreshPreview();
                }
            }
            foreach (var p in parts)
            {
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

        private void DrawPaintTab()
        {
            var cols = AC4SaveData.Current.activeLoadout.colors;
            GUILayout.Label("<b>OFFICIAL AC4 COLOR SCHEMES:</b>");
            _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(180));
            if (AC4Catalog.Data?.palettes != null)
            {
                GUILayout.BeginHorizontal();
                int cnt = 0;
                foreach (var pal in AC4Catalog.Data.palettes)
                {
                    if (GUILayout.Button($"COLOR {pal.id}", GUILayout.Width(92), GUILayout.Height(26)))
                    {
                        cols.baseHex = pal.@base; cols.aidHex = pal.aid;
                        cols.supportHex = pal.support; cols.optionalHex = pal.optional;
                        cols.jointHex = pal.joint; cols.eyeHex = pal.eye;
                        AC4SaveData.Save();
                        AC4GarageLogic.RefreshPreview();
                    }
                    cnt++;
                    if (cnt % 6 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8);
            DrawColorSliderRow("MAIN ARMOR", ref cols.baseHex);
            DrawColorSliderRow("SUB / AID", ref cols.aidHex);
            DrawColorSliderRow("SUPPORT", ref cols.supportHex);
            DrawColorSliderRow("OPTIONAL", ref cols.optionalHex);
            DrawColorSliderRow("JOINT / FRAME", ref cols.jointHex);
            DrawColorSliderRow("EYE & KOJIMA", ref cols.eyeHex);
        }

        private void DrawColorSliderRow(string label, ref string hex)
        {
            Color c = AC4ColorConfig.ParseHex(hex, Color.gray);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(105));
            Color prevBg = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, 1f);
            GUILayout.Box("", GUILayout.Width(24), GUILayout.Height(18));
            GUI.color = prevBg;
            GUILayout.Label("R", GUILayout.Width(14)); c.r = GUILayout.HorizontalSlider(c.r, 0f, 1f, GUILayout.Width(124));
            GUILayout.Label("G", GUILayout.Width(14)); c.g = GUILayout.HorizontalSlider(c.g, 0f, 1f, GUILayout.Width(124));
            GUILayout.Label("B", GUILayout.Width(14)); c.b = GUILayout.HorizontalSlider(c.b, 0f, 1f, GUILayout.Width(124));
            string newHex = "#" + ColorUtility.ToHtmlStringRGB(c);
            bool changed = !string.Equals(newHex, hex, StringComparison.OrdinalIgnoreCase);
            if (changed) hex = newHex;
            if ((changed && Event.current != null && Event.current.type == EventType.MouseUp) || GUILayout.Button("APPLY", GUILayout.Width(60)))
            {
                AC4SaveData.Save();
                AC4GarageLogic.RefreshPreview();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTuningTab()
        {
            var frs = AC4SaveData.Current.activeLoadout.frsTuning;
            (string lbl, int idx)[] entries =
            {
                ("EN OUTPUT", 0), ("EN CAPACITY", 1), ("PA RECTIFICATION", 2), ("LOAD CAPACITY", 3),
                ("MAIN HORIZ BOOST", 16), ("MAIN VERT BOOST", 17), ("SIDE BOOST", 18), ("BACK BOOST", 19),
                ("MAIN QUICK BOOST", 20), ("SIDE QUICK BOOST", 21), ("BACK QUICK BOOST", 22), ("OVERED BOOST", 23),
                ("TURN PERFORMANCE", 26), ("MOVE PERFORMANCE", 24),
            };
            foreach (var e in entries)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{e.lbl} ({frs[e.idx]}/50)", GUILayout.Width(180));
                int v = Mathf.RoundToInt(GUILayout.HorizontalSlider(frs[e.idx], 0, 50));
                if (v != frs[e.idx]) { frs[e.idx] = v; AC4SaveData.Save(); }
                GUILayout.EndHorizontal();
            }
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
                "arm_unit" => variant == 1 ? lo.armUnitLId : lo.armUnitRId,
                "back_unit" => variant == 1 ? lo.backUnitLId : lo.backUnitRId,
                "shoulder" => lo.shoulderId,
                _ => 0,
            };
        }
    }
}
