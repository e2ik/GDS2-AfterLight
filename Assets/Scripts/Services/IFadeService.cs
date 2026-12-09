using UnityEngine;

public interface IFadeService
{
    bool IsAvailable { get; }
    CanvasGroup Group { get; }
    Coroutine FadeTo(float targetAlpha, float duration);
    Coroutine FadeOut(float duration);
    Coroutine FadeIn(float duration);
}
