using System;
using System.Collections;
using UnityEngine;

namespace Mahjong.Effects
{
    /// <summary>Small coroutine tween kit with proper easing curves.</summary>
    public static class Tween
    {
        public static float EaseOutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static float EaseOutBounce(float t)
        {
            const float n1 = 7.5625f;
            const float d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
            if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
            t -= 2.625f / d1;
            return n1 * t * t + 0.984375f;
        }

        /// <summary>Run an eased 0..1 animation. Returns an enumerator for StartCoroutine.</summary>
        public static IEnumerator Run(float duration, Func<float, float> ease, Action<float> apply,
            Action onComplete = null, float delay = 0f)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                float t = duration <= 0f ? 1f : Mathf.Clamp01((Time.realtimeSinceStartup - start) / duration);
                if (apply != null) apply(ease(t));
                if (t >= 1f) break;
                yield return null;
            }
            if (onComplete != null) onComplete();
        }

        public static IEnumerator Wait(float seconds, Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (then != null) then();
        }
    }
}
