using System;
using System.Collections.Generic;

public interface IEquipmentService
{
    // Escape hatch for event-driven UI that needs the concrete manager.
    PlayerEquipmentManager Equipment { get; }

    List<EquippedGearSaveData> GetEquippedGearSaveData();
    SecondaryGemInstance SecondaryGem { get; }
    WeaponInstance EquippedWeapon { get; }
    string GetEquippedPrimaryGemID();
}