using TMPro;
using UnityEngine;

public class DeviceText : DeviceListener
{
    [SerializeField] private TMP_Text text;
    [SerializeField] private string gamepadText = "L1 <";
    [SerializeField] private string keyboardText = "Q <";

    private void Awake()
    {
        if (text == null) text = GetComponentInChildren<TMP_Text>(true);
    }

    protected override void Apply()
    {
        if (text == null) return;
        text.text = InputManager.IsUsingGamepad ? gamepadText : keyboardText;
    }
}