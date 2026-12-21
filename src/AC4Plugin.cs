using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ArmoredCore4NO
{
    [BepInPlugin("com.user.armoredcore4no", "Armored Core 4 NEXT NO", "0.3.5")]
    public class AC4Plugin : BaseUnityPlugin
    {
        public static AC4Plugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }
        public static string PluginDir { get; private set; }
        public static string AssetsDir { get; private set; }

        private GameObject _hostObj;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            PluginDir = Path.GetDirectoryName(Info?.Location ?? Assembly.GetExecutingAssembly().Location);
            AssetsDir = ResolveAssetsDir(PluginDir);

            AC4BinaryLoader.Init(AssetsDir);
            AC4Catalog.Load(AssetsDir);
            AC4AnimBank.LoadAll(AssetsDir);
            AC4SfxBank.Init(AssetsDir);
            AC4VoiceManager.Init(AssetsDir);
            AC4GruntCatalog.Load(AssetsDir);
            AC4ArmsFortCatalog.Load(AssetsDir);
            AC4SaveData.Load(PluginDir);

            var harmony = new Harmony("com.user.armoredcore4no");
            harmony.PatchAll();
            AC4TargetingPatches.ApplyOptionalCompat(harmony);

            AC4HUD.BindConfig(Config);
            EnsureHost();

            Log.LogInfo($"Armored Core 4 NEXT Integration initialized (Assets={AssetsDir})! Controls: [Shift+7] Garage | [Shift+8] Deploy NEXT | [Shift+9] AF Cheat Menu | [F5] Cycle HUD.");
        }

        private static string ResolveAssetsDir(string pluginDir)
        {
            string primary = Path.Combine(pluginDir, "Assets");
            if (File.Exists(Path.Combine(primary, "catalog.json")))
                return primary;

            string desktopFallback = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory), "ArmoredCore4NO", "Assets");
            if (File.Exists(Path.Combine(desktopFallback, "catalog.json")))
            {
                Log?.LogWarning($"Assets missing in plugin folder; using fallback at {desktopFallback}");
                return desktopFallback;
            }
            return primary;
        }

        private void Update()
        {
            if (_hostObj == null || _hostObj.GetComponent<AC4HUD>() == null || _hostObj.GetComponent<AC4GarageUI>() == null || _hostObj.GetComponent<AC4AfCheatWindow>() == null)
            {
                Log?.LogWarning("AC4_RuntimeHost was cleaned up; recreating persistent host.");
                if (_hostObj != null) Destroy(_hostObj);
                _hostObj = null;
                EnsureHost();
            }
        }

        private void EnsureHost()
        {
            if (_hostObj != null) return;
            _hostObj = new GameObject("AC4_RuntimeHost");
            _hostObj.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(_hostObj);
            _hostObj.AddComponent<AC4Runner>();
            _hostObj.AddComponent<AC4HUD>();
            _hostObj.AddComponent<AC4GarageUI>();
            _hostObj.AddComponent<AC4AfCheatWindow>();
        }

        public static Coroutine StartManagedCoroutine(IEnumerator routine)
        {
            if (routine == null || Instance == null) return null;
            Instance.EnsureHost();
            var runner = Instance._hostObj?.GetComponent<AC4Runner>();
            return runner != null ? runner.StartCoroutine(routine) : null;
        }
    }

    internal class AC4Runner : MonoBehaviour
    {
        private void Start()
        {
            AC4Plugin.Log?.LogInfo("AC4Runner live in scene loop (AC4_RuntimeHost persisted).");
        }

        private void Update()
        {
            AC4Session.Tick();
        }

        private void LateUpdate()
        {
            if (CameraStateManager.i == null && AC4Camera.Active)
                AC4Camera.UpdateCamera();
        }

        private void OnApplicationQuit()
        {
            AC4SaveData.FlushNowIfDirty();
        }
    }

    [HarmonyPatch(typeof(Unit), "DisableUnit")]
    internal static class Patch_Unit_DisableUnit
    {
        private static void Postfix(Unit __instance)
        {
            if (__instance == AC4Session.PlayerUnit)
                AC4ArmsFortManager.NotifyPlayerDeathOrEject();

            if (AC4Session.IsPiloting && __instance != null && !AC4Session.IsSelfOrAlly(__instance))
            {
                bool isAf = __instance is AC4ArmsFortUnit;
                bool isNext = __instance is AC4NextUnit;
                bool isGrunt = __instance is AC4GruntUnit;

                int reward = __instance.definition != null
                    ? Mathf.Clamp(Mathf.RoundToInt(__instance.definition.value * 450f), 15000, 120000)
                    : 35000;
                AC4SaveData.Current.credits += reward;
                AC4SaveData.MarkDirty();
                AC4TargetingPatches.NotifyAcesHighKill(__instance, AC4Session.PlayerFaction);
                AC4OrderMatchManager.NotifyKill(__instance);

                if (AC4SaveData.Current?.killRecoveryEnabled ?? true)
                {
                    float apPct = isAf ? 0.45f : (isNext ? 0.22f : (isGrunt ? 0.10f : 0.05f));
                    float paPct = isAf ? 1.00f : (isNext ? 0.30f : (isGrunt ? 0.15f : 0.08f));
                    float ammoPct = isAf ? 0.40f : (isNext ? 0.20f : (isGrunt ? 0.10f : 0.06f));
                    float gainedAp = AC4Session.PlayerResources != null
                        ? AC4Session.PlayerResources.ApplyKillRecovery(apPct, paPct, __instance.unitName)
                        : 0f;
                    int gainedAmmo = AC4Session.PlayerWeapons != null
                        ? AC4Session.PlayerWeapons.RecoverAmmoOnKill(ammoPct)
                        : 0;
                    if (gainedAp >= 10f || gainedAmmo > 0)
                    {
                        string tag = isAf ? "ARMS FORT" : (isNext ? "NEXT" : (isGrunt ? "NORMAL" : "HOSTILE"));
                        AC4Session.SetToast($"{tag} KILL  +{gainedAp:F0} AP  +{gainedAmmo} AMMO  +{reward:N0} COAM", 2.8f);
                    }
                }

                if (isAf)
                    AC4KojimaZone.Spawn(__instance.transform.position + Vector3.up * 25f, 380f, 60f, 1.4f);
                else if (isNext)
                    AC4KojimaZone.Spawn(__instance.transform.position + Vector3.up * 8f, 190f, 38f, 0.9f);
            }
        }
    }
}
