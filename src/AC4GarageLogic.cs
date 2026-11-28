using System;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4GarageLogic
    {
        public static GameObject PreviewRoot { get; private set; }
        public static Vector3 StagePos { get; private set; }
        public static float StageYaw { get; private set; }
        public static bool HasStage { get; private set; }

        private static AC4Animator _previewAnim;
        private static float _previewRotY = 205f;

        public static void EnsurePreview()
        {
            HasStage = false;
            RefreshPreview();
        }

        public static void RefreshPreview()
        {
            if (PreviewRoot != null)
                UnityEngine.Object.Destroy(PreviewRoot);

            if (!HasStage)
            {
                if (AC4Session.PlayerNext != null)
                {
                    StagePos = AC4Session.PlayerNext.transform.position;
                    StageYaw = AC4Session.PlayerNext.transform.eulerAngles.y;
                }
                else
                {
                    var c = AC4Camera.MainCam;
                    Vector3 fwd = c != null ? new Vector3(c.transform.forward.x, 0f, c.transform.forward.z).normalized : Vector3.forward;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                    Vector3 probe = c != null ? (c.transform.position + fwd * 18f) : Vector3.zero;
                    if (GameManager.gameState != GameState.Menu && GameManager.gameState != GameState.Uninitialized)
                    {
                        if (Physics.Raycast(probe + Vector3.up * 800f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            probe.y = Mathf.Max(Datum.LocalSeaY + 0.5f, hit.point.y);
                        else
                            probe.y = Mathf.Max(Datum.LocalSeaY + 0.5f, probe.y);
                    }
                    else if (c != null)
                    {
                        probe.y = c.transform.position.y - 4.8f;
                    }
                    StagePos = probe;
                    StageYaw = c != null ? c.transform.eulerAngles.y : 0f;
                }
                HasStage = true;
            }

            var lo = AC4SaveData.Current.activeLoadout;
            var h = AC4Assembler.Assemble(lo, withColliders: false);
            PreviewRoot = h.root;
            PreviewRoot.name = "AC4_Garage_Preview";
            PreviewRoot.transform.position = StagePos;
            PreviewRoot.transform.rotation = Quaternion.Euler(0f, StageYaw + _previewRotY, 0f);

            _previewAnim = PreviewRoot.AddComponent<AC4Animator>();
            _previewAnim.Init(h);
        }

        public static void DestroyPreview()
        {
            HasStage = false;
            if (PreviewRoot != null)
            {
                UnityEngine.Object.Destroy(PreviewRoot);
                PreviewRoot = null;
                _previewAnim = null;
            }
        }

        public static void TickPreview(float dt)
        {
            if (PreviewRoot == null) return;
            // Drag with RMB on preview area or spin gently in place on fixed grounded turntable!
            if (Input.GetMouseButton(1))
                _previewRotY -= Input.GetAxis("Mouse X") * 4.5f;
            else
                _previewRotY += dt * 14f;

            PreviewRoot.transform.position = StagePos;
            PreviewRoot.transform.rotation = Quaternion.Euler(0f, StageYaw + _previewRotY, 0f);
            _previewAnim?.UpdateMovementAndParts(Vector3.zero, 0f, true, false, 0, false, false, Vector3.zero, dt);
        }

        public static void EquipPart(AC4PartDef part, int slotVariant = 0)
        {
            if (part == null) return;
            if (!AC4SaveData.TryBuyOrEquip(part, out _)) return;

            var lo = AC4SaveData.Current.activeLoadout;
            switch (part.category)
            {
                case "head": lo.headId = part.id; break;
                case "core": lo.coreId = part.id; break;
                case "arms": lo.armsId = part.id; break;
                case "legs": lo.legsId = part.id; break;
                case "fcs": lo.fcsId = part.id; break;
                case "generator": lo.generatorId = part.id; break;
                case "booster": lo.boosterId = part.id; break;
                case "backbooster": lo.backBoosterId = part.id; break;
                case "sidebooster": lo.sideBoosterId = part.id; break;
                case "overedbooster": lo.overedBoosterId = part.id; break;
                case "arm_unit":
                    if (slotVariant == 1) lo.armUnitLId = part.id; else lo.armUnitRId = part.id;
                    break;
                case "back_unit":
                    if (slotVariant == 1) lo.backUnitLId = part.id; else lo.backUnitRId = part.id;
                    break;
                case "shoulder": lo.shoulderId = part.id; break;
                case "sub_head_top": lo.stabilizers["headTop"] = part.id; break;
                case "sub_head_side": lo.stabilizers[slotVariant == 1 ? "headSideL" : "headSideR"] = part.id; break;
                case "sub_core_upper": lo.stabilizers[slotVariant == 1 ? "coreUpperL" : "coreUpperR"] = part.id; break;
                case "sub_core_lower": lo.stabilizers[slotVariant == 1 ? "coreLowerL" : "coreLowerR"] = part.id; break;
                case "sub_arms": lo.stabilizers[slotVariant == 1 ? "armsL" : "armsR"] = part.id; break;
                case "sub_legs_back": lo.stabilizers["legsBack"] = part.id; break;
                case "sub_legs_upper": lo.stabilizers[slotVariant == 1 ? "legsUpperL" : "legsUpperR"] = part.id; break;
                case "sub_legs_middle": lo.stabilizers[slotVariant == 1 ? "legsMidL" : "legsMidR"] = part.id; break;
            }
            AC4SaveData.Save();
            RefreshPreview();
            AC4SfxBank.Play2D("se_menu", 1, 0.55f);
        }
    }
}
