using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ArmoredCore4NO
{
    [BepInPlugin("com.user.armoredcore4no", "Armored Core 4 NEXT NO", "1.0.0")]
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
            AssetsDir = Path.Combine(PluginDir, "Assets");

            AC4BinaryLoader.Init(AssetsDir);
            AC4Catalog.Load(AssetsDir);
            AC4AnimBank.LoadAll(AssetsDir);
            AC4SfxBank.Init(AssetsDir);
            AC4SaveData.Load(PluginDir);

            var harmony = new Harmony("com.user.armoredcore4no");
            harmony.PatchAll();

            EnsureHost();

            Log.LogInfo("Armored Core 4 NEXT Integration initialized! Controls: [F8 / Home] Garage | [F9 / Ins] Deploy NEXT.");
        }

        private void Update()
        {
            if (_hostObj == null)
            {
                Log?.LogWarning("AC4_RuntimeHost was cleaned up; recreating persistent host.");
                EnsureHost();
            }
        }

        private void EnsureHost()
        {
            if (_hostObj != null) return;
            _hostObj = new GameObject("AC4_RuntimeHost");
            DontDestroyOnLoad(_hostObj);
            _hostObj.hideFlags = HideFlags.HideAndDontSave;
            _hostObj.AddComponent<AC4Runner>();
            _hostObj.AddComponent<AC4HUD>();
            _hostObj.AddComponent<AC4GarageUI>();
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
            if (AC4Session.IsPiloting && __instance != null && !AC4Session.IsSelfOrAlly(__instance))
            {
                int reward = __instance.definition != null
                    ? Mathf.Clamp(Mathf.RoundToInt(__instance.definition.value * 450f), 15000, 120000)
                    : 35000;
                AC4SaveData.Current.credits += reward;
                AC4SaveData.MarkDirty();
            }
        }
    }

    [HarmonyPatch(typeof(Unit), "get_NetworkHQ")]
    internal static class Patch_Unit_NetworkHQ
    {
        private static void Postfix(Unit __instance, ref FactionHQ __result)
        {
            if (__result == null && __instance is AC4NextUnit nextU && nextU.RecordedHQ != null)
                __result = nextU.RecordedHQ;
        }
    }
}
