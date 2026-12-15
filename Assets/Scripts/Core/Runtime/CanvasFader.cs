using System.Collections;
using UnityEngine;

// Lerp a CanvasGroup's alpha to target over duration on unscaled time.
public static class CanvasFader
{
    public static IEnumerator Fade(CanvasGroup group, float targetAlpha, float duration)
    {
        float start = group.alpha;
        if (duration <= 0f)
        {
            group.alpha = targetAlpha;
            yield break;
        }
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, targetAlpha, t / duration);
            yield return null;
        }
        group.alpha = targetAlpha;
    }
}