using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SecondaryGemTemplateDB", menuName = "Scriptable Objects/SecondaryGemTemplateDB")]
public class SecondaryGemTemplateDB : TemplateDB<SecondaryGemBehaviourDefinition>
{
    public List<SecondaryGemBehaviourDefinition> secondaryGemTemplates = new List<SecondaryGemBehaviourDefinition>();
    public override List<SecondaryGemBehaviourDefinition> Templates => secondaryGemTemplates;
}
