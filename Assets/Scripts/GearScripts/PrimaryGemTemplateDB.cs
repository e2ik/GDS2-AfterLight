using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "PrimaryGemTemplateDB", menuName = "Inventory/PrimaryGemTemplateDB")]
public class PrimaryGemTemplateDB : TemplateDB<PrimaryGemBehaviourDefinition>
{
    public List<PrimaryGemBehaviourDefinition> primaryGemTemplates;
    public override List<PrimaryGemBehaviourDefinition> Templates => primaryGemTemplates;
}