using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventoryDisplay : GameUI.UIWindow
{
    public enum InventoryFilter
    {
        All,
        GearAndWeapons,
        Primary,
        Secondary,
        Special
    }

    [System.Serializable]
    public class FilterButtonVisual
    {
        public InventoryFilter filter;
        public Graphic graphic;
        public TMP_Text label;
        public Graphic frame;
        [System.NonSerialized] public Color frameBaseColor;
        [System.NonSerialized] public bool frameCached;
    }

    [Header("UI Container")]
    [SerializeField] private Transform slotContainer;
    [SerializeField] private GameObject slotPrefab;

    [Header("Filter Buttons")]
    [SerializeField] private FilterButtonVisual[] filterButtons;
    [SerializeField] private Color activeFilterColor = Color.yellow;
    [SerializeField] private Color inactiveFilterColor = Color.white;
    [SerializeField] private Color activeFilterTextColor = Color.black;
    [SerializeField] private Color inactiveFilterTextColor = Color.white;
    [SerializeField] private string filterFrameChildName = "frame";
    [SerializeField] private Color activeFramePulseColor = Color.white;
    [SerializeField, Min(0.01f)] private float activeFramePulseSpeed = 1.5f;
    [SerializeField, Range(0f, 1f)] private float activeFramePulseMin = 0.2f;

    [Header("Linked Backgrounds")]
    [SerializeField] private UIWindowAnimator[] linkedBackgrounds;

    [Header("Controller")]
    [SerializeField] private InputActionReference prevFilterAction;
    [SerializeField] private InputActionReference nextFilterAction;

    [Header("Delete Worse Gear")]
    [SerializeField] private Button deleteWorseButton;
    [SerializeField] private TMP_Text deleteWorseLabel;
    [SerializeField] private InputActionReference deleteWorseAction;
    [SerializeField] private GameUI.ConfirmWindow deleteWorseConfirm;
    [SerializeField] private bool keepNewGear = true;
    [SerializeField] private Color deleteWorseDisabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private string deleteWorseText = "Delete Worse Gear ({0})";
    [SerializeField] private string deleteWorseEmptyText = "No Worse Gear";
    [SerializeField] private Color deleteWorseEmptyTextColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private string deleteWorseConfirmMessage = "Delete {0} worse gear? This cannot be undone.";
    [SerializeField] private Graphic deleteWorseFrame;
    [SerializeField] private Color deleteWorseSelectedColor = Color.red;
    [SerializeField] private Color deleteWorseSelectedButtonColor = new Color(1f, 0.6f, 0.6f, 1f);
    [SerializeField, Min(0.01f)] private float deleteWorsePulseSpeed = 1.5f;
    [SerializeField, Range(0f, 1f)] private float deleteWorsePulseMin = 0.2f;

    [Header("Equipped Items")]
    [SerializeField] private bool hideEquippedGear = true;
    [SerializeField] private bool hideEquippedWeapons = false;
    [SerializeField] private bool hideEquippedGems = true;
    [SerializeField] private bool hideEquippedSkills = true;

    [Header("Navigation")]
    [SerializeField] private bool wrapNavigation = true;
    [SerializeField] private bool linkEquipSlots = true;

    [Header("Scrolling")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField, Min(0f)] private float scrollPadding = 12f;
    [SerializeField, Min(0f)] private float scrollSpeed = 18f;

    [Header("Tooltip")]
    [SerializeField] private RectTransform tooltipDock;
    [SerializeField] private TooltipAnchorSettings tooltipAnchor = new TooltipAnchorSettings
    {
        targetPoint = new Vector2(0f, 1f),
        tooltipPivot = new Vector2(0f, 1f),
        offset = Vector2.zero
    };

    [Header("Empty State")]
    [SerializeField] private TextMeshProUGUI emptyStateText;

    [Header("Lore Panel")]
    [SerializeField] private LorePanel lorePanel;
    [SerializeField] private UIWindowAnimator statsAndGearAnimator;

    [Header("Character Highlight")]
    [SerializeField] private Image characterArmorImage;
    [SerializeField] private Image characterBootsImage;
    [SerializeField] private Image characterWeaponImage;
    [SerializeField] private EquipmentSlot armorEquipSlot;
    [SerializeField] private EquipmentSlot bootsEquipSlot;
    [SerializeField] private EquipmentSlot weaponEquipSlot;
    [SerializeField] private EquipmentSlot primaryEquipSlot;
    [SerializeField] private EquipmentSlot secondaryEquipSlot;
    [SerializeField] private Color characterHighlightColor = Color.yellow;
    [SerializeField, Min(0f)] private float characterHighlightSpeed = 15f;
    [SerializeField, Range(0f, 1f)] private float characterHighlightMinAlpha = 0.4f;
    [SerializeField, Min(0.01f)] private float characterHighlightPulseSpeed = 2f;
    [SerializeField] private bool tintCharacterByRarity = true;
    [SerializeField, Range(0f, 1f)] private float characterRarityTintStrength = 0.6f;
    [SerializeField, Range(0f, 2f)] private float characterRarityBrightness = 1f;
    [SerializeField] private bool useCustomCharacterRarityColors = false;
    [SerializeField] private Color characterCommonColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color characterRareColor = new Color(0.1f, 0.35f, 0.9f);
    [SerializeField] private Color characterEpicColor = new Color(0.5f, 0.1f, 0.8f);
    [SerializeField] private Color characterLegendaryColor = new Color(0.9f, 0.5f, 0.05f);

    public RectTransform TooltipDock => tooltipDock;
    public TooltipAnchorSettings TooltipAnchor => tooltipAnchor;
    public bool IsLorePanelOpen => openLoreSetID != null;

    private IInventoryService Inv => Services.Get<IInventoryService>();
    private IEquipmentService Eq => Services.Get<IEquipmentService>();
    private InventoryFilter currentFilter = InventoryFilter.All;
    private InventorySlotNavigator Navigator;
    private readonly Stack<InventorySlot> slotPool = new Stack<InventorySlot>();
    private string openLoreSetID;
    private float deleteWorseRefreshAt;
    private Color deleteWorseFrameBaseColor;
    private Graphic deleteWorseGraphic;
    private Color deleteWorseLabelBaseColor;
    private Color deleteWorseGraphicBaseColor;
    private const float DeleteWorseRefreshInterval = 0.25f;

    private bool scrollToTopOnRefresh;

    private readonly Dictionary<Image, Color> characterBaseColors = new Dictionary<Image, Color>();
    private readonly Dictionary<Image, float> characterHighlightWeights = new Dictionary<Image, float>();
    private readonly Dictionary<EquipmentSlot, float> equipSlotHighlightWeights = new Dictionary<EquipmentSlot, float>();
    private readonly List<EquipmentSlot> equipSlots = new List<EquipmentSlot>();
    private readonly List<Selectable> filterSelectables = new List<Selectable>();

    protected override void Awake()
    {
        base.Awake();

        if (linkedBackgrounds != null)
            foreach (UIWindowAnimator background in linkedBackgrounds)
                if (background != null) background.InstantHide();

        CacheCharacterBaseColor(characterArmorImage);
        CacheCharacterBaseColor(characterBootsImage);
        CacheCharacterBaseColor(characterWeaponImage);
        CacheEquipSlot(armorEquipSlot);
        CacheEquipSlot(bootsEquipSlot);
        CacheEquipSlot(weaponEquipSlot);
        CacheEquipSlot(primaryEquipSlot);
        CacheEquipSlot(secondaryEquipSlot);
        DisableFilterNavigation();
        SetupDeleteWorseButton();

        if (scrollRect == null && slotContainer != null)
        {
            scrollRect = slotContainer.GetComponentInParent<ScrollRect>(true);
        }

        Navigator = new InventorySlotNavigator(slotContainer, scrollRect, wrapNavigation, linkEquipSlots,
            scrollPadding, scrollSpeed, equipSlots);
        Navigator.DeleteWorseButton = deleteWorseButton;

        ApplyFilterVisuals();
    }

    private void Update()
    {
        if (!IsOpen) return;

        KeepSelectionOffFilters();
        Navigator.TrackSelection();
        Navigator.UpdateScroll();
        UpdateFilterFrames(false);
        UpdateCharacterHighlight(false);

        if (Time.unscaledTime >= deleteWorseRefreshAt)
        {
            deleteWorseRefreshAt = Time.unscaledTime + DeleteWorseRefreshInterval;
            UpdateDeleteWorseButton();
        }

        UpdateDeleteWorseFrame(false);
    }

    private void UpdateDeleteWorseFrame(bool reset)
    {
        if (deleteWorseButton == null) return;

        Color restColor = deleteWorseButton.interactable
            ? deleteWorseGraphicBaseColor
            : deleteWorseGraphicBaseColor * deleteWorseDisabledTint;

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        bool isSelected = !reset && selected == deleteWorseButton.gameObject;

        if (deleteWorseGraphic != null)
            deleteWorseGraphic.color = isSelected ? deleteWorseSelectedButtonColor : restColor;

        if (deleteWorseFrame == null) return;

        Color frameBase = deleteWorseGraphic != null ? restColor : deleteWorseFrameBaseColor;

        if (!isSelected)
        {
            deleteWorseFrame.color = frameBase;
            return;
        }

        float wave = (1f - Mathf.Cos(Time.unscaledTime * deleteWorsePulseSpeed * Mathf.PI * 2f)) * 0.5f;
        float pulse = Mathf.Lerp(deleteWorsePulseMin, 1f, wave);
        deleteWorseFrame.color = Color.Lerp(frameBase, deleteWorseSelectedColor, pulse);
    }

    private void CacheCharacterBaseColor(Image image)
    {
        if (image != null && !characterBaseColors.ContainsKey(image))
        {
            characterBaseColors.Add(image, image.color);
            characterHighlightWeights.Add(image, 0f);
        }
    }

    private void UpdateFilterFrames(bool reset)
    {
        if (filterButtons == null) return;

        float wave = (1f - Mathf.Cos(Time.unscaledTime * activeFramePulseSpeed * Mathf.PI * 2f)) * 0.5f;
        float pulse = Mathf.Lerp(activeFramePulseMin, 1f, wave);

        foreach (FilterButtonVisual entry in filterButtons)
        {
            if (entry == null) continue;

            if (entry.frame == null && entry.graphic != null && !string.IsNullOrEmpty(filterFrameChildName))
            {
                Transform child = entry.graphic.transform.Find(filterFrameChildName);
                if (child != null) entry.frame = child.GetComponent<Graphic>();
            }

            if (entry.frame == null) continue;

            if (!entry.frameCached)
            {
                entry.frameBaseColor = entry.frame.color;
                entry.frameCached = true;
            }

            Color baseColor = entry.frameBaseColor;
            if (reset || entry.filter != currentFilter)
            {
                entry.frame.color = baseColor;
                continue;
            }

            entry.frame.color = Color.Lerp(baseColor, activeFramePulseColor, pulse);
        }
    }

    private void DisableFilterNavigation()
    {
        if (filterButtons == null) return;

        foreach (FilterButtonVisual entry in filterButtons)
        {
            if (entry == null || entry.graphic == null) continue;

            Selectable selectable = entry.graphic.GetComponentInParent<Selectable>();
            if (selectable == null || filterSelectables.Contains(selectable)) continue;

            Navigation nav = selectable.navigation;
            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
            filterSelectables.Add(selectable);
        }
    }

    private void KeepSelectionOffFilters()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return;

        foreach (Selectable selectable in filterSelectables)
        {
            if (selectable == null || selected != selectable.gameObject) continue;

            if (!Navigator.RestoreSelectedSlot(Navigator.RememberedSlotIndex))
                EventSystem.current.SetSelectedGameObject(null);
            return;
        }
    }

    private void CacheEquipSlot(EquipmentSlot slot)
    {
        if (slot != null && !equipSlotHighlightWeights.ContainsKey(slot))
        {
            equipSlotHighlightWeights.Add(slot, 0f);
            equipSlots.Add(slot);
        }
    }

    private object GetSelectedInventoryItem()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return null;

        InventorySlot slot = selected.GetComponentInParent<InventorySlot>();
        if (slot != null) return slot.CurrentItem;

        EquipmentSlot equipSlot = selected.GetComponentInParent<EquipmentSlot>();
        return equipSlot != null ? equipSlot.CurrentItem : null;
    }

    private EquipmentSlot GetHighlightedEquipSlot(object item)
    {
        switch (item)
        {
            case WeaponInstance _:
                return weaponEquipSlot;

            case PrimaryGemInstance _:
                return primaryEquipSlot;

            case SecondaryGemInstance _:
                return secondaryEquipSlot;

            case GearInstance gear:
            {
                GearDefinition def = GameDatabase.GetGearTemplateFromID(gear.InstTemplateID);
                if (def == null) return null;
                return def.Slot == EGearSlot.Armor ? armorEquipSlot : def.Slot == EGearSlot.Boots ? bootsEquipSlot : null;
            }

            default:
                return null;
        }
    }

    private Image GetHighlightedCharacterPart(object item)
    {
        switch (item)
        {
            case WeaponInstance _:
                return characterWeaponImage;

            case GearInstance gear:
            {
                GearDefinition def = GameDatabase.GetGearTemplateFromID(gear.InstTemplateID);
                if (def == null) return null;
                return def.Slot == EGearSlot.Armor ? characterArmorImage : def.Slot == EGearSlot.Boots ? characterBootsImage : null;
            }

            default:
                return null;
        }
    }

    private ERarity? GetCharacterPartRarity(Image part)
    {
        if (Eq == null || part == null) return null;

        if (part == characterWeaponImage)
            return Eq.EquippedWeapon != null ? Eq.EquippedWeapon.Rarity : (ERarity?)null;

        if (part == characterArmorImage)
        {
            GearInstance gear = Eq.GetEquippedGear(EGearSlot.Armor);
            return gear != null ? gear.Rarity : (ERarity?)null;
        }

        if (part == characterBootsImage)
        {
            GearInstance gear = Eq.GetEquippedGear(EGearSlot.Boots);
            return gear != null ? gear.Rarity : (ERarity?)null;
        }

        return null;
    }

    private Color GetCharacterRarityColor(ERarity rarity)
    {
        if (!useCustomCharacterRarityColors)
            return Services.TryGet(out IGameConfigService cfg) ? cfg.GetRarityColor(rarity) : Color.white;

        switch (rarity)
        {
            case ERarity.Rare: return characterRareColor;
            case ERarity.Epic: return characterEpicColor;
            case ERarity.Legendary: return characterLegendaryColor;
            default: return characterCommonColor;
        }
    }

    private Color GetCharacterRestColor(Image part, Color baseColor)
    {
        if (!tintCharacterByRarity) return baseColor;
        if (!useCustomCharacterRarityColors && !Services.TryGet<IGameConfigService>(out _)) return baseColor;

        ERarity? rarity = GetCharacterPartRarity(part);
        if (!rarity.HasValue) return baseColor;

        Color rarityColor = GetCharacterRarityColor(rarity.Value);
        rarityColor.r *= characterRarityBrightness;
        rarityColor.g *= characterRarityBrightness;
        rarityColor.b *= characterRarityBrightness;

        Color tinted = Color.Lerp(baseColor, rarityColor, characterRarityTintStrength);
        tinted.a = baseColor.a;
        return tinted;
    }

    private void UpdateCharacterHighlight(bool snap)
    {
        object selectedItem = snap ? null : GetSelectedInventoryItem();
        Image highlighted = GetHighlightedCharacterPart(selectedItem);
        EquipmentSlot highlightedSlot = GetHighlightedEquipSlot(selectedItem);
        float t = snap || characterHighlightSpeed <= 0f ? 1f : 1f - Mathf.Exp(-characterHighlightSpeed * Time.unscaledDeltaTime);
        float pulse = (1f - Mathf.Cos(Time.unscaledTime * characterHighlightPulseSpeed * Mathf.PI * 2f)) * 0.5f;

        Color pulsedHighlight = characterHighlightColor;
        pulsedHighlight.a *= Mathf.Lerp(characterHighlightMinAlpha, 1f, pulse);

        foreach (EquipmentSlot slot in equipSlots)
        {
            if (slot == null) continue;

            float slotWeight = Mathf.Lerp(equipSlotHighlightWeights[slot], slot == highlightedSlot ? 1f : 0f, t);
            equipSlotHighlightWeights[slot] = slotWeight;
            slot.ApplyHighlight(pulsedHighlight, slotWeight);
        }

        foreach (KeyValuePair<Image, Color> entry in characterBaseColors)
        {
            Image part = entry.Key;
            if (part == null) continue;

            float weight = Mathf.Lerp(characterHighlightWeights[part], part == highlighted ? 1f : 0f, t);
            characterHighlightWeights[part] = weight;

            Color rest = GetCharacterRestColor(part, entry.Value);
            part.color = Color.Lerp(rest, pulsedHighlight, weight);
        }
    }

    private void OnDestroy()
    {
        UnsubscribeFilterActions();
        UnsubscribeDeleteWorseAction();

        if (deleteWorseButton != null)
            deleteWorseButton.onClick.RemoveListener(OnDeleteWorseGearPressed);

        if (Services.TryGet(out IInventoryService inv)) inv.OnInventoryChanged -= RefreshUI;
        if (Services.TryGet(out IEquipmentService eq)) eq.OnEquipmentChanged -= RefreshUI;
    }

    public void ShowAll() => SetFilter(InventoryFilter.All);
    public void ShowGearAndWeapons() => SetFilter(InventoryFilter.GearAndWeapons);
    public void ShowPrimary() => SetFilter(InventoryFilter.Primary);
    public void ShowSecondary() => SetFilter(InventoryFilter.Secondary);
    public void ShowSpecial() => SetFilter(InventoryFilter.Special);

    public void SetFilter(InventoryFilter filter)
    {
        currentFilter = filter;
        ApplyFilterVisuals();
        scrollToTopOnRefresh = true;
        RefreshUI();
    }

    private void ApplyFilterVisuals()
    {
        if (filterButtons == null) return;

        foreach (FilterButtonVisual entry in filterButtons)
        {
            if (entry == null || entry.graphic == null) continue;

            bool active = entry.filter == currentFilter;
            entry.graphic.color = active ? activeFilterColor : inactiveFilterColor;

            if (entry.label == null) entry.label = entry.graphic.GetComponentInChildren<TMP_Text>(true);
            if (entry.label != null && entry.label != entry.graphic)
                entry.label.color = active ? activeFilterTextColor : inactiveFilterTextColor;
        }
    }

    private void BindManagers()
    {
        if (Services.TryGet(out IInventoryService inv))
        {
            inv.OnInventoryChanged -= RefreshUI;
            inv.OnInventoryChanged += RefreshUI;
        }

        if (Services.TryGet(out IEquipmentService eq))
        {
            eq.OnEquipmentChanged -= RefreshUI;
            eq.OnEquipmentChanged += RefreshUI;
        }
    }


    protected override void OnWindowOpened()
    {
        if (linkedBackgrounds != null)
            foreach (UIWindowAnimator background in linkedBackgrounds)
                if (background != null) background.Show();

        if (prevFilterAction != null)
        {
            prevFilterAction.action.Enable();
            prevFilterAction.action.performed += HandlePrevFilter;
        }

        if (nextFilterAction != null)
        {
            nextFilterAction.action.Enable();
            nextFilterAction.action.performed += HandleNextFilter;
        }

        if (deleteWorseAction != null)
        {
            deleteWorseAction.action.Enable();
            deleteWorseAction.action.performed += HandleDeleteWorseAction;
        }

        BindManagers();
        ApplyFilterVisuals();
        RefreshUI();
        ServiceRebind.Start(this, () => Inv, () => IsOpen, _ => { BindManagers(); RefreshUI(); });

        Navigator.ScrollToTop();
    }

    protected override void OnWindowClosed()
    {
        if (linkedBackgrounds != null)
            foreach (UIWindowAnimator background in linkedBackgrounds)
                if (background != null) background.Hide();

        UnsubscribeFilterActions();
        UnsubscribeDeleteWorseAction();
        UpdateDeleteWorseFrame(true);
        currentFilter = InventoryFilter.All;
        UpdateFilterFrames(true);
        Navigator.Reset();

        CloseLorePanel();
        UpdateCharacterHighlight(true);

        EventSystem.current?.SetSelectedGameObject(null);

        if (Services.TryGet(out IItemTooltipService tooltip))
        {
            tooltip.HideTooltip();
        }
    }

    public void OnLoreSlotClicked(LoreSetDisplayInfo loreSet)
    {
        if (lorePanel == null) return;

        if (openLoreSetID == loreSet.SetID)
        {
            CloseLorePanel();
            return;
        }

        if (Services.TryGet(out IItemTooltipService tooltip)) tooltip.HideTooltip();

        openLoreSetID = loreSet.SetID;
        // if (statsAndGearAnimator != null) statsAndGearAnimator.Hide();
        lorePanel.Show(loreSet);
    }

    public void OnLoreItemClicked(LoreItemInstance loreItem)
    {
        if (loreItem == null) return;

        LoreItemDefinition def = GameDatabase.GetLoreItemTemplateFromID(loreItem.InstItemID);
        string setID = def != null ? def.EffectiveSetID : loreItem.InstItemID;

        LoreSetDisplayInfo wrapper = new LoreSetDisplayInfo
        {
            SetID = setID,
            TotalPieces = 1,
            RepresentativeInstance = loreItem
        };
        wrapper.OwnedInstances.Add(loreItem);

        OnLoreSlotClicked(wrapper);
    }

    public void OnSlotFocused(object item)
    {
        if (!IsLorePanelOpen) return;

        string focusedLoreID = GetLoreSetID(item);

        if (focusedLoreID != openLoreSetID)
            CloseLorePanel();
    }

    private string GetLoreSetID(object item)
    {
        if (item is LoreSetDisplayInfo loreSet)
            return loreSet.SetID;

        if (item is LoreItemInstance loreItem)
        {
            LoreItemDefinition def = GameDatabase.GetLoreItemTemplateFromID(loreItem.InstItemID);
            return def != null ? def.EffectiveSetID : loreItem.InstItemID;
        }

        return null;
    }

    public void CloseLorePanel()
    {
        if (openLoreSetID == null) return;

        openLoreSetID = null;
        if (lorePanel != null) lorePanel.Hide();
        // if (statsAndGearAnimator != null) statsAndGearAnimator.Show();
    }

    protected override Selectable GetInitialSelectable()
    {
        if (slotContainer != null && slotContainer.childCount > 0)
        {
            // Skip slots carrying a new-item badge so the initial focus doesn't clear it.
            for (int i = 0; i < slotContainer.childCount; i++)
            {
                Transform child = slotContainer.GetChild(i);
                InventorySlot slot = child.GetComponent<InventorySlot>();
                if (slot != null && slot.ItemIsNew) continue;

                Selectable selectable = child.GetComponentInChildren<Selectable>();
                if (selectable != null) { return selectable; }
            }
        }

        return base.GetInitialSelectable();
    }

    private void UnsubscribeFilterActions()
    {
        if (prevFilterAction != null)
        {
            prevFilterAction.action.performed -= HandlePrevFilter;
            prevFilterAction.action.Disable();
        }

        if (nextFilterAction != null)
        {
            nextFilterAction.action.performed -= HandleNextFilter;
            nextFilterAction.action.Disable();
        }
    }

    private void UnsubscribeDeleteWorseAction()
    {
        if (deleteWorseAction != null)
            deleteWorseAction.action.performed -= HandleDeleteWorseAction;
    }

    private void SetupDeleteWorseButton()
    {
        if (deleteWorseButton == null) return;

        if (deleteWorseLabel == null) deleteWorseLabel = deleteWorseButton.GetComponentInChildren<TMP_Text>(true);
        if (deleteWorseLabel != null) deleteWorseLabelBaseColor = deleteWorseLabel.color;

        if (deleteWorseFrame == null && !string.IsNullOrEmpty(filterFrameChildName))
        {
            Transform child = deleteWorseButton.transform.Find(filterFrameChildName);
            if (child != null) deleteWorseFrame = child.GetComponent<Graphic>();
        }

        if (deleteWorseFrame != null) deleteWorseFrameBaseColor = deleteWorseFrame.color;

        deleteWorseGraphic = deleteWorseButton.GetComponent<Graphic>();
        if (deleteWorseGraphic != null) deleteWorseGraphicBaseColor = deleteWorseGraphic.color;

        deleteWorseButton.onClick.RemoveListener(OnDeleteWorseGearPressed);
        deleteWorseButton.onClick.AddListener(OnDeleteWorseGearPressed);
    }

    private void HandleDeleteWorseAction(InputAction.CallbackContext context) => OnDeleteWorseGearPressed();

    private void OnDeleteWorseGearPressed()
    {
        if (!IsOpen || Inv == null || Eq == null) return;
        if (Services.TryGet(out IUIService ui) && !ui.IsTopmost(this)) return;

        List<object> worse = ItemActionFactory.GetWorseItems(Inv, Eq, keepNewGear);
        if (worse.Count == 0)
        {
            UpdateDeleteWorseButton(0);
            return;
        }

        if (deleteWorseConfirm != null)
            deleteWorseConfirm.Show(string.Format(deleteWorseConfirmMessage, worse.Count), ConfirmDeleteWorseGear);
        else
            ConfirmDeleteWorseGear();
    }

    private void ConfirmDeleteWorseGear()
    {
        if (Inv == null || Eq == null) return;

        List<object> worse = ItemActionFactory.GetWorseItems(Inv, Eq, keepNewGear);
        if (worse.Count == 0) return;

        Inv.OnInventoryChanged -= RefreshUI;

        foreach (object item in worse)
            Inv.RemoveItem(item);

        Inv.OnInventoryChanged += RefreshUI;

        RefreshUI();
    }

    private void UpdateDeleteWorseButton()
    {
        if (deleteWorseButton == null && deleteWorseLabel == null) return;

        int count = Inv != null && Eq != null
            ? ItemActionFactory.GetWorseItems(Inv, Eq, keepNewGear).Count
            : 0;

        UpdateDeleteWorseButton(count);
    }

    private void UpdateDeleteWorseButton(int count)
    {
        bool interactable = count > 0;

        if (deleteWorseButton != null && deleteWorseButton.interactable != interactable)
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool wasSelected = selected == deleteWorseButton.gameObject;

            deleteWorseButton.interactable = interactable;
            if (slotContainer != null) Navigator.Build();

            if (!interactable && wasSelected && !Navigator.RestoreSelectedSlot(Navigator.RememberedSlotIndex))
                Reselect();
        }

        if (deleteWorseLabel == null) return;

        deleteWorseLabel.color = count == 0 ? deleteWorseEmptyTextColor : deleteWorseLabelBaseColor;
        deleteWorseLabel.text = count == 0 ? deleteWorseEmptyText : string.Format(deleteWorseText, count);
    }

    private void HandlePrevFilter(InputAction.CallbackContext context) => CycleFilter(-1);
    private void HandleNextFilter(InputAction.CallbackContext context) => CycleFilter(1);

    private void CycleFilter(int step)
    {
        if (!Services.TryGet(out IUIService ui) || !ui.IsTopmost(this)) { return; }

        int count = System.Enum.GetValues(typeof(InventoryFilter)).Length;
        int next = ((int)currentFilter + step + count) % count;

        SetFilter((InventoryFilter)next);

        if (Navigator.GetSelectedSlotIndex() < 0 && !Navigator.RestoreSelectedSlot(Navigator.RememberedSlotIndex))
        {
            Reselect();
        }
    }

    private string GetEmptyStateMessage()
    {
        return currentFilter switch
        {
            InventoryFilter.GearAndWeapons => "No Weapons or Gear found yet.",
            InventoryFilter.Primary => "No Skills found yet.",
            InventoryFilter.Secondary => "No Mods found yet.",
            InventoryFilter.Special => "No Keys or Lore Fragments found yet.",
            _ => "No items found yet."
        };
    }

    private void UpdateEmptyState(bool isEmpty)
    {
        if (emptyStateText == null) return;

        emptyStateText.gameObject.SetActive(isEmpty);
        if (isEmpty) emptyStateText.text = GetEmptyStateMessage();
    }

    public void RefreshUI()
    {
        if (slotContainer == null || slotPrefab == null || Inv == null || Inv.CurrentInventory == null)
            return;

        Navigator.TrackSelection();
        bool hadSlotSelected = Navigator.GetSelectedSlotIndex() >= 0;

        PlayerInventorySO activeInventory = Inv.CurrentInventory;

        for (int i = slotContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = slotContainer.GetChild(i);
            if (child.TryGetComponent(out InventorySlot pooled))
            {
                pooled.gameObject.SetActive(false);
                slotPool.Push(pooled);
            }
            else
            {
                child.SetParent(null);
                Destroy(child.gameObject);
            }
        }

        List<InventoryItemSorter.DisplayItem> displayItems = new List<InventoryItemSorter.DisplayItem>();

        bool showGearAndWeapons = currentFilter is InventoryFilter.All or InventoryFilter.GearAndWeapons;
        bool showPrimary = currentFilter is InventoryFilter.All or InventoryFilter.Primary;
        bool showSecondary = currentFilter is InventoryFilter.All or InventoryFilter.Secondary;
        bool showSpecial = currentFilter is InventoryFilter.All or InventoryFilter.Special;

        InventoryItemSorter.HideEquippedFlags hideFlags = new InventoryItemSorter.HideEquippedFlags
        {
            Gear = hideEquippedGear,
            Weapons = hideEquippedWeapons,
            Gems = hideEquippedGems,
            Skills = hideEquippedSkills
        };

        InventoryItemSorter.Collect(Eq, activeInventory.SecondaryGems, g => g.PickupOrder, showSecondary, hideFlags, displayItems);
        InventoryItemSorter.Collect(Eq, activeInventory.GearInstances, g => g.PickupOrder, showGearAndWeapons, hideFlags, displayItems);
        InventoryItemSorter.Collect(Eq, activeInventory.PrimaryGems, g => g.PickupOrder, showPrimary, hideFlags, displayItems);
        InventoryItemSorter.Collect(Eq, activeInventory.Weapons, w => w.PickupOrder, showGearAndWeapons, hideFlags, displayItems);
        InventoryItemSorter.Collect(Eq, activeInventory.KeyInstances, k => k.PickupOrder, showSpecial, hideFlags, displayItems);
        InventoryItemSorter.CollectLore(activeInventory.LoreItemInstances, showSpecial, displayItems);

        InventoryItemSorter.Sort(displayItems);

        UpdateEmptyState(displayItems.Count == 0);

        foreach (InventoryItemSorter.DisplayItem entry in displayItems)
        {
            InventorySlot slotScript;
            if (slotPool.Count > 0)
            {
                slotScript = slotPool.Pop();
                slotScript.transform.SetAsLastSibling();
            }
            else
            {
                GameObject newSlot = Instantiate(slotPrefab, slotContainer);
                newSlot.TryGetComponent(out slotScript);
            }

            if (slotScript != null)
            {
                slotScript.gameObject.SetActive(true);
                slotScript.SetupSlot(entry.Item);
            }
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(slotContainer as RectTransform);

        Navigator.Build();
        UpdateDeleteWorseButton();

        if (scrollToTopOnRefresh)
        {
            scrollToTopOnRefresh = false;
            Navigator.ScrollToTop();
        }

        if (hadSlotSelected) { Navigator.RestoreSelectedSlot(Navigator.RememberedSlotIndex); }
    }
}