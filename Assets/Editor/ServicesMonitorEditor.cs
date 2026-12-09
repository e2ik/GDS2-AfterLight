using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityObject = UnityEngine.Object;

[CustomEditor(typeof(ServicesMonitor))]
public class ServicesMonitorEditor : Editor
{
    private const float HeartbeatSeconds = 0.5f;
    private const int MaxSwapLogShown = 20;
    private static readonly Color ActiveColor = new Color(0.3f, 0.65f, 0.3f);
    private static readonly Color EmptyColor = Color.gray;
    private static readonly Color DestroyedColor = new Color(0.85f, 0.55f, 0.15f);

    private int _lastVersion = -1;
    private double _lastRepaintTime;

    private void OnEnable()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
    }

    private void OnEditorUpdate()
    {
        if (Services.RegistryVersion != _lastVersion ||
            EditorApplication.timeSinceStartup - _lastRepaintTime >= HeartbeatSeconds)
        {
            _lastVersion = Services.RegistryVersion;
            _lastRepaintTime = EditorApplication.timeSinceStartup;
            Repaint();
        }
    }

    public override void OnInspectorGUI()
    {
        if (target == null)
        {
            EditorGUILayout.HelpBox("The ServicesMonitor component no longer exists.", MessageType.Warning);
            return;
        }

        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter play mode to see the live service registry.", MessageType.Info);
            return;
        }

        List<(Type ServiceType, object Instance)> snapshot = Services.GetSnapshot();

        int activeCount = 0;
        foreach (var entry in snapshot)
        {
            if (IsActive(entry.Instance)) activeCount++;
        }

        EditorGUILayout.LabelField($"Services ({activeCount} active / {snapshot.Count} known)", EditorStyles.boldLabel);

        foreach ((Type serviceType, object instance) in snapshot)
        {
            DrawServiceRow(serviceType, instance);
        }

        DrawSwapLog();
    }

    private static bool IsActive(object instance)
    {
        return instance != null && !(instance is UnityObject unityObject && unityObject == null);
    }

    private static void DrawServiceRow(Type serviceType, object instance)
    {
        string description;
        Color color;

        if (instance == null)
        {
            description = "(empty)";
            color = EmptyColor;
        }
        else if (instance is UnityObject unityObject && unityObject == null)
        {
            description = $"{instance.GetType().Name} [destroyed]";
            color = DestroyedColor;
        }
        else if (instance is Component component)
        {
            description = $"{component.gameObject.name} ({instance.GetType().Name})";
            color = ActiveColor;
        }
        else
        {
            description = instance.GetType().Name;
            color = ActiveColor;
        }

        Color previousColor = GUI.color;
        GUI.color = color;
        EditorGUILayout.LabelField(serviceType.Name, description);
        GUI.color = previousColor;
    }

    private static void DrawSwapLog()
    {
        IReadOnlyList<string> swaps = Services.GetSwapLog();
        if (swaps.Count == 0) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Registration Swaps ({swaps.Count})", EditorStyles.boldLabel);

        StringBuilder text = new StringBuilder();
        int firstShown = Mathf.Max(0, swaps.Count - MaxSwapLogShown);
        if (firstShown > 0) text.AppendLine($"... {firstShown} older entries hidden");
        for (int i = firstShown; i < swaps.Count; i++) text.AppendLine(swaps[i]);

        EditorGUILayout.HelpBox(text.ToString().TrimEnd(), MessageType.Info);
    }
}
