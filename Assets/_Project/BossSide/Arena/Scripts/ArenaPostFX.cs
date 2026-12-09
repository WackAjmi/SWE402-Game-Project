using Hollow.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hollow.BossSide.Arena
{
    /// <summary>
    /// Moves the arena's post-processing with the fight, on top of the profile's resting look
    /// (bloom, vignette, colour grade):
    ///   the boss takes the stage (phase 2)  -> the vignette closes in and the picture splits (chromatic aberration)
    ///   the Knight is hit                   -> a short chromatic jolt
    ///   the Knight is down to his last mask -> a tighter, slowly breathing red-tinged vignette
    /// Works on a copy of the Volume's profile, so the asset itself never changes.
    /// Added with the global Volume by Tools > Hollow Warden > Set Up Visual Polish.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class ArenaPostFX : MonoBehaviour
    {
        [Header("Phase 2 spotlight")]
        [SerializeField, Range(0f, 1f)] float spotlightVignette = 0.2f;
        [SerializeField, Range(0f, 1f)] float spotlightAberration = 0.8f;

        [Header("Knight hit")]
        [SerializeField, Range(0f, 1f)] float hitAberration = 0.45f;
        [SerializeField] float hitTime = 0.3f;

        [Header("Last mask")]
        [SerializeField, Range(0f, 1f)] float lowHealthVignette = 0.12f;
        [SerializeField] Color lowHealthColour = new Color(0.25f, 0f, 0.02f);
        [SerializeField] float breathSpeed = 2.2f;

        Vignette vignette;
        ChromaticAberration aberration;
        float baseVignette;
        Color baseVignetteColour;

        float spotlightStart = -1f, spotlightLength;
        float hitAt = -1f;
        bool lastMask;
        float lowHealth;   // 0..1, eased in and out

        void Awake()
        {
            var volume = GetComponent<Volume>();
            if (volume.sharedProfile == null) { enabled = false; return; }
            VolumeProfile profile = volume.profile;   // an instance: changes don't touch the asset

            if (!profile.TryGet(out vignette)) vignette = profile.Add<Vignette>();
            if (!profile.TryGet(out aberration)) aberration = profile.Add<ChromaticAberration>();
            vignette.intensity.overrideState = true;
            vignette.color.overrideState = true;
            aberration.intensity.overrideState = true;
            baseVignette = vignette.intensity.value;
            baseVignetteColour = vignette.color.value;
        }

        void OnEnable()
        {
            GameEvents.BossSpotlight += OnBossSpotlight;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.PlayerHealthChanged += OnPlayerHealthChanged;
            GameEvents.PlayerDied += OnPlayerDied;
        }

        void OnDisable()
        {
            GameEvents.BossSpotlight -= OnBossSpotlight;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.PlayerHealthChanged -= OnPlayerHealthChanged;
            GameEvents.PlayerDied -= OnPlayerDied;
        }

        void OnBossSpotlight(Transform boss, float seconds)
        {
            spotlightStart = Time.time;
            spotlightLength = Mathf.Max(0.1f, seconds);
        }

        void OnPlayerDamaged(DamageInfo info) => hitAt = Time.time;
        void OnPlayerHealthChanged(int current, int max) => lastMask = current == 1 && max > 1;
        void OnPlayerDied() => lastMask = false;

        void Update()
        {
            if (vignette == null) return;

            // Spotlight: rises fast, holds, eases out over the last third.
            float spot = 0f;
            if (spotlightStart >= 0f)
            {
                float t = (Time.time - spotlightStart) / spotlightLength;
                if (t >= 1f) spotlightStart = -1f;
                else spot = t < 0.15f ? t / 0.15f : t > 0.66f ? (1f - t) / 0.34f : 1f;
            }

            // Hit: a sharp kick that dies away.
            float hit = 0f;
            if (hitAt >= 0f)
            {
                float t = (Time.time - hitAt) / hitTime;
                if (t >= 1f) hitAt = -1f;
                else hit = (1f - t) * (1f - t);
            }

            lowHealth = Mathf.MoveTowards(lowHealth, lastMask ? 1f : 0f, Time.deltaTime * 2f);
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * breathSpeed);

            vignette.intensity.value = Mathf.Clamp01(baseVignette + spot * spotlightVignette +
                                                     lowHealth * lowHealthVignette * (0.6f + 0.4f * breath));
            vignette.color.value = Color.Lerp(baseVignetteColour, lowHealthColour, lowHealth);
            aberration.intensity.value = Mathf.Clamp01(Mathf.Max(spot * spotlightAberration, hit * hitAberration));
        }
    }
}
