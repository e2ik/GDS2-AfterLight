using UnityEngine;

public class DeviceVisibility : MonoBehaviour
{
    public enum ShowWhen { Gamepad, KeyboardMouse }

    [SerializeField] private ShowWhen showWhen = ShowWhen.Gamepad;
    [SerializeField] private GameObject[] targets;

    private void OnEnable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Subscribe<DeviceChanged>(HandleDeviceChanged);
        Apply();
    }

    private void OnDisable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Unsubscribe<DeviceChanged>(HandleDeviceChanged);
    }

    private void HandleDeviceChanged(DeviceChanged evt) => Apply();

    private void Apply()
    {
        bool usingGamepad = InputManager.IsUsingGamepad;
        bool visible = showWhen == ShowWhen.Gamepad ? usingGamepad : !usingGamepad;

        if (targets == null) return;

        foreach (GameObject target in targets)
        {
            if (target != null && target != gameObject && target.activeSelf != visible)
                target.SetActive(visible);
        }
    }
}