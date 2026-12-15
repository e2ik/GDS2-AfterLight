using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EventBus
{
    private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

    public void Subscribe<T>(Action<T> handler) where T : struct
    {
        if (handler == null) return;
        Type key = typeof(T);
        _handlers.TryGetValue(key, out Delegate existing);

        if (existing != null)
        {
            foreach (Delegate entry in existing.GetInvocationList())
            {
                if (entry.Equals(handler)) return;
            }
        }

        _handlers[key] = Delegate.Combine(existing, handler);
    }

    public void Unsubscribe<T>(Action<T> handler) where T : struct
    {
        if (handler == null) return;
        Type key = typeof(T);
        if (!_handlers.TryGetValue(key, out Delegate existing)) return;

        Delegate remaining = Delegate.Remove(existing, handler);
        if (remaining == null) _handlers.Remove(key);
        else _handlers[key] = remaining;
    }

    public void Publish<T>(T evt) where T : struct
    {
        if (!_handlers.TryGetValue(typeof(T), out Delegate existing)) return;

        Delegate[] invocations = existing.GetInvocationList();
        for (int i = 0; i < invocations.Length; i++)
        {
            try
            {
                ((Action<T>)invocations[i])(evt);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    public void Clear()
    {
        _handlers.Clear();
    }
}
