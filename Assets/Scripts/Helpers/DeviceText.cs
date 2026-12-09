using TMPro;
using UnityEngine;

public class DeviceText : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [SerializeField] private string gamepadText = "L1 <";
    [SerializeField] private string keyboardText = "Q <";

    private void Awake()
    {
        if (text == null) text = GetComponentInChildren<TMP_Text>(true);
    }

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
        if (text == null) return;
        text.text = InputManager.IsUsingGamepad ? gamepadText : keyboardText;
    }
}