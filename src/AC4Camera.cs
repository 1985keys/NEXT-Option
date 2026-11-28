using HarmonyLib;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Camera
    {
        public static bool Active => (AC4Session.IsPiloting && AC4Session.PlayerNext != null)
            || (AC4GarageUI.IsOpen && AC4GarageLogic.PreviewRoot != null);
        public static Camera MainCam => (CameraStateManager.i != null && CameraStateManager.i.mainCamera != null)
            ? CameraStateManager.i.mainCamera
            : Camera.main;
        public static float YawDeg;
        public static float PitchDeg = 6f;

        private static float _curFov = 62f;
        private static readonly RaycastHit[] _camHits = new RaycastHit[32];

        public static void Reset(float initialYaw)
        {
            YawDeg = initialYaw;
            PitchDeg = 6f;
        }

        public static void UpdateCamera()
        {
            var cam = MainCam;
            if (!Active || cam == null) return;
            var next = AC4Session.PlayerNext;
            var motor = AC4Session.PlayerMotor;

            if (AC4GarageUI.IsOpen && AC4GarageLogic.PreviewRoot != null)
            {
                // Completely stationary showroom camera looking at fixed turntable StagePos (zero feedback loop!)
                if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                    return;

                Quaternion stageRot = Quaternion.Euler(0f, AC4GarageLogic.StageYaw, 0f);
                Vector3 focusG = AC4GarageLogic.StagePos + Vector3.up * 5.6f;
                Vector3 posG = focusG - stageRot * Vector3.forward * 15.5f + stageRot * Vector3.right * 3.8f + Vector3.up * 1.4f;
                cam.transform.position = posG;
                cam.transform.LookAt(focusG - stageRot * Vector3.right * 3.2f);
                return;
            }
            if (next == null) return;

            if (!AC4GarageUI.IsOpen && Cursor.lockState == CursorLockMode.Locked)
            {
                YawDeg += Input.GetAxis("Mouse X") * 2.4f;
                PitchDeg = Mathf.Clamp(PitchDeg - Input.GetAxis("Mouse Y") * 2.0f, -65f, 65f);
            }
            else if (!AC4GarageUI.IsOpen && Input.GetMouseButton(2))
            {
                YawDeg += Input.GetAxis("Mouse X") * 3.0f;
                PitchDeg = Mathf.Clamp(PitchDeg - Input.GetAxis("Mouse Y") * 2.4f, -65f, 65f);
            }

            Quaternion orbitRot = Quaternion.Euler(PitchDeg, YawDeg, 0f);
            Vector3 focus = next.transform.position + Vector3.up * 7.8f;

            // AC4 dynamic camera distance + FOV kick during QB / OB
            float targetFov = motor != null && motor.isOveredBoosting ? 84f
                            : motor != null && motor.isQuickBoosting ? 72f
                            : 62f;
            _curFov = Mathf.Lerp(_curFov, targetFov, Time.deltaTime * 8f);
            cam.fieldOfView = _curFov;

            Vector3 desiredOffset = orbitRot * new Vector3(2.4f, 1.6f, -19.5f);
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
            cam.transform.LookAt(focus + orbitRot * new Vector3(0f, 0.4f, 18f));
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
