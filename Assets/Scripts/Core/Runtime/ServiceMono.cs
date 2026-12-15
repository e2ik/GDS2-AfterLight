using UnityEngine;

/// <summary>
/// Base class for MonoBehaviour services. Handles duplicate suppression,
/// registration and teardown so a service only needs its own behaviour.
/// </summary>
public abstract class ServiceMono<TService> : MonoBehaviour where TService : class
{
    /// <summary>Override to re-seed a null stub on destroy instead of leaving the slot empty.</summary>
    protected virtual TService NullService => null;

    private TService self;

    private void Awake()
    {
        self = (TService)(object)this;
        if (self == null)
        {
            Debug.LogError($"[ServiceMono] {GetType().Name} does not implement {typeof(TService).Name}.", this);
            return;
        }

        if (Services.TryGet<TService>(out var existing) && existing != null && !ReferenceEquals(existing, self))
        {
            var stub = NullService;
            // A registered null-stub is not a real owner; only a live instance blocks us.
            if (stub == null || !ReferenceEquals(existing, stub))
            {
                Destroy(gameObject);
                return;
            }
        }

        Services.Register<TService>(self);
        OnRegistered();
    }

    private void OnDestroy()
    {
        OnUnregistered();
        if (self != null && ReferenceEquals(Services.GetOrNull<TService>(), self))
        {
            var stub = NullService;
            if (stub != null) Services.Register<TService>(stub);
            else Services.Unregister<TService>(self);
        }
    }

    protected virtual void OnRegistered() { }
    protected virtual void OnUnregistered() { }
}

/// <summary>
/// Multi-interface variant of <see cref="ServiceMono{TService}"/> for a service that
/// exposes three interfaces at once. The derived class must declare all three.
/// </summary>
public abstract class ServiceMono<TA, TB, TC> : MonoBehaviour
    where TA : class where TB : class where TC : class
{
    protected virtual TA NullA => null;
    protected virtual TB NullB => null;
    protected virtual TC NullC => null;

    private TA a; private TB b; private TC c;

    private void Awake()
    {
        a = (TA)(object)this; b = (TB)(object)this; c = (TC)(object)this;
        if (a == null || b == null || c == null)
        {
            Debug.LogError($"[ServiceMono] {GetType().Name} does not implement all three interfaces.", this);
            return;
        }

        if (Occupied(a, NullA) || Occupied(b, NullB) || Occupied(c, NullC))
        {
            Destroy(gameObject);
            return;
        }

        Services.Register<TA>(a); Services.Register<TB>(b); Services.Register<TC>(c);
        OnRegistered();
    }

    private void OnDestroy()
    {
        OnUnregistered();
        Teardown(a, NullA);
        Teardown(b, NullB);
        Teardown(c, NullC);
    }

    private static bool Occupied<T>(T self, T stub) where T : class
    {
        if (!Services.TryGet<T>(out var existing) || existing == null) return false;
        if (ReferenceEquals(existing, self)) return false;
        if (stub != null && ReferenceEquals(existing, stub)) return false;
        return true;
    }

    private static void Teardown<T>(T self, T stub) where T : class
    {
        if (self == null) return;
        if (!ReferenceEquals(Services.GetOrNull<T>(), self)) return;
        if (stub != null) Services.Register<T>(stub);
        else Services.Unregister<T>(self);
    }

    protected virtual void OnRegistered() { }
    protected virtual void OnUnregistered() { }
}
