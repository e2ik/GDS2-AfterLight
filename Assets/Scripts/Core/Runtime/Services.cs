using System;
using System.Collections.Generic;

public static class Services
{
    private static class Holder<T> where T : class
    {
        public static T Value;
        public static bool Tracked;
    }

    private static readonly List<Action> Clearers = new List<Action>();

    private static readonly Dictionary<Type, Func<object>> Accessors = new Dictionary<Type, Func<object>>();
    private static readonly List<string> SwapLog = new List<string>();
    private const int MaxSwapLogEntries = 200;

    public static void Register<T>(T service) where T : class
    {
        if (service == null) throw new ArgumentNullException(nameof(service));

        if (!Holder<T>.Tracked)
        {
            Holder<T>.Tracked = true;
            Accessors[typeof(T)] = () => Holder<T>.Value;
            Clearers.Add(() =>
            {
                Holder<T>.Value = null;
                Holder<T>.Tracked = false;
                Accessors.Remove(typeof(T));
            });
        }

        T previous = Holder<T>.Value;
        if (previous != null && !ReferenceEquals(previous, service))
        {
            SwapLog.Add($"[{DateTime.Now:HH:mm:ss}] {typeof(T).Name}: {previous.GetType().Name} -> {service.GetType().Name}");
            if (SwapLog.Count > MaxSwapLogEntries) SwapLog.RemoveAt(0);
        }

        Holder<T>.Value = service;
        RegistryVersion++;
    }

    public static T Get<T>() where T : class
    {
        T value = Holder<T>.Value;
        if (value == null) throw new InvalidOperationException($"Service {typeof(T).Name} is not registered.");
        return value;
    }

    public static T GetOrNull<T>() where T : class => Holder<T>.Value;

    public static bool TryGet<T>(out T service) where T : class
    {
        service = Holder<T>.Value;
        return service != null;
    }

    public static void Unregister<T>() where T : class
    {
        Holder<T>.Value = null;
        RegistryVersion++;
    }

    public static void Unregister<T>(T expected) where T : class
    {
        if (ReferenceEquals(Holder<T>.Value, expected))
            Holder<T>.Value = null;
        RegistryVersion++;
    }

    public static void Reset()
    {
        for (int i = 0; i < Clearers.Count; i++) Clearers[i]();
        Clearers.Clear();
        SwapLog.Clear();
        RegistryVersion++;
    }

    public static int RegistryVersion { get; private set; }

    public static List<(Type ServiceType, object Instance)> GetSnapshot()
    {
        List<(Type ServiceType, object Instance)> result = new List<(Type ServiceType, object Instance)>(Accessors.Count);
        foreach (KeyValuePair<Type, Func<object>> accessor in Accessors)
        {
            result.Add((accessor.Key, accessor.Value()));
        }
        result.Sort((a, b) => string.CompareOrdinal(a.ServiceType.Name, b.ServiceType.Name));
        return result;
    }

    public static IReadOnlyList<string> GetSwapLog() => SwapLog;
}
