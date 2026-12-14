using System;

public sealed class EquipmentService : IEquipmentService
{
    private readonly PlayerEquipmentManager _equipment;
    public EquipmentService(PlayerEquipmentManager equipment) { _equipment = equipment; }
    public PlayerEquipmentManager Equipment => _equipment;
}