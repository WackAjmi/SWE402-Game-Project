using UnityEngine;

namespace Hollow.PlayerSide
{
    /// <summary>
    /// Tints the Knight's sprite through a list of colours for a while, then back to normal
    /// (the hurt blink and the green Focus heal). With the Hollow/Sprite Lit FX material on the
    /// sprite it can also flash it pure white (FlashWhite), which a colour tint can't do.
    /// </summary>
    public class SpriteFlasher : MonoBehaviour
    {
        [SerializeField] SpriteRenderer target;   // the SpriteRenderer on Visual

        Color baseColor = Color.white;
        Color[] colors;
        float endTime, interval = 0.08f;

        static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        MaterialPropertyBlock block;
        bool canFlashWhite;
        float whiteStart = -1f, whiteLength, whitePeak;

        public bool IsFlashing => Time.time < endTime;

        void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            if (target != null) baseColor = target.color;
            canFlashWhite = target != null && target.sharedMaterial != null && target.sharedMaterial.HasProperty(FlashAmountId);
            block = new MaterialPropertyBlock();
        }

        /// <summary>Flashes the sprite white, fading back over the given time. Needs the Hollow/Sprite Lit FX material.</summary>
        public void FlashWhite(float seconds, float amount = 1f)
        {
            if (!canFlashWhite) return;
            whiteStart = Time.time;
            whiteLength = Mathf.Max(0.01f, seconds);
            whitePeak = amount;
        }

        /// <summary>Cycle through <paramref name="cycle"/> every <paramref name="step"/> seconds for <paramref name="duration"/> seconds.</summary>
        public void Flash(Color[] cycle, float duration, float step = 0.08f)
        {
            colors = cycle;
            endTime = Time.time + duration;
            interval = Mathf.Max(0.01f, step);
        }

        public void Stop()
        {
            endTime = 0f;
            if (target != null) target.color = baseColor;
            if (whiteStart >= 0f) { whiteStart = -1f; SetWhite(0f); }
        }

        void SetWhite(float amount)
        {
            target.GetPropertyBlock(block);
            block.SetFloat(FlashAmountId, amount);
            target.SetPropertyBlock(block);
        }

        void LateUpdate()
        {
            if (target == null) return;
            if (whiteStart >= 0f)
            {
                float k = 1f - (Time.time - whiteStart) / whiteLength;
                if (k <= 0f) { k = 0f; whiteStart = -1f; }
                SetWhite(whitePeak * k);
            }
            if (colors == null || colors.Length == 0 || !IsFlashing)
            {
                target.color = baseColor;
                return;
            }
            int i = (int)(Time.time / interval) % colors.Length;
            target.color = colors[i];
        }
    }
}
