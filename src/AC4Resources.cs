using System;
using UnityEngine;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Manages AC4 NEXT AP (Armor Points), EN (Energy Output / Capacitor),
    /// Primal Armor (PA Kojima Rectification Dome + mitigation + regen),
    /// Overed Boost KP consumption, and Assault Armor cooldown/discharge.
    /// </summary>
    public class AC4Resources : MonoBehaviour
    {
        public float currentAP;
        public float maxAP;
        public float currentEN;
        public float maxEN;
        public float enRecoveryPerSec;

        public float currentPA;
        public float maxPA;
        public float paRegenPerSec;
        public float paAntiDiffuse;
        public bool paBroken;
        public float paBreakCooldown;

        public float aaCooldown;
        public const float AACooldownMax = 10f;

        public float flareCooldown;
        public float flareCooldownMax = 6.5f;
        public bool autoFlareEnabled = true;

        private float _paSparkCooldown;
        private Color _paColor = new Color(0.25f, 1f, 0.72f);

        public void Init(AC4Specs specs, Color? eyeColor = null)
        {
            maxAP = Mathf.Max(5000f, specs.totalAP);
            currentAP = maxAP;
            maxEN = Mathf.Max(15000f, specs.enCapacity);
            currentEN = maxEN;
            enRecoveryPerSec = Mathf.Max(2000f, specs.enRecovery);

            maxPA = Mathf.Max(1500f, specs.paMax);
            currentPA = maxPA;
            paRegenPerSec = Mathf.Max(120f, specs.paRegenPerSec);
            paAntiDiffuse = Mathf.Clamp01(specs.paAntiDiffuse / 900f);
            paBroken = false;
            paBreakCooldown = 0f;
            aaCooldown = 0f;
            flareCooldown = 0f;
            var lo = AC4SaveData.Current?.activeLoadout;
            var shPart = lo != null ? AC4Catalog.GetPart("shoulder", lo.shoulderId) : null;
            bool hasShoulderFlares = shPart != null && ((shPart.subCategory ?? "").Contains("FLARE") || shPart.weapon?.dispType == "FLARE");
            flareCooldownMax = hasShoulderFlares ? 4.2f : 6.5f;
            _paSparkCooldown = 0f;
            _paColor = Color.Lerp(eyeColor ?? new Color(0.25f, 1f, 0.72f), new Color(0.22f, 1f, 0.70f), 0.55f);
        }

        public void Tick(float dt, bool usingOB, bool drainingEn)
        {
            if (aaCooldown > 0f) aaCooldown = Mathf.Max(0f, aaCooldown - dt);
            if (flareCooldown > 0f) flareCooldown = Mathf.Max(0f, flareCooldown - dt);
            if (_paSparkCooldown > 0f) _paSparkCooldown = Mathf.Max(0f, _paSparkCooldown - dt);

            // EN Regeneration (reduced during continuous boost drain)
            if (!usingOB)
            {
                float reg = drainingEn ? enRecoveryPerSec * 0.45f : enRecoveryPerSec * 1.15f;
                currentEN = Mathf.Min(maxEN, currentEN + reg * dt);
            }

            // Primal Armor Regeneration
            if (paBreakCooldown > 0f)
            {
                paBreakCooldown -= dt;
                if (paBreakCooldown <= 0f)
                {
                    paBroken = false;
                    currentPA = maxPA * 0.25f;
                }
            }
            else if (!usingOB && currentPA < maxPA)
            {
                currentPA = Mathf.Min(maxPA, currentPA + paRegenPerSec * dt);
            }
        }

        public bool ConsumeEN(float amount)
        {
            if (currentEN < amount * 0.35f) return false;
            currentEN = Mathf.Max(0f, currentEN - amount);
            return true;
        }

        public float ApplyIncomingDamage(float rawDamage, float paShred)
        {
            if (rawDamage <= 0f) return 0f;

            if (!paBroken && currentPA > 10f)
            {
                // AC4 Primal Armor absorbs up to ~75% depending on active PA ratio
                float paStrengthRatio = Mathf.Clamp01(currentPA / maxPA);
                float absorbPct = Mathf.Lerp(0.32f, 0.78f, paStrengthRatio);
                float absorbed = rawDamage * absorbPct;
                float shred = Mathf.Max(rawDamage * 0.55f, paShred * (1f - paAntiDiffuse * 0.45f));
                currentPA = Mathf.Max(0f, currentPA - shred);

                if (_paSparkCooldown <= 0f)
                {
                    _paSparkCooldown = 0.22f;
                    AC4VfxBank.SpawnPaHitSpark(transform.position + Vector3.up * 5f, _paColor);
                }

                if (currentPA <= 1f)
                {
                    paBroken = true;
                    paBreakCooldown = 4.2f;
                    AC4VfxBank.SpawnPaHitSpark(transform.position + Vector3.up * 5f, _paColor, Vector3.up, isPaBreak: true);
                    AC4SfxBank.PlayCue("se_fe", 10, transform.position, 0.85f);
                }

                float hullDmg = rawDamage - absorbed;
                currentAP = Mathf.Max(0f, currentAP - hullDmg);
                return hullDmg;
            }

            currentAP = Mathf.Max(0f, currentAP - rawDamage);
            return rawDamage;
        }

        public bool TryTriggerPeriodicFlares()
        {
            if (flareCooldown > 0f) return false;
            flareCooldown = flareCooldownMax;
            return true;
        }

        public bool TryDischargeAssaultArmor(out float dischargePower)
        {
            dischargePower = 0f;
            if (aaCooldown > 0f || paBroken || currentPA < maxPA * 0.2f) return false;

            dischargePower = currentPA * 2.4f + 2400f;
            currentPA = 0f;
            paBroken = true;
            paBreakCooldown = 5.5f;
            aaCooldown = AACooldownMax;
            return true;
        }
    }
}
