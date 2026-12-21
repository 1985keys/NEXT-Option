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

        // Per-frame Nuclear Option blast/shockwave & multi-hitbox deduplication
        private int _noBlastFrame = -1;
        private float _noBlastPeakDmg;
        private float _noBlastPeakShred;
        private int _noPierceFrame = -1;
        private PersistentID _noPierceLastDealer;
        private int _noPierceSameDealerHits;
        private float _rapidPierceWindowEnd;
        private float _rapidPierceAccum;
        private bool _voiceWarned50;
        private bool _voiceWarned30;
        private bool _voiceWarned10;
        private bool _voiceWarnedPaWeak;

        public void Init(AC4Specs specs, Color? eyeColor = null)
        {
            maxAP = Mathf.Max(5000f, specs.totalAP);
            currentAP = maxAP;
            maxEN = Mathf.Max(15000f, specs.enCapacity);
            currentEN = maxEN;
            enRecoveryPerSec = Mathf.Max(2000f, specs.enRecovery);

            var reg = AC4RegulationDB.Current;
            maxPA = Mathf.Max(1500f, specs.paMax * reg.paMult);
            currentPA = maxPA;
            paRegenPerSec = Mathf.Max(120f, specs.paRegenPerSec * reg.paMult);
            paAntiDiffuse = Mathf.Clamp01(specs.paAntiDiffuse / 900f);
            paBroken = false;
            paBreakCooldown = 0f;
            _voiceWarned50 = false;
            _voiceWarned30 = false;
            _voiceWarned10 = false;
            _voiceWarnedPaWeak = false;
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
                    _voiceWarnedPaWeak = false;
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
                    if (AC4Session.PlayerResources == this)
                        AC4VoiceManager.Play("pa_down", 10f, highPriority: true);
                }
                else if (AC4Session.PlayerResources == this && !_voiceWarnedPaWeak && currentPA < maxPA * 0.28f)
                {
                    _voiceWarnedPaWeak = true;
                    AC4VoiceManager.Play("pa_weak", 16f);
                }

                float hullDmg = rawDamage - absorbed;
                currentAP = Mathf.Max(0f, currentAP - hullDmg);
                CheckPlayerApVoiceAlerts();
                return hullDmg;
            }

            currentAP = Mathf.Max(0f, currentAP - rawDamage);
            CheckPlayerApVoiceAlerts();
            return rawDamage;
        }

        private void CheckPlayerApVoiceAlerts()
        {
            if (AC4Session.PlayerResources != this || maxAP <= 0f) return;
            float frac = currentAP / maxAP;
            if (!_voiceWarned10 && frac > 0f && frac <= 0.16f)
            {
                _voiceWarned10 = true;
                _voiceWarned30 = true;
                _voiceWarned50 = true;
                AC4VoiceManager.Play("ap_10", 12f, highPriority: true);
            }
            else if (!_voiceWarned30 && frac <= 0.32f)
            {
                _voiceWarned30 = true;
                _voiceWarned50 = true;
                AC4VoiceManager.Play("ap_30", 14f, highPriority: true);
            }
            else if (!_voiceWarned50 && frac <= 0.52f)
            {
                _voiceWarned50 = true;
                AC4VoiceManager.Play("ap_50", 18f);
            }
        }

        /// <summary>
        /// Applies damage originating from Nuclear Option weapons/blasts/shockwaves,
        /// deduplicating multi-hitbox overlaps in the same frame so 12+ collider boxes
        /// never multiply explosion or over-penetration damage, while preserving lethal nukes.
        /// </summary>
        public float ApplyNuclearOptionDamage(float rawDmg, float paShred, bool isBlastOrShockwave, PersistentID dealerId, bool isNuclear)
        {
            if (rawDmg <= 0f && paShred <= 0f) return 0f;

            int frame = Time.frameCount;
            if (!isNuclear)
            {
                float maxSingleDmg = Mathf.Max(1400f, maxAP * 0.085f);
                float maxSingleShred = Mathf.Max(420f, maxPA * 0.24f);
                rawDmg = Mathf.Min(rawDmg, maxSingleDmg);
                paShred = Mathf.Min(paShred, maxSingleShred);

                if (!isBlastOrShockwave)
                {
                    float now = Time.time;
                    if (now > _rapidPierceWindowEnd)
                    {
                        _rapidPierceWindowEnd = now + 0.15f;
                        _rapidPierceAccum = 0f;
                    }
                    float budget = Mathf.Max(320f, maxAP * 0.028f) - _rapidPierceAccum;
                    if (budget <= 0.1f)
                        return ApplyIncomingDamage(0f, Mathf.Min(paShred, 45f));
                    rawDmg = Mathf.Min(rawDmg, budget);
                    _rapidPierceAccum += rawDmg;
                }
            }

            if (isBlastOrShockwave)
            {
                if (_noBlastFrame != frame)
                {
                    _noBlastFrame = frame;
                    _noBlastPeakDmg = 0f;
                    _noBlastPeakShred = 0f;
                }
                float deltaDmg = Mathf.Max(0f, rawDmg - _noBlastPeakDmg);
                float deltaShred = Mathf.Max(0f, paShred - _noBlastPeakShred);
                if (rawDmg > _noBlastPeakDmg) _noBlastPeakDmg = rawDmg;
                if (paShred > _noBlastPeakShred) _noBlastPeakShred = paShred;
                if (deltaDmg <= 0.01f && deltaShred <= 0.01f) return 0f;
                return ApplyIncomingDamage(deltaDmg, deltaShred);
            }

            if (_noPierceFrame != frame)
            {
                _noPierceFrame = frame;
                _noPierceLastDealer = dealerId;
                _noPierceSameDealerHits = 1;
            }
            else if (dealerId == _noPierceLastDealer)
            {
                _noPierceSameDealerHits++;
                // Prevent a single over-penetrating round from stacking across all 12 hitbox colliders in one trace
                if (_noPierceSameDealerHits > 2) return 0f;
            }
            else
            {
                _noPierceLastDealer = dealerId;
                _noPierceSameDealerHits = 1;
            }

            return ApplyIncomingDamage(rawDmg, paShred);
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

        public float ApplyKillRecovery(float apFraction, float paFraction, string label)
        {
            if (apFraction <= 0f && paFraction <= 0f) return 0f;
            float regMult = AC4RegulationDB.Current.killRecoveryMult;
            float apGain = maxAP * Mathf.Clamp01(apFraction * regMult);
            float prevAp = currentAP;
            currentAP = Mathf.Min(maxAP, currentAP + apGain);
            float actualAp = currentAP - prevAp;

            float paGain = maxPA * Mathf.Clamp01(paFraction * regMult);
            if (paBroken && paGain >= maxPA * 0.12f)
            {
                paBroken = false;
                paBreakCooldown = 0f;
            }
            currentPA = Mathf.Min(maxPA, currentPA + paGain);
            if (currentAP > maxAP * 0.55f) _voiceWarned50 = false;
            if (currentAP > maxAP * 0.35f) _voiceWarned30 = false;
            if (currentAP > maxAP * 0.18f) _voiceWarned10 = false;
            if (currentPA > maxPA * 0.32f) _voiceWarnedPaWeak = false;
            return actualAp;
        }

        public void ApplyKojimaContamination(float dt, float intensity = 1f)
        {
            float paDrain = Mathf.Max(85f, maxPA * 0.08f) * intensity * dt;
            currentPA = Mathf.Max(0f, currentPA - paDrain);
            if (currentPA <= 1f && !paBroken)
            {
                paBroken = true;
                paBreakCooldown = 3.2f;
            }
            if (paBroken)
                currentAP = Mathf.Max(1f, currentAP - Mathf.Max(45f, maxAP * 0.008f) * intensity * dt);
        }
    }
}
