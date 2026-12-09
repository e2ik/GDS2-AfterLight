using UnityEngine;

public sealed class NullFadeService : IFadeService
{
    public static readonly NullFadeService Instance = new NullFadeService();

    private NullFadeService() { }

    public bool IsAvailable => false;
    public CanvasGroup Group => null;
    public Coroutine FadeTo(float targetAlpha, float duration) => null;
    public Coroutine FadeOut(float duration) => null;
    public Coroutine FadeIn(float duration) => null;
}
