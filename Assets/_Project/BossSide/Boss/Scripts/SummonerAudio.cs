using System.Collections;
using UnityEngine;

namespace Hollow.BossSide.Boss
{
    /// <summary>
    /// The Hallowed Summoner's sounds. Listens to the boss's state changes and plays each cue at
    /// its moment: charge-ups line their swell up with the end of the charge (so phase 2's shorter
    /// charges start later into the clip), the thrown flame carries its own crackling loop, and a
    /// low drone hangs around the boss for the whole fight.
    ///
    /// Sounds play from a "Summoner Voice" object that follows the boss but isn't its child, so the
    /// death cry keeps playing after the boss fades out. They're partly 3D: they pan with the boss.
    /// Clips are assigned by Tools > Hollow Warden > Add Summoner Sounds.
    /// </summary>
    [RequireComponent(typeof(HallowedSummoner))]
    public class SummonerAudio : MonoBehaviour
    {
        [System.Serializable]
        public class Sound
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0.5f, 1.5f)] public float pitch = 1f;
        }

        [Header("Flame Throw")]
        [SerializeField] Sound throwCharge = new Sound { volume = 0.7f };
        [Tooltip("Seconds into the charge clip that should line up with the throw.")]
        [SerializeField] float throwChargeAlign = 0.8f;
        [SerializeField] Sound throwRelease = new Sound { volume = 0.85f };
        [SerializeField] Sound fireballLoop = new Sound { volume = 0.35f };

        [Header("Rising Slam")]
        [SerializeField] Sound rise = new Sound { volume = 0.6f };
        [SerializeField] Sound slamWarning = new Sound { volume = 0.6f };
        [Tooltip("Seconds into the warning clip that should line up with the drop.")]
        [SerializeField] float slamWarningAlign = 2.4f;
        [Tooltip("A sweep with the hit about 0.24 s in: the drop takes about that long.")]
        [SerializeField] Sound slamDrop = new Sound { volume = 0.8f };
        [SerializeField] Sound slamBoom = new Sound { volume = 0.75f };
        [SerializeField] Sound eruption = new Sound { volume = 0.6f };
        [SerializeField] Sound returnWhoosh = new Sound { volume = 0.4f, pitch = 0.85f };

        [Header("Dash")]
        [Tooltip("Empty = the throw charge-up's clip, at this volume and pitch.")]
        [SerializeField] Sound dashCharge = new Sound { volume = 0.7f, pitch = 0.8f };
        [Tooltip("Seconds into the dash charge clip that should line up with the lunge.")]
        [SerializeField] float dashChargeAlign = 0.8f;
        [Tooltip("Empty = the rise whoosh's clip, at this volume and pitch.")]
        [SerializeField] Sound dashWhoosh = new Sound { volume = 0.9f, pitch = 0.8f };

        [Header("Voice")]
        [SerializeField] Sound notice = new Sound { volume = 0.8f };
        [SerializeField] Sound phaseRoar = new Sound { volume = 1f };
        [Tooltip("Lets the camera turn to the boss first.")]
        [SerializeField] float phaseRoarDelay = 0.35f;
        [SerializeField] Sound deathCry = new Sound { volume = 0.9f };
        [SerializeField] Sound deathFall = new Sound { volume = 0.8f };
        [Tooltip("The fall starts as the boss begins to sink.")]
        [SerializeField] float deathFallDelay = 0.3f;

        [Header("Presence")]
        [SerializeField] Sound idleDrone = new Sound { volume = 0.25f };

        [Header("Space")]
        [Tooltip("0 = flat stereo, 1 = fully positional. In between: pans with the boss but stays full.")]
        [SerializeField, Range(0f, 1f)] float spatialBlend = 0.7f;
        [Tooltip("No quieter than this close (the camera is 10 units away).")]
        [SerializeField] float minDistance = 14f;
        [SerializeField] float maxDistance = 45f;

        const int Voices = 6;

        HallowedSummoner boss;
        Transform voice;
        AudioSource[] shots;
        AudioSource charge, drone;
        int nextShot;
        Coroutine chargeFade, droneFade;

        void Awake()
        {
            boss = GetComponent<HallowedSummoner>();
            voice = new GameObject("Summoner Voice").transform;
            voice.position = transform.position;
            shots = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) shots[i] = MakeSource();
            charge = MakeSource();
            drone = MakeSource();
            drone.loop = true;
        }

        void OnEnable()
        {
            boss.StateEntered += OnStateEntered;
            boss.Noticed += OnNoticed;
            boss.FlameThrown += OnFlameThrown;
        }

        void OnDisable()
        {
            boss.StateEntered -= OnStateEntered;
            boss.Noticed -= OnNoticed;
            boss.FlameThrown -= OnFlameThrown;
            // The boss is switched off once it has faded away: make sure no loop is left behind.
            if (drone != null) drone.Stop();
        }

        void OnDestroy()
        {
            if (voice != null) Destroy(voice.gameObject);
        }

        void LateUpdate()
        {
            if (voice != null) voice.position = transform.position + Vector3.up * 2f;   // about the body's middle
        }

        // ---------- cues ----------

        void OnStateEntered(HallowedSummoner.State state, float length)
        {
            switch (state)
            {
                case HallowedSummoner.State.Intro:
                    StartDrone();
                    break;

                case HallowedSummoner.State.ThrowCharge:
                    StartCharge(throwCharge, throwChargeAlign, length);
                    break;
                case HallowedSummoner.State.ThrowRelease:
                    FadeCharge(0.08f);   // the whoosh takes over
                    Play(throwRelease);
                    break;

                case HallowedSummoner.State.Rise:
                    Play(rise);
                    break;
                case HallowedSummoner.State.SlamCharge:
                    StartCharge(slamWarning, slamWarningAlign, length);
                    break;
                case HallowedSummoner.State.SlamDrop:
                    Play(slamDrop);   // the warning rings on into the drop
                    break;
                case HallowedSummoner.State.Slam:
                    Play(slamBoom);
                    Play(eruption);
                    break;
                case HallowedSummoner.State.Return:
                    Play(returnWhoosh);
                    break;

                case HallowedSummoner.State.DashCharge:
                    StartCharge(OrFallback(dashCharge, throwCharge), dashChargeAlign, length);
                    break;
                case HallowedSummoner.State.Dash:
                    FadeCharge(0.08f);
                    Play(OrFallback(dashWhoosh, rise));
                    break;

                case HallowedSummoner.State.PhaseShift:
                    FadeCharge(0.1f);
                    Play(phaseRoar, phaseRoarDelay);
                    break;

                case HallowedSummoner.State.Dead:
                    FadeCharge(0.1f);
                    Play(deathCry);
                    Play(deathFall, deathFallDelay);
                    FadeDrone(1.5f);
                    break;
            }
        }

        void OnNoticed() => Play(notice);

        /// <summary>The sound, or if it has no clip, the fallback's clip at the sound's own volume and pitch.</summary>
        static Sound OrFallback(Sound s, Sound fallback) =>
            s.clip != null ? s : new Sound { clip = fallback.clip, volume = s.volume, pitch = s.pitch };

        void OnFlameThrown(BossFlame flame)
        {
            if (fireballLoop.clip == null) return;
            var src = flame.Loop;
            Configure(src);
            src.clip = fireballLoop.clip;
            src.volume = fireballLoop.volume;
            src.pitch = fireballLoop.pitch;
            src.loop = true;
            src.time = Random.Range(0f, fireballLoop.clip.length * 0.8f);   // not the same crackle every throw
            src.Play();
        }

        // ---------- playing ----------

        void Play(Sound s, float delay = 0f)
        {
            if (s == null || s.clip == null) return;
            // The next free voice, or the oldest one if all six are busy.
            AudioSource src = null;
            for (int i = 0; i < Voices && src == null; i++)
            {
                var candidate = shots[(nextShot + i) % Voices];
                if (!candidate.isPlaying) src = candidate;
            }
            if (src == null) src = shots[nextShot];
            nextShot = (nextShot + 1) % Voices;

            src.clip = s.clip;
            src.volume = s.volume;
            src.pitch = s.pitch;
            if (delay > 0f) src.PlayDelayed(delay);
            else src.Play();
        }

        /// <summary>
        /// Plays a charge-up so the clip reaches alignAt just as the charge (length seconds) ends:
        /// a short charge skips into the clip, a long one waits a moment before starting.
        /// </summary>
        void StartCharge(Sound s, float alignAt, float length)
        {
            if (s == null || s.clip == null) return;
            if (chargeFade != null) { StopCoroutine(chargeFade); chargeFade = null; }
            charge.Stop();
            charge.clip = s.clip;
            charge.volume = s.volume;
            charge.pitch = s.pitch;
            charge.loop = false;
            float skip = alignAt - length;
            if (skip > 0f)
            {
                charge.time = Mathf.Min(skip, s.clip.length - 0.05f);
                charge.Play();
            }
            else
            {
                charge.time = 0f;
                charge.PlayDelayed(-skip);
            }
        }

        void FadeCharge(float seconds)
        {
            if (!charge.isPlaying) return;
            if (chargeFade != null) StopCoroutine(chargeFade);
            chargeFade = StartCoroutine(FadeOut(charge, seconds, () => chargeFade = null));
        }

        void StartDrone()
        {
            if (idleDrone.clip == null) return;
            if (droneFade != null) { StopCoroutine(droneFade); droneFade = null; }
            drone.clip = idleDrone.clip;
            drone.pitch = idleDrone.pitch;
            drone.volume = 0f;
            drone.Play();
            droneFade = StartCoroutine(FadeTo(drone, idleDrone.volume, 2f));
        }

        void FadeDrone(float seconds)
        {
            if (!drone.isPlaying) return;
            if (droneFade != null) StopCoroutine(droneFade);
            droneFade = StartCoroutine(FadeOut(drone, seconds, () => droneFade = null));
        }

        static IEnumerator FadeOut(AudioSource src, float seconds, System.Action done)
        {
            float from = src.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                src.volume = Mathf.Lerp(from, 0f, t / seconds);
                yield return null;
            }
            src.Stop();
            src.volume = from;
            done?.Invoke();
        }

        static IEnumerator FadeTo(AudioSource src, float target, float seconds)
        {
            float from = src.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                src.volume = Mathf.Lerp(from, target, t / seconds);
                yield return null;
            }
            src.volume = target;
        }

        // ---------- sources ----------

        AudioSource MakeSource()
        {
            var src = voice.gameObject.AddComponent<AudioSource>();
            Configure(src);
            return src;
        }

        void Configure(AudioSource src)
        {
            src.playOnAwake = false;
            src.spatialBlend = spatialBlend;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
        }
    }
}
