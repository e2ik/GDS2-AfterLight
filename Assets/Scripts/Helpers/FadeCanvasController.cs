using System.Collections;
using UnityEngine;

public class FadeCanvasController : MonoBehaviour, IFadeService
{
    [SerializeField] private CanvasGroup canvasGroup;

    public CanvasGroup Group => canvasGroup;

    public bool IsAvailable => true;

    private void OnDestroy()
    {
        if (Services.TryGet(out IFadeService current) && ReferenceEquals(current, this))
            Services.Register<IFadeService>(NullFadeService.Instance);
    }

    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (Services.TryGet(out IFadeService existing) && existing is FadeCanvasController other && other != null && other != this)
        {
            Destroy(gameObject);
            return;
        }

        Services.Register<IFadeService>(this);
        if (transform.parent == null) DontDestroyOnLoad(gameObject);

        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
    }

    public Coroutine FadeTo(float targetAlpha, float duration)
    {
        if (canvasGroup == null)
        {
            Debug.LogError("[FadeCanvasController] No CanvasGroup assigned/found.", this);
            return null;
        }

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha, duration));
        return fadeRoutine;
    }

    public Coroutine FadeOut(float duration) => FadeTo(1f, duration);

    public Coroutine FadeIn(float duration) => FadeTo(0f, duration);

    private IEnumerator FadeRoutine(float targetAlpha, float duration)
    {
        float startAlpha = canvasGroup.alpha;

        if (duration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            fadeRoutine = null;
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t / duration);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }
}