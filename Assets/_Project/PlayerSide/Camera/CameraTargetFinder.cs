using System.Collections;
using Hollow.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Hollow.PlayerSide
{
    /// <summary>
    /// Points the Cinemachine camera at the Knight automatically (via Services.Player),
    /// so the CameraRig prefab works in any scene without dragging the Player in.
    /// When the boss takes the stage (GameEvents.BossSpotlight) the camera pans over to it,
    /// holds, and pans back to the Knight just as he gets his controls back.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraTargetFinder : MonoBehaviour
    {
        [Header("Boss spotlight")]
        [Tooltip("Where the camera aims, above the boss's origin (the tip of its tail).")]
        [SerializeField] float spotlightHeight = 2.5f;
        [SerializeField] float panInTime = 0.6f;
        [SerializeField] float panOutTime = 0.5f;

        CinemachineCamera cam;
        Transform focus;
        Coroutine spotlight;

        void Awake() => cam = GetComponent<CinemachineCamera>();

        void OnEnable() => GameEvents.BossSpotlight += OnBossSpotlight;
        void OnDisable() => GameEvents.BossSpotlight -= OnBossSpotlight;

        void OnDestroy()
        {
            if (focus != null) Destroy(focus.gameObject);
        }

        void LateUpdate()
        {
            if (cam.Follow == null && Services.Player != null)
            {
                cam.Follow = Services.Player;
                cam.PreviousStateIsValid = false;   // snap to him instead of gliding in
            }
        }

        void OnBossSpotlight(Transform boss, float seconds)
        {
            if (boss == null || Services.Player == null) return;
            if (spotlight != null) StopCoroutine(spotlight);
            spotlight = StartCoroutine(Spotlight(boss, seconds));
        }

        /// <summary>
        /// The camera follows a helper point that glides from the Knight to the boss, stays on the
        /// boss (even as it moves), and glides back in the last moments.
        /// </summary>
        IEnumerator Spotlight(Transform boss, float seconds)
        {
            Transform knight = Services.Player;
            if (focus == null) focus = new GameObject("Camera Focus").transform;
            focus.position = knight.position;
            cam.Follow = focus;

            float panIn = Mathf.Min(panInTime, seconds * 0.4f);
            float panOut = Mathf.Min(panOutTime, seconds * 0.4f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Vector3 from = knight != null ? knight.position : focus.position;
                Vector3 to = boss != null ? boss.position + Vector3.up * spotlightHeight : from;
                float k = t < panIn ? Smooth(t / panIn)
                        : t > seconds - panOut ? Smooth((seconds - t) / panOut)
                        : 1f;
                focus.position = Vector3.Lerp(from, to, k);
                yield return null;
            }

            if (knight != null) cam.Follow = knight;
            spotlight = null;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
