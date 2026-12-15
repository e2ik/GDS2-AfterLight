using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "GearTemplateDB", menuName = "Scriptable Objects/GearTemplateDB")]
public class GearTemplateDB : TemplateDB<GearDefinition>
{
    public List<GearDefinition> gearTemplates = new List<GearDefinition>();
    public override List<GearDefinition> Templates => gearTemplates;
}
