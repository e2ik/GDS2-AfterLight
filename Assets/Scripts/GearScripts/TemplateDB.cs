using System.Collections.Generic;
using UnityEngine;

// Common parent for every template database so GameDatabase can read .Templates uniformly.
public abstract class TemplateDB<T> : ScriptableObject where T : class
{
    public abstract List<T> Templates { get; }
}
