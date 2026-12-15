using System;
using System.Collections;
using UnityEngine;

// Polls a service and re-runs onRebind whenever the registered instance changes (initial bind included).
public static class ServiceRebind
{
    const float PollSeconds = 0.25f;

    public static void Start<TService>(MonoBehaviour owner, Func<TService> getService, Func<bool> isAlive, Action<TService> onRebind)
    {
        if (owner == null) return;
        owner.StartCoroutine(Run(getService, isAlive, onRebind));
    }

    // Pure rebind decision: fires when current differs from bound (including the first non-default value).
    public static bool Step<TService>(ref TService bound, Func<TService> getService, Action<TService> onRebind)
    {
        TService current = getService();
        if (ReferenceEquals(current, bound)) return false;
        bound = current;
        onRebind(current);
        return true;
    }

    static IEnumerator Run<TService>(Func<TService> getService, Func<bool> isAlive, Action<TService> onRebind)
    {
        TService bound = default;
        while (isAlive())
        {
            yield return new WaitForSecondsRealtime(PollSeconds);
            if (!isAlive()) yield break;
            Step(ref bound, getService, onRebind);
        }
    }
}