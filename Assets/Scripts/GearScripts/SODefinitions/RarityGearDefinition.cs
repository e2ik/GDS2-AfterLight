using UnityEngine;

// Shared rarity-roll skeleton for gear definitions that produce rolled instances.
public abstract class RarityGearDefinition<TInstance> : InventoryItemBase where TInstance : class
{
    public TInstance CreateInstance(ERarity rarity) => RollTyped(RarityLineRoller.Fixed(rarity));

    public override object Roll(RarityLineRoller roller) => RollTyped(roller);

    private TInstance RollTyped(RarityLineRoller roller)
    {
        TInstance instance = CreateInstance(roller);
        ApplyRarity(instance, roller);
        return instance;
    }

    protected abstract TInstance CreateInstance(RarityLineRoller roller);
    protected abstract void ApplyRarity(TInstance instance, RarityLineRoller roller);
}