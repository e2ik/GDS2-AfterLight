using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponTemplateDB", menuName = "Inventory/WeaponTemplateDB")]
public class WeaponTemplateDB : TemplateDB<WeaponDefinition>
{
    public System.Collections.Generic.List<WeaponDefinition> weaponTemplates;
    public override List<WeaponDefinition> Templates => weaponTemplates;
}
