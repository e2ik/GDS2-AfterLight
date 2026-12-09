using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

[ExecuteAlways]
public class InputActionPrompt : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private InputActionReference action;
    [SerializeField] private InputIconDatabase icons;
    [SerializeField] private string compositePart;

    private InputAction runtimeAction;
    private InputAction CurrentAction => runtimeAction ?? (action != null ? action.action : null);
    private InputIconDatabase Icons => icons != null ? icons : InputManager.Icons;

    [Header("Display")]
    [SerializeField] private Image iconImage;
    [SerializeField] private SpriteRenderer iconRenderer;
    [SerializeField] private TMP_Text keyLabel;
    [SerializeField] private bool upperCaseKeys = true;
    [SerializeField] private bool resizeWidthToSprite = false;

    [Header("Click")]
    [SerializeField] private bool clickToPerform = true;
    [SerializeField, Min(0f)] private float clickHoldPadding = 0.05f;

    private Coroutine clickRoutine;

    [Header("Icon Glow")]
    [SerializeField] private Color iconColor = Color.white;
    [SerializeField, Min(0f)] private float iconIntensity = 1f;

    private static readonly int TintId = Shader.PropertyToID("_Color");
    private Material imageMaterial;
    private float alphaMultiplier = 1f;
    private bool glowSuppressed;
    private Color tintColor = Color.white;
    private float tintAmount;

    private bool pendingRefresh;
    private Sprite shownSprite;

    public float DisplayAspect => shownSprite != null && shownSprite.rect.height > 0f
        ? shownSprite.rect.width / shownSprite.rect.height
        : 1f;
    private bool warnedMissingIcons;

    private void OnEnable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Subscribe<DeviceChanged>(HandleDeviceChanged);
        InputSystem.onActionChange += HandleActionChange;
        Refresh();
    }

    private void OnDisable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Unsubscribe<DeviceChanged>(HandleDeviceChanged);
        InputSystem.onActionChange -= HandleActionChange;
        clickRoutine = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!clickToPerform || !Application.isPlaying) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;
        PerformAction();
    }

    public void PerformAction()
    {
        if (clickRoutine != null) return;

        InputAction inputAction = CurrentAction;
        if (inputAction == null || !inputAction.enabled) return;
        if (!TryGetClickControl(inputAction, out ButtonControl control, out int bindingIndex)) return;

        float holdTime = UsesHold(inputAction, bindingIndex) ? InputSystem.settings.defaultHoldTime + clickHoldPadding : 0f;
        clickRoutine = StartCoroutine(ClickRoutine(control, holdTime));
    }

    private IEnumerator ClickRoutine(ButtonControl control, float holdTime)
    {
        control.QueueValueChange(1f);
        yield return null;

        float elapsed = 0f;
        while (elapsed < holdTime)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (control.device != null && control.device.added) control.QueueValueChange(0f);
        clickRoutine = null;
    }

    private bool TryGetClickControl(InputAction inputAction, out ButtonControl result, out int resultBinding)
    {
        result = null;
        resultBinding = -1;
        ButtonControl fallback = null;
        int fallbackBinding = -1;
        bool wantPart = !string.IsNullOrEmpty(compositePart);

        foreach (InputControl control in inputAction.controls)
        {
            if (!(control is ButtonControl button) || control.device is Mouse) continue;

            int index = inputAction.GetBindingIndexForControl(control);
            bool partMatches = !wantPart || (index >= 0 && string.Equals(inputAction.bindings[index].name, compositePart, System.StringComparison.OrdinalIgnoreCase));

            if (control.device is Keyboard && partMatches)
            {
                result = button;
                resultBinding = index;
                return true;
            }

            if (fallback == null && partMatches)
            {
                fallback = button;
                fallbackBinding = index;
            }
        }

        result = fallback;
        resultBinding = fallbackBinding;
        return result != null;
    }

    private static bool UsesHold(InputAction inputAction, int bindingIndex)
    {
        if (ContainsHold(inputAction.interactions)) return true;
        if (bindingIndex < 0 || bindingIndex >= inputAction.bindings.Count) return false;

        if (ContainsHold(inputAction.bindings[bindingIndex].effectiveInteractions)) return true;

        for (int i = bindingIndex - 1; i >= 0 && inputAction.bindings[i + 1].isPartOfComposite; i--)
        {
            if (inputAction.bindings[i].isComposite) return ContainsHold(inputAction.bindings[i].effectiveInteractions);
        }

        return false;
    }

    private static bool ContainsHold(string interactions)
    {
        return !string.IsNullOrEmpty(interactions) && interactions.IndexOf("hold", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void OnDestroy()
    {
        if (imageMaterial != null) Destroy(imageMaterial);
    }

    public void SetGlow(Color color, float intensity)
    {
        iconColor = color;
        iconIntensity = Mathf.Max(0f, intensity);
        ApplyGlow();
    }

    public void SetFade(float alpha, bool suppressGlow)
    {
        alpha = Mathf.Clamp01(alpha);
        if (Mathf.Approximately(alpha, alphaMultiplier) && suppressGlow == glowSuppressed) return;

        alphaMultiplier = alpha;
        glowSuppressed = suppressGlow;
        ApplyGlow();
    }

    public void SetTint(Color color, float amount)
    {
        amount = Mathf.Clamp01(amount);
        if (color == tintColor && Mathf.Approximately(amount, tintAmount)) return;

        tintColor = color;
        tintAmount = amount;
        ApplyGlow();
    }

    public bool Owns(Component component) => component != null && (component == iconImage || component == iconRenderer);

    private void ApplyGlow()
    {
        float intensity = glowSuppressed ? Mathf.Min(1f, iconIntensity) : iconIntensity;
        float alpha = iconColor.a * alphaMultiplier;
        Color tinted = Color.Lerp(iconColor, iconColor * tintColor, tintAmount);

        if (iconRenderer != null)
            iconRenderer.color = new Color(tinted.r * intensity, tinted.g * intensity, tinted.b * intensity, alpha);

        if (iconImage != null)
        {
            iconImage.color = new Color(tinted.r, tinted.g, tinted.b, alpha);

            if (Application.isPlaying)
            {
                if (imageMaterial == null && !Mathf.Approximately(iconIntensity, 1f))
                {
                    Material source = iconImage.material != null ? iconImage.material : Graphic.defaultGraphicMaterial;
                    imageMaterial = new Material(source) { name = $"{source.name} (Prompt Glow)" };
                    iconImage.material = imageMaterial;
                }

                if (imageMaterial != null && imageMaterial.HasProperty(TintId))
                    imageMaterial.SetColor(TintId, new Color(intensity, intensity, intensity, 1f));
            }
        }
    }

    private void Start() => Refresh();

    private void LateUpdate()
    {
        if (pendingRefresh) Refresh();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying) pendingRefresh = true;
    }
#endif

    public void SetAction(InputActionReference newAction)
    {
        action = newAction;
        runtimeAction = null;
        Refresh();
    }

    public void SetAction(InputAction newAction, string part = null)
    {
        runtimeAction = newAction;
        compositePart = part;
        Refresh();
    }

    private void HandleDeviceChanged(DeviceChanged evt) => Refresh();

    private void HandleActionChange(object obj, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged) Refresh();
    }

    public void Refresh()
    {
        InputAction inputAction = CurrentAction;
        InputIconDatabase icons = Icons;

        if (inputAction == null) { pendingRefresh = false; return; }

        if (icons == null)
        {
            pendingRefresh = true;
            if (Application.isPlaying && !warnedMissingIcons && Time.timeSinceLevelLoad > 1f)
            {
                warnedMissingIcons = true;
                Debug.LogWarning($"[InputActionPrompt] '{name}' has no Input Icon Database. Assign one here or on the InputManager.", this);
            }
            return;
        }

        pendingRefresh = false;

        InputDeviceType device = Application.isPlaying ? InputManager.CurrentDevice : InputDeviceType.KeyboardMouse;
        bool wantGamepad = device != InputDeviceType.KeyboardMouse;

        string control;
        bool isMouse;
        string display;

        bool partResolved = false;

        if (InputBindingUtility.TryFindBinding(inputAction, wantGamepad, compositePart, out int bindingIndex, out control, out isMouse))
        {
            display = inputAction.GetBindingDisplayString(bindingIndex, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            partResolved = !string.IsNullOrEmpty(compositePart) && inputAction.bindings[bindingIndex].isPartOfComposite;
        }
        else if (!InputBindingUtility.TryFindResolvedControl(inputAction, wantGamepad, out control, out isMouse, out display))
        {
            Show(null, string.Empty);
            return;
        }

        if (wantGamepad)
        {
            Sprite sprite = null;

            if (!partResolved && !string.IsNullOrEmpty(compositePart))
                sprite = icons.GetGamepadSprite(device, control + "/" + compositePart.ToLowerInvariant());

            if (sprite == null) sprite = icons.GetGamepadSprite(device, control);
            Show(sprite, sprite != null ? string.Empty : display);
            return;
        }

        if (isMouse)
        {
            Sprite mouseSprite = icons.GetMouseSprite(control);
            if (mouseSprite != null)
            {
                Show(mouseSprite, string.Empty);
                return;
            }
        }

        Sprite keySprite = icons.GetKeySprite(control);
        if (keySprite != null)
        {
            Show(keySprite, string.Empty);
            return;
        }

        string label = icons.GetKeyLabel(control, display);
        if (upperCaseKeys) label = label.ToUpperInvariant();
        Show(icons.GetKeycap(label), label);
    }

    private void Show(Sprite sprite, string label)
    {
        shownSprite = sprite;
        ApplyGlow();

        if (resizeWidthToSprite && sprite != null && transform is RectTransform rect)
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, rect.rect.height * DisplayAspect);

        if (iconImage != null)
        {
            iconImage.sprite = sprite;
            iconImage.enabled = sprite != null;
        }

        if (iconRenderer != null)
            iconRenderer.sprite = sprite;

        if (keyLabel != null)
        {
            keyLabel.text = label;
            keyLabel.enabled = !string.IsNullOrEmpty(label);
        }
    }
}