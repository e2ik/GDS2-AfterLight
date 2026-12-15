using UnityEngine;

// Subscribes to DeviceChanged for the component's lifetime; Apply runs on enable and on every device change.
public abstract class DeviceListener : MonoBehaviour
{
    void OnEnable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Subscribe<DeviceChanged>(HandleDeviceChanged);
        Apply();
    }

    void OnDisable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Unsubscribe<DeviceChanged>(HandleDeviceChanged);
    }

    void HandleDeviceChanged(DeviceChanged evt) => Apply();

    protected abstract void Apply();
}