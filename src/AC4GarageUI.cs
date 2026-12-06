using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4GarageUI : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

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

        public static void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen)
            {
                AC4GarageLogic.EnsurePreview();
                if (AC4Session.PlayerNext != null) AC4Session.PlayerNext.SetActive(false);
            }
            else
            {
                AC4GarageLogic.DestroyPreview();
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
            GUI.color = new Color(0.03f, 0.06f, 0.05f, 0.94f);
            GUI.DrawTexture(new Rect(18, 18, 700, Screen.height - 36), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.backgroundColor = new Color(0.18f, 0.28f, 0.24f, 1f);
            GUI.Box(new Rect(18, 18, 700, Screen.height - 36), "");
            GUI.backgroundColor = Color.white;
            GUILayout.BeginArea(new Rect(28, 26, 680, Screen.height - 52));

            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b><size=17>ARMORED CORE 4  //  NEXT GARAGE</size></b>  |  COAM: {AC4SaveData.Current.credits:N0}");
            GUILayout.FlexibleSpace();
            bool freeBuild = AC4SaveData.Current.unlockAllParts;
            GUI.backgroundColor = freeBuild ? new Color(0.35f, 0.85f, 0.65f) : Color.white;
            if (GUILayout.Button(freeBuild ? "FREE BUILD: ON" : "FREE BUILD: OFF", GUILayout.Width(120), GUILayout.Height(26)))
            {
                AC4SaveData.Current.unlockAllParts = !freeBuild;
                AC4SaveData.Save();
            }
            GUI.backgroundColor = Color.white;
            if (AC4Session.PlayerMotor != null && GUILayout.Button("UNSTUCK [K]", GUILayout.Width(100), GUILayout.Height(26)))
            {
                AC4Session.PlayerMotor.Unstuck();
            }
            if (GUILayout.Button("TEST DEPLOY [F9/Ins]", GUILayout.Width(155), GUILayout.Height(26)))
            {
                Toggle();
                if (!AC4Session.IsPiloting) AC4Session.ToggleDeployOrBoard();
            }
            if (GUILayout.Button("CLOSE [F8/Home]", GUILayout.Width(120), GUILayout.Height(26)))
                Toggle();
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

            GUILayout.EndArea();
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
            _partScroll = GUILayout.BeginScrollView(_partScroll, GUILayout.Height(Screen.height - 255));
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
            if (presets == null) return;
            _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(Screen.height - 245));
            foreach (var pr in presets)
            {
                int cost = AC4SaveData.ComputePresetMissingCost(pr);
                string costStr = cost <= 0 ? "OWNED" : $"{cost:N0} COAM";
                string tag = pr.rank > 0 ? $"[RANK {pr.rank}] {pr.pilot} // {pr.name} ({pr.org})  [{costStr}]" : $"[SCHEMATIC] {pr.name} ({pr.pilot})  [{costStr}]";
                if (GUILayout.Button(tag, GUILayout.Height(30)))
                {
                    if (AC4SaveData.TryBuyAndEquipPreset(pr))
                    {
                        AC4GarageLogic.RefreshPreview();
                        AC4SfxBank.Play2D("se_menu", 1, 0.7f);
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
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(185));
            for (int i = 0; i < _stabSlots.Length; i++)
            {
                GUI.backgroundColor = (i == _selStabIdx) ? new Color(0.3f, 0.85f, 0.65f) : Color.white;
                lo.stabilizers.TryGetValue(_stabSlots[i].key, out int curId);
                var p = AC4Catalog.GetPart(_stabSlots[i].cat, curId);
                if (GUILayout.Button($"{_stabSlots[i].label}: {(p != null ? p.name : "NONE")}", GUILayout.Height(24)))
                    _selStabIdx = i;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndVertical();

            GUILayout.BeginVertical();
            var s = _stabSlots[_selStabIdx];
            var list = AC4Catalog.GetParts(s.cat);
            _stabScroll = GUILayout.BeginScrollView(_stabScroll, GUILayout.Height(Screen.height - 255));
            if (GUILayout.Button("-- NONE --", GUILayout.Height(24)))
            {
                lo.stabilizers[s.key] = 0; AC4SaveData.Save(); AC4GarageLogic.RefreshPreview();
            }
            foreach (var p in list)
            {
                bool owned = AC4SaveData.IsOwned(p.category, p.id);
                string tag = owned ? "[OWNED]" : $"[BUY: {p.price:N0}]";
                if (GUILayout.Button($"{p.name}  {tag} (WT:{p.weight})", GUILayout.Height(26)))
                    AC4GarageLogic.EquipPart(p, s.variant);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawFooterSpecs(AC4Specs sp)
        {
            GUILayout.Box(
                $"AP: {sp.totalAP}   |   WT: {sp.totalWeight}/{sp.maxPayload}{(sp.overweight ? " [OVERWEIGHT]" : "")}   |   " +
                $"EN REC: {sp.enRecovery} / CAP: {sp.enCapacity}   |   PA: {sp.paMax:F0}   |   MAX SPD: {sp.maxMoveSpeed * 3.6f:F0} km/h");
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
