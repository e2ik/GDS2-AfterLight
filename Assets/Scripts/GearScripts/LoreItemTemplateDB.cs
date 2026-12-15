using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewLoreItemTemplateDB", menuName = "ScriptableObjects/LoreItemTemplateDB")]
public class LoreItemTemplateDB : TemplateDB<LoreItemDefinition>
{
    public List<LoreItemDefinition> loreItemTemplates;
    public override List<LoreItemDefinition> Templates => loreItemTemplates;
}