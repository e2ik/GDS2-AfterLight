using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

[RequireComponent(typeof(CanvasGroup))]
public class LootPickupEntry : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI Elements")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private Image borderImage;

    [Header("Border")]
    [SerializeField] private Color noRarityBorderColor = Color.white;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private LootPickupDisplay owner;

    private string itemName;
    private string tooltipBody;
    private object item;

    private float holdDuration;
    private float fadeDuration;
    private float spawnTime;
    private bool isHovered;
    private bool isInspected;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();
    }

    private void Update()
    {
        if (isHovered || isInspected) return;

        float elapsed = Time.time - spawnTime;

        if (elapsed <= holdDuration)
        {
            canvasGroup.alpha = 1f;
            return;
        }

        float fadeElapsed = elapsed - holdDuration;
        float t = fadeDuration > 0f ? fadeElapsed / fadeDuration : 1f;
        canvasGroup.alpha = Mathf.Clamp01(1f - t);

        if (t >= 1f)
        {
            owner?.ReleaseEntry(this);
        }
    }

    public void Setup(LootPickupDisplay owner, Sprite icon, string itemName, ERarity? rarity, string tooltipBody, float holdDuration, float fadeDuration, object item = null, Color? borderColor = null)
    {
        this.owner = owner;
        this.itemName = itemName;
        this.tooltipBody = tooltipBody;
        this.item = item;
        this.holdDuration = holdDuration;
        this.fadeDuration = fadeDuration;
        this.spawnTime = Time.time;
        this.isHovered = false;
        this.isInspected = false;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (nameText != null)
        {
            IGameConfigService cfg = null;
            Services.TryGet(out cfg);

            Color? overrideColor = item switch
            {
                KeyInstance when cfg != null => cfg.KeyItemColor,
                LoreItemInstance when cfg != null => cfg.LoreItemColor,
                _ => (Color?)null
            };

            nameText.text = item == null
                ? itemName
                : ItemTooltipTextBuilder.BuildLootLineText(itemName, rarity, overrideColor);
        }

        SetBorderColor(rarity, borderColor);

        canvasGroup.alpha = 1f;
        gameObject.SetActive(true);
    }

    public TooltipActions BuildActions()
    {
        return ItemActionFactory.ForLoot(item);
    }

    public string GetTooltipBody()
    {
        string fresh = ItemActionFactory.BuildTooltipBody(item);
        return string.IsNullOrEmpty(fresh) ? tooltipBody : fresh;
    }

    public void SetInspected(bool inspected)
    {
        if (isInspected == inspected) return;

        isInspected = inspected;

        if (inspected)
        {
            canvasGroup.alpha = 1f;
        }
        else
        {
            spawnTime = Time.time;
        }
    }

    private void SetBorderColor(ERarity? rarity, Color? overrideColor)
    {
        if (borderImage == null) return;

        if (overrideColor.HasValue)
        {
            borderImage.color = overrideColor.Value;
            return;
        }

        IGameConfigService cfg = null;
        Services.TryGet(out cfg);

        borderImage.color = item switch
        {
            KeyInstance when cfg != null => cfg.KeyItemColor,
            LoreItemInstance when cfg != null => cfg.LoreItemColor,
            _ when rarity.HasValue && cfg != null => cfg.GetRarityColor(rarity.Value),
            _ => noRarityBorderColor
        };
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        canvasGroup.alpha = 1f;

        if (Services.TryGet(out IItemTooltipService tooltip))
        {
            tooltip.ShowTooltipAnchored(
                itemName,
                GetTooltipBody(),
                rectTransform,
                owner != null ? owner.TooltipAnchor : null,
                owner != null ? owner.TooltipDock : null,
                BuildActions());

            if (owner != null) owner.SetHoveredEntry(this);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;

        if (Services.TryGet(out IItemTooltipService tooltip))
        {
            tooltip.HideTooltip();
        }

        if (owner != null) owner.ClearHoveredEntry(this);
    }

    private void OnDisable()
    {
        if (isHovered && Services.TryGet(out IItemTooltipService tooltip))
        {
            tooltip.HideTooltip();
            if (owner != null) owner.ClearHoveredEntry(this);
        }
        isHovered = false;
        isInspected = false;
    }
}