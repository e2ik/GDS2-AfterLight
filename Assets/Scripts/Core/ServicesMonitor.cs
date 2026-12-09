using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class ServicesMonitor : MonoBehaviour
{
    [Tooltip("Log the active services to the console once when play mode starts.")]
    public bool logActiveServicesOnStart;

    private void Start()
    {
        if (!logActiveServicesOnStart) return;

        List<(Type ServiceType, object Instance)> snapshot = Services.GetSnapshot();

        StringBuilder report = new StringBuilder();
        int active = 0;
        foreach ((Type serviceType, object instance) in snapshot)
        {
            if (instance == null) continue;
            active++;
            string source = instance is Component component ? component.gameObject.name : instance.GetType().Name;
            report.AppendLine($"  {serviceType.Name} -> {source}");
        }

        Debug.Log($"[ServicesMonitor] {active} active service(s) of {snapshot.Count} known slot(s):\n{report}", this);
    }
}
