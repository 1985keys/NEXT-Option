using HarmonyLib;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Camera
    {
        public static bool Active => (AC4Session.IsPiloting && AC4Session.PlayerNext != null)
            || (AC4GarageUI.IsOpen && AC4GarageLogic.PreviewRoot != null && !AC4GarageLogic.UseStudioRenderTexture)
            || (!AC4GarageUI.IsOpen && AC4BossIntro.IsActive);
        public static Camera MainCam => (CameraStateManager.i != null && CameraStateManager.i.mainCamera != null)
            ? CameraStateManager.i.mainCamera
            : Camera.main;
        public static float YawDeg;
        public static float PitchDeg = 6f;
        public static bool TargetFixation;

        private static float _curFov = 62f;
        private static readonly RaycastHit[] _camHits = new RaycastHit[32];

        private static bool _hasSavedMenuCam;
        private static Vector3 _savedMenuCamPos;
        private static Quaternion _savedMenuCamRot;
        private static float _savedMenuCamFov;

        public static void Reset(float initialYaw)
        {
            YawDeg = initialYaw;
            PitchDeg = 6f;
            TargetFixation = false;
        }

        public static void AddYawOffset(float deltaDeg)
        {
            YawDeg += deltaDeg;
        }

        public static void RestoreMenuCamera()
        {
            if (!_hasSavedMenuCam) return;
            var cam = MainCam;
            if (cam != null)
            {
                cam.transform.position = _savedMenuCamPos;
                cam.transform.rotation = _savedMenuCamRot;
                cam.fieldOfView = _savedMenuCamFov;
            }
            _hasSavedMenuCam = false;
        }

        public static void UpdateCamera()
        {
            var cam = MainCam;
            if (!Active || cam == null) return;
            var next = AC4Session.PlayerNext;
            var motor = AC4Session.PlayerMotor;

            if (AC4GarageUI.IsOpen && AC4GarageLogic.PreviewRoot != null)
            {
                // Completely stationary showroom camera looking at fixed turntable StagePos (supports both In-Game & Main Menu)
                if ((GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized) && !_hasSavedMenuCam)
                {
                    _savedMenuCamPos = cam.transform.position;
                    _savedMenuCamRot = cam.transform.rotation;
                    _savedMenuCamFov = cam.fieldOfView;
                    _hasSavedMenuCam = true;
                }

                Quaternion stageRot = Quaternion.Euler(0f, AC4GarageLogic.StageYaw, 0f);
                Vector3 focusG = AC4GarageLogic.StagePos + Vector3.up * 5.6f;
                float dist = Mathf.Clamp(15.5f + AC4GarageLogic.PreviewZoom, 9.5f, 25f);
                Vector3 posG = focusG - stageRot * Vector3.forward * dist + stageRot * Vector3.right * 3.8f + Vector3.up * 1.4f;
                cam.transform.position = posG;
                cam.transform.LookAt(focusG - stageRot * Vector3.right * 3.2f);
                cam.fieldOfView = 55f;
                return;
            }
            if (AC4BossIntro.IsActive)
            {
                AC4BossIntro.UpdateAndApplyCamera(cam);
                return;
            }
            if (next == null) return;

            if (!AC4GarageUI.IsOpen && AC4Session.IsPiloting && !AC4BossIntro.IsActive && (Input.GetKeyDown(KeyCode.T) || Input.GetMouseButtonDown(2)))
            {
                TargetFixation = !TargetFixation;
                AC4SfxBank.Play2D("se_fe", TargetFixation ? 1 : 2, 0.45f);
                AC4Session.SetToast(TargetFixation ? "TARGET FIXATION: LOCKED [T/MMB]" : "TARGET FIXATION: OFF", 1.8f);
            }

            if (TargetFixation && AC4Session.PlayerFCS?.primaryTarget != null && !AC4Session.PlayerFCS.primaryTarget.disabled)
            {
                Vector3 tgtPt = AC4FCS.GetTargetAimPoint(AC4Session.PlayerFCS.primaryTarget);
                Vector3 fixFocus = next.transform.position + Vector3.up * 7.8f;
                Vector3 toTgt = tgtPt - fixFocus;
                if (toTgt.sqrMagnitude > 1f)
                {
                    float wantYaw = Mathf.Atan2(toTgt.x, toTgt.z) * Mathf.Rad2Deg;
                    float hLen = Mathf.Sqrt(toTgt.x * toTgt.x + toTgt.z * toTgt.z);
                    float wantPitch = Mathf.Clamp(-Mathf.Atan2(toTgt.y, Mathf.Max(0.1f, hLen)) * Mathf.Rad2Deg, -62f, 62f);
                    float dtFix = Time.deltaTime;
                    YawDeg = Mathf.MoveTowardsAngle(YawDeg, wantYaw, dtFix * 460f);
                    PitchDeg = Mathf.MoveTowardsAngle(PitchDeg, wantPitch, dtFix * 380f);
                }
            }

            if (!AC4GarageUI.IsOpen && Cursor.lockState == CursorLockMode.Locked)
            {
                float sens = TargetFixation ? 0.45f : 1.0f;
                YawDeg += Input.GetAxis("Mouse X") * 2.4f * sens;
                PitchDeg = Mathf.Clamp(PitchDeg - Input.GetAxis("Mouse Y") * 2.0f * sens, -65f, 65f);
            }
            else if (!AC4GarageUI.IsOpen && Input.GetMouseButton(2) && !TargetFixation)
            {
                YawDeg += Input.GetAxis("Mouse X") * 3.0f;
                PitchDeg = Mathf.Clamp(PitchDeg - Input.GetAxis("Mouse Y") * 2.4f, -65f, 65f);
            }

            Quaternion orbitRot = Quaternion.Euler(PitchDeg, YawDeg, 0f);
            Vector3 focus = next.transform.position + Vector3.up * 7.8f;

            // AC4 dynamic camera distance + subtle FOV kick during QB / OB (avoid extreme 84deg fish-eye & keep crosshair parallel to aim ray!)
            float targetFov = motor != null && motor.isOveredBoosting ? 72f
                            : motor != null && motor.isQuickBoosting ? 68f
                            : 62f;
            _curFov = Mathf.Lerp(_curFov, targetFov, Time.deltaTime * 8f);
            cam.fieldOfView = _curFov;

            Vector3 desiredOffset = orbitRot * new Vector3(2.2f, 1.4f, -18.5f);
            Vector3 desiredPos = focus + desiredOffset;

            Vector3 camDir = desiredPos - focus;
            float camDist = camDir.magnitude;
            if (camDist > 0.05f)
            {
                int hitCount = Physics.RaycastNonAlloc(focus, camDir / camDist, _camHits, camDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                Vector3 bestPt = desiredPos;
                bool found = false;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _camHits[i];
                    if (h.collider != null && !h.collider.transform.IsChildOf(next.transform) && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestPt = h.point;
                        found = true;
                    }
                }
                if (found)
                    desiredPos = bestPt + (focus - desiredPos).normalized * 0.8f;
            }

            cam.transform.position = desiredPos;
            // Look parallel down the aim line (converge at far range instead of 18m) so screen reticle aligns true at every distance
            cam.transform.LookAt(desiredPos + orbitRot * (Vector3.forward * 1200f));
        }
    }

    [HarmonyPatch(typeof(CameraStateManager), "LateUpdate")]
    internal static class Patch_CameraStateManager_LateUpdate
    {
        private static bool Prefix()
        {
            if (AC4Camera.Active)
            {
                AC4Camera.UpdateCamera();
                return false;
            }
            return true;
        }
    }
}
