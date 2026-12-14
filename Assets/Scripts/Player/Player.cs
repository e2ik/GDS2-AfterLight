using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    private PlayerInput _input;
    public PlayerInput Input => _input ??= GetComponent<PlayerInput>();

    private InteractionManager _interactionManager;
    public InteractionManager InteractionManager => _interactionManager ??= GetComponent<InteractionManager>();

    private PlayerController _controller;
    public PlayerController Controller => _controller ??= GetComponent<PlayerController>();

    private PlayerStats _stats;
    public PlayerStats Stats => _stats ??= GetComponent<PlayerStats>();

    private PlayerInventoryManager _inventory;
    public PlayerInventoryManager Inventory => _inventory ??= GetComponent<PlayerInventoryManager>();

    private PlayerEquipmentManager _equipment;
    public PlayerEquipmentManager Equipment => _equipment ??= GetComponent<PlayerEquipmentManager>();

    private PlayerCombatController _combatController;
    public PlayerCombatController CombatController => _combatController ??= GetComponent<PlayerCombatController>();

    private PlayerHitResponse _hitResponse;
    public PlayerHitResponse HitResponse => _hitResponse ??= GetComponent<PlayerHitResponse>();

    private PlayerAnimation _animation;
    public PlayerAnimation Animation => _animation ??= GetComponent<PlayerAnimation>();

    private PlayerHeals _heals;
    public PlayerHeals Heals => _heals ??= GetComponent<PlayerHeals>();

    private void OnEnable()
    {
        if (Services.TryGet(out IPlayerService players)) players.Register(this);
    }

    private void OnDisable()
    {
        if (Services.TryGet(out IPlayerService players)) players.Unregister(this);
    }
}
