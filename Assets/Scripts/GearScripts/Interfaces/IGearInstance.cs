using System;

// Shared identity for every gear/gem/weapon instance so equipped-checks compare by GUID in one place.
public interface IGearInstance
{
    string InstanceGUID { get; }

    static bool Matches(IGearInstance a, IGearInstance b) =>
        a != null && b != null &&
        !string.IsNullOrEmpty(a.InstanceGUID) && !string.IsNullOrEmpty(b.InstanceGUID) &&
        a.InstanceGUID == b.InstanceGUID;
}
