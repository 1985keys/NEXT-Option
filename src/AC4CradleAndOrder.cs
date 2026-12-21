using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Lingering green Kojima contamination zone spawned when a Kojima reactor, NEXT, or Arms Fort detonates.
    /// Gently erodes Primal Armor for any NEXT flying through the plume.
    /// </summary>
    public class AC4KojimaZone : MonoBehaviour
    {
        public static readonly List<AC4KojimaZone> ActiveZones = new List<AC4KojimaZone>();
        public float radius = 260f;
        public float lifeRemaining = 45f;
        public float maxLife = 45f;
        public float intensity = 1f;
        private ParticleSystem _ps;

        public static bool PlayerInsideZone { get; private set; }

        public static AC4KojimaZone Spawn(Vector3 worldPos, float radius = 260f, float duration = 45f, float intensity = 1f)
        {
            if (ActiveZones.Count >= 6)
            {
                var oldest = ActiveZones[0];
                ActiveZones.RemoveAt(0);
                if (oldest != null) Destroy(oldest.gameObject);
            }
            var go = new GameObject("AC4_KojimaContaminationZone");
            go.transform.position = worldPos;
            var kz = go.AddComponent<AC4KojimaZone>();
            kz.radius = Mathf.Clamp(radius, 90f, 650f);
            kz.lifeRemaining = duration;
            kz.maxLife = duration;
            kz.intensity = intensity;
            kz.BuildCloudVfx();
            ActiveZones.Add(kz);
            return kz;
        }

        private void BuildCloudVfx()
        {
            _ps = gameObject.AddComponent<ParticleSystem>();
            var main = _ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.45f, radius * 0.85f);
            main.startColor = new Color(0.18f, 1.0f, 0.58f, 0.16f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _ps.emission;
            em.rateOverTime = 7f;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.42f;

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.25f, 1f, 0.65f), 0f), new GradientColorKey(new Color(0.08f, 0.65f, 0.36f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.22f, 0.25f), new GradientAlphaKey(0.16f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var ren = gameObject.GetComponent<ParticleSystemRenderer>();
            var sh = AC4Colorizer.GetAdditiveVfxShader();
            var mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.20f, 1f, 0.60f, 0.28f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.20f, 1f, 0.60f, 0.28f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.renderQueue = 3010;
            ren.sharedMaterial = mat;
            _ps.Play();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            lifeRemaining -= dt;
            if (lifeRemaining <= 0f)
            {
                ActiveZones.Remove(this);
                Destroy(gameObject);
                return;
            }
            if (_ps != null)
            {
                var em = _ps.emission;
                em.rateOverTime = Mathf.Clamp01(lifeRemaining / 12f) * 7f;
            }
            if (AC4Session.IsPiloting && AC4Session.PlayerNext != null && AC4Session.PlayerResources != null)
            {
                float d = Vector3.Distance(AC4Session.PlayerNext.transform.position + Vector3.up * 5f, transform.position);
                if (d <= radius)
                {
                    float falloff = Mathf.Clamp01(1f - d / radius);
                    AC4Session.PlayerResources.ApplyKojimaContamination(dt, intensity * (0.4f + 0.8f * falloff));
                }
            }
        }

        public static void TickPlayerFlag()
        {
            PlayerInsideZone = false;
            if (!AC4Session.IsPiloting || AC4Session.PlayerNext == null) return;
            Vector3 p = AC4Session.PlayerNext.transform.position + Vector3.up * 5f;
            for (int i = ActiveZones.Count - 1; i >= 0; i--)
            {
                var kz = ActiveZones[i];
                if (kz == null) { ActiveZones.RemoveAt(i); continue; }
                if (Vector3.Distance(p, kz.transform.position) <= kz.radius)
                {
                    PlayerInsideZone = true;
                    break;
                }
            }
        }

        private void OnDestroy() => ActiveZones.Remove(this);
    }

    public class AC4LynxEntry
    {
        public int rank;
        public string callsign;
        public string nextName;
        public string presetSearch;
        public string org;
        public long reward;
    }

    public static class AC4OrderMatchManager
    {
        public static readonly AC4LynxEntry[] Roster =
        {
            new AC4LynxEntry { rank = 10, callsign = "LISA",                nextName = "LISA",           presetSearch = "LISA",       org = "ORCA",         reward = 140000 },
            new AC4LynxEntry { rank = 9,  callsign = "ROADIE",              nextName = "FEEDBACK",       presetSearch = "FEEDBACK",   org = "GA",           reward = 175000 },
            new AC4LynxEntry { rank = 8,  callsign = "CUBE",                nextName = "FRAGILE",        presetSearch = "FRAGILE",    org = "ASPIRE",       reward = 210000 },
            new AC4LynxEntry { rank = 7,  callsign = "ROY SAALAND",         nextName = "SOLDIER",        presetSearch = "SOLDIER",    org = "INDEPENDENT",  reward = 240000 },
            new AC4LynxEntry { rank = 6,  callsign = "MAXIMILIAN THERMIDOR",nextName = "UNSUNG",         presetSearch = "UNSUNG",     org = "ORCA",         reward = 290000 },
            new AC4LynxEntry { rank = 5,  callsign = "WYNNE D. FANCHON",    nextName = "REITERPALLASCH", presetSearch = "REITER",     org = "COLLARED",     reward = 340000 },
            new AC4LynxEntry { rank = 4,  callsign = "BERLIOZ",             nextName = "SUPPLICE",       presetSearch = "SUPPLICE",   org = "RAYLEONARD",   reward = 390000 },
            new AC4LynxEntry { rank = 3,  callsign = "OTSDARVA",            nextName = "STASIS",         presetSearch = "STASIS",     org = "OMER",         reward = 450000 },
            new AC4LynxEntry { rank = 2,  callsign = "JOSHUA O'BRIEN",      nextName = "00-ARETHA",      presetSearch = "ARETHA",     org = "ANATOLIA",     reward = 550000 },
            new AC4LynxEntry { rank = 1,  callsign = "WHITE GLINT",         nextName = "WHITE GLINT",    presetSearch = "WHITE",      org = "LINE ARK",     reward = 750000 },
        };

        public static bool IsActive { get; private set; }
        public static AC4LynxEntry CurrentOpponent { get; private set; }
        public static int RemainingTargets { get; private set; }
        private static readonly HashSet<PersistentID> _matchIds = new HashSet<PersistentID>();

        public static bool StartMatch(int rank, bool twoVsTwo = false)
        {
            if (AC4Session.PlayerNext == null)
            {
                AC4Session.SetToast("Deploy a NEXT first [Shift+8] to start an Order Match!", 3.2f);
                return false;
            }
            var presets = AC4Catalog.Data?.presets;
            if (presets == null || presets.Count == 0) return false;

            AC4LynxEntry entry = null;
            for (int i = 0; i < Roster.Length; i++)
                if (Roster[i].rank == rank) { entry = Roster[i]; break; }
            if (entry == null) entry = Roster[0];

            AC4PresetDef pr = presets.Find(p =>
                (p.name ?? "").IndexOf(entry.presetSearch, StringComparison.OrdinalIgnoreCase) >= 0
                || (p.pilot ?? "").IndexOf(entry.callsign, StringComparison.OrdinalIgnoreCase) >= 0)
                ?? presets[Mathf.Clamp(rank - 1, 0, presets.Count - 1)];

            AC4Difficulty diff = rank <= 2 ? AC4Difficulty.HeIsHim : (rank <= 5 ? AC4Difficulty.Raven : AC4Difficulty.Hard);
            _matchIds.Clear();
            var ai1 = AC4EnemyManager.SpawnNamedLynx(pr, $"{entry.callsign} // {entry.nextName}", diff, 2600f, isAce: true);
            if (ai1 == null) return false;
            var u1 = ai1.GetComponent<AC4NextUnit>();
            if (u1 != null) _matchIds.Add(u1.persistentID);

            if (twoVsTwo)
            {
                var wing = presets[UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 24))];
                var ai2 = AC4EnemyManager.SpawnNamedLynx(wing, $"WINGMAN // {wing.name}", diff, 2900f, isAce: true);
                var u2 = ai2 != null ? ai2.GetComponent<AC4NextUnit>() : null;
                if (u2 != null) _matchIds.Add(u2.persistentID);
            }

            IsActive = true;
            CurrentOpponent = entry;
            RemainingTargets = _matchIds.Count;
            AC4Session.SetToast($"ORDER MATCH #{entry.rank}: {entry.callsign} ({entry.nextName}) [{entry.org}]", 5.5f);
            AC4VoiceManager.Play("ace_squadron", 16f, highPriority: true);
            return true;
        }

        public static void NotifyKill(Unit killed)
        {
            if (!IsActive || killed == null || !_matchIds.Remove(killed.persistentID)) return;
            RemainingTargets = _matchIds.Count;
            if (RemainingTargets <= 0 && CurrentOpponent != null)
            {
                long payout = CurrentOpponent.reward;
                AC4SaveData.Current.credits += payout;
                AC4SaveData.Current.orderMatchWins++;
                if (CurrentOpponent.rank <= AC4SaveData.Current.orderMatchRank)
                    AC4SaveData.Current.orderMatchRank = Mathf.Max(1, CurrentOpponent.rank - 1);
                AC4SaveData.Save();
                AC4Session.SetToast($"ORDER MATCH VICTORY! +{payout:N0} COAM | RANK #{AC4SaveData.Current.orderMatchRank}", 6.0f);
                IsActive = false;
                CurrentOpponent = null;
            }
        }
    }
}
