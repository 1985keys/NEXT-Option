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

        private const int StudioLayer = 29;
        private static AC4Animator _previewAnim;
        private static float _previewRotY = 205f;
        private static float _studioPitch = 8f;
        private static float _studioFocusY = 5.4f;
        private static float _studioBaseDist = 16.5f;
        public static float PreviewZoom = 0f;
        public static bool PauseSpin = false;

        private static GameObject _studioRig;
        private static GameObject _studioCamObj;
        private static Camera _studioCam;
        private static RenderTexture _studioRT;

        public static bool UseStudioRenderTexture =>
            GameManager.gameState == GameState.Menu
            || GameManager.gameState == GameState.Uninitialized
            || CameraStateManager.i == null;

        public static RenderTexture StudioRenderTexture => _studioRT;

        public static void ResetPreviewView()
        {
            _previewRotY = 205f;
            _studioPitch = 8f;
            PreviewZoom = 0f;
        }

        public static void EnsurePreview()
        {
            HasStage = false;
            PreviewZoom = 0f;
            _studioPitch = 8f;
            RefreshPreview();
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
        }

        public static void EnsureStudioCameraSize(int reqW, int reqH)
        {
            if (!UseStudioRenderTexture) return;
            float aspect = (float)Mathf.Max(1, reqW) / Mathf.Max(1, reqH);
            int w = Mathf.Clamp(reqW, 384, 1920);
            int h = Mathf.Clamp(Mathf.RoundToInt(w / Mathf.Max(0.25f, aspect)), 384, 1080);
            w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 384, 1920);

            bool recreated = false;
            if (_studioRT == null || !_studioRT.IsCreated() || Mathf.Abs(_studioRT.width - w) > 8 || Mathf.Abs(_studioRT.height - h) > 8)
            {
                if (_studioCam != null) _studioCam.targetTexture = null;
                if (_studioRT != null)
                {
                    _studioRT.Release();
                    UnityEngine.Object.Destroy(_studioRT);
                }
                _studioRT = new RenderTexture(w, h, 24, RenderTextureFormat.Default)
                {
                    antiAliasing = 2,
                    name = "AC4_MenuStudioRT"
                };
                _studioRT.Create();
                recreated = true;
            }

            if (_studioRig == null)
            {
                _studioRig = new GameObject("AC4_MenuStudioRig") { hideFlags = HideFlags.DontSave };
                _studioRig.transform.position = StagePos;
                _studioRig.transform.rotation = Quaternion.identity;

                // Main directional key light over the camera's left shoulder onto the front of the NEXT
                var dirGo = new GameObject("AC4_StudioDirKey");
                dirGo.transform.SetParent(_studioRig.transform, false);
                dirGo.transform.rotation = Quaternion.Euler(30f, 24f, 0f);
                var dirL = dirGo.AddComponent<Light>();
                dirL.type = LightType.Directional;
                dirL.intensity = 1.65f;
                dirL.color = new Color(1.0f, 0.98f, 0.95f);
                dirL.shadows = LightShadows.None;
                dirL.cullingMask = 1 << StudioLayer;

                // Cool fill & warm rim point lights scaled for URP physical attenuation at ~14m
                var fillGo = new GameObject("AC4_StudioFill");
                fillGo.transform.SetParent(_studioRig.transform, false);
                fillGo.transform.localPosition = new Vector3(11f, 7f, -10f);
                var fillL = fillGo.AddComponent<Light>();
                fillL.type = LightType.Point;
                fillL.range = 55f;
                fillL.intensity = 220f;
                fillL.color = new Color(0.68f, 0.85f, 1.0f);
                fillL.cullingMask = 1 << StudioLayer;

                var rimGo = new GameObject("AC4_StudioRim");
                rimGo.transform.SetParent(_studioRig.transform, false);
                rimGo.transform.localPosition = new Vector3(-9f, 12f, 10f);
                var rimL = rimGo.AddComponent<Light>();
                rimL.type = LightType.Point;
                rimL.range = 55f;
                rimL.intensity = 280f;
                rimL.color = new Color(1.0f, 0.84f, 0.68f);
                rimL.cullingMask = 1 << StudioLayer;
            }
            _studioRig.transform.position = StagePos;

            if (_studioCamObj == null)
            {
                _studioCamObj = new GameObject("AC4_MenuStudioCam") { hideFlags = HideFlags.DontSave };
                _studioCamObj.transform.SetParent(_studioRig.transform, false);
                _studioCam = _studioCamObj.AddComponent<Camera>();
                _studioCam.clearFlags = CameraClearFlags.SolidColor;
                _studioCam.backgroundColor = new Color(0.035f, 0.055f, 0.068f, 1f);
                _studioCam.cullingMask = 1 << StudioLayer;
                _studioCam.fieldOfView = 40f;
                _studioCam.nearClipPlane = 0.25f;
                _studioCam.farClipPlane = 200f;
                _studioCam.depth = -50f;
                _studioCam.useOcclusionCulling = false;
                _studioCam.allowHDR = true;
                recreated = true;
            }
            ApplyStudioLighting(AC4SaveData.Current?.garageLighting ?? AC4GarageLighting.LineArkDaylight);
            if (_studioCam != null)
            {
                _studioCam.targetTexture = _studioRT;
                _studioCam.aspect = aspect;
                _studioCam.enabled = true;
                UpdateStudioCameraTransform();
                if (recreated)
                    _studioCam.Render();
            }
        }

        private static void UpdateStudioCameraTransform()
        {
            if (_studioCam == null) return;
            Vector3 focus = StagePos + Vector3.up * _studioFocusY;
            float dist = Mathf.Clamp(_studioBaseDist + PreviewZoom, 8.5f, 32f);
            Quaternion pitchRot = Quaternion.Euler(_studioPitch, 0f, 0f);
            _studioCam.transform.position = focus + pitchRot * (Vector3.back * dist);
            _studioCam.transform.LookAt(focus);
        }

        public static void RefreshPreview()
        {
            if (PreviewRoot != null)
                UnityEngine.Object.Destroy(PreviewRoot);

            if (!HasStage)
            {
                if (UseStudioRenderTexture)
                {
                    StagePos = new Vector3(0f, -2500f, 0f);
                    StageYaw = 0f;
                }
                else if (AC4Session.PlayerNext != null)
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
                    if (Physics.Raycast(probe + Vector3.up * 800f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        probe.y = Mathf.Max(Datum.LocalSeaY + 0.5f, hit.point.y);
                    else
                        probe.y = Mathf.Max(Datum.LocalSeaY + 0.5f, probe.y);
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
            _previewAnim.UpdateMovementAndParts(Vector3.zero, 0f, true, false, 0, false, false, Vector3.zero, 0.016f);
            AC4EmblemManager.ApplyToAssembly(h, lo?.emblemName ?? "");

            var rends = PreviewRoot.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(PreviewRoot.transform.position + Vector3.up * 5.2f, new Vector3(4f, 9f, 4f));
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null) continue;
                r.enabled = true;
                r.forceRenderingOff = false;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                if (r.bounds.size.sqrMagnitude > 0.0001f)
                {
                    if (!hasBounds) { b = r.bounds; hasBounds = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
            if (hasBounds)
            {
                _studioFocusY = Mathf.Clamp(b.center.y - StagePos.y, 2.5f, 9.5f);
                float ext = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z));
                _studioBaseDist = Mathf.Clamp(ext * 1.48f, 13.5f, 24.5f);
            }

            if (UseStudioRenderTexture)
            {
                SetLayerRecursively(PreviewRoot, StudioLayer);
                int reqW = Mathf.Max(420, Screen.width - 744);
                int reqH = Mathf.Max(420, Screen.height - 36);
                EnsureStudioCameraSize(reqW, reqH);
                AC4Plugin.Log?.LogInfo($"AC4 Studio Preview assembled '{lo?.name}' rends={rends.Length} focusY={_studioFocusY:F1} dist={_studioBaseDist:F1} rt={_studioRT?.width}x{_studioRT?.height}");
            }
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
            if (_studioCam != null) _studioCam.targetTexture = null;
            if (_studioCamObj != null)
            {
                UnityEngine.Object.Destroy(_studioCamObj);
                _studioCamObj = null;
                _studioCam = null;
            }
            if (_studioRig != null)
            {
                UnityEngine.Object.Destroy(_studioRig);
                _studioRig = null;
            }
            if (_studioRT != null)
            {
                _studioRT.Release();
                UnityEngine.Object.Destroy(_studioRT);
                _studioRT = null;
            }
        }

        public static void TickPreview(float dt)
        {
            if (PreviewRoot == null) return;
            bool inViewport = Input.mousePosition.x > 722f;
            if (Input.GetMouseButton(1) || (UseStudioRenderTexture && inViewport && Input.GetMouseButton(0)))
            {
                _previewRotY -= Input.GetAxis("Mouse X") * 4.5f;
                if (UseStudioRenderTexture)
                    _studioPitch = Mathf.Clamp(_studioPitch - Input.GetAxis("Mouse Y") * 3.0f, -20f, 38f);
            }
            else if (!PauseSpin)
            {
                _previewRotY += dt * 14f;
            }

            if (inViewport)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                    PreviewZoom = Mathf.Clamp(PreviewZoom - scroll * 10f, -6.0f, 11.0f);
            }

            PreviewRoot.transform.position = StagePos;
            PreviewRoot.transform.rotation = Quaternion.Euler(0f, StageYaw + _previewRotY, 0f);
            _previewAnim?.UpdateMovementAndParts(Vector3.zero, 0f, true, false, 0, false, false, Vector3.zero, dt);

            if (UseStudioRenderTexture)
                UpdateStudioCameraTransform();
        }

        public static void ApplyStudioLighting(AC4GarageLighting preset)
        {
            if (_studioCam == null || _studioRig == null) return;
            Color bg, keyCol, fillCol, rimCol;
            float keyInt, fillInt, rimInt;
            switch (preset)
            {
                case AC4GarageLighting.CradleOvercast:
                    bg = new Color(0.18f, 0.22f, 0.25f, 1f);
                    keyCol = new Color(0.90f, 0.94f, 1.0f); keyInt = 1.25f;
                    fillCol = new Color(0.75f, 0.82f, 0.88f); fillInt = 280f;
                    rimCol = new Color(0.85f, 0.90f, 0.95f); rimInt = 220f;
                    break;
                case AC4GarageLighting.RedHangar:
                    bg = new Color(0.08f, 0.02f, 0.02f, 1f);
                    keyCol = new Color(1.0f, 0.42f, 0.32f); keyInt = 1.75f;
                    fillCol = new Color(0.85f, 0.22f, 0.18f); fillInt = 260f;
                    rimCol = new Color(1.0f, 0.72f, 0.36f); rimInt = 310f;
                    break;
                default:
                    bg = new Color(0.035f, 0.055f, 0.068f, 1f);
                    keyCol = new Color(1.0f, 0.98f, 0.95f); keyInt = 1.65f;
                    fillCol = new Color(0.68f, 0.85f, 1.0f); fillInt = 220f;
                    rimCol = new Color(1.0f, 0.84f, 0.68f); rimInt = 280f;
                    break;
            }
            _studioCam.backgroundColor = bg;
            var lights = _studioRig.GetComponentsInChildren<Light>(true);
            foreach (var l in lights)
            {
                if (l.gameObject.name.Contains("DirKey")) { l.color = keyCol; l.intensity = keyInt; }
                else if (l.gameObject.name.Contains("Fill")) { l.color = fillCol; l.intensity = fillInt; }
                else if (l.gameObject.name.Contains("Rim")) { l.color = rimCol; l.intensity = rimInt; }
            }
        }

        public static void TriggerPreviewFireAnim()
        {
            if (_previewAnim == null) return;
            _previewAnim.TriggerWeaponFire("arm_r", true, false, false, 0.55f, AC4WeaponAnimKind.HeavyCannon);
            _previewAnim.TriggerWeaponFire("arm_l", false, false, false, 0.55f, AC4WeaponAnimKind.RifleSemi);
            _previewAnim.OpenPart("back_r", 1.2f);
            _previewAnim.OpenPart("back_l", 1.2f);
            AC4SfxBank.Play2D("se_weapon", 1, 0.45f);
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
                    if (slotVariant == 1) lo.armUnitLId = part.id;
                    else if (slotVariant == 2) lo.hangerRId = part.id;
                    else if (slotVariant == 3) lo.hangerLId = part.id;
                    else lo.armUnitRId = part.id;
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
