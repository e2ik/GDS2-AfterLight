#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public class ParticleDatabaseAsset : ScriptableObject
{
    public List<PSpawner.ParticleMapping> entries = new List<PSpawner.ParticleMapping>();
}
#endif
