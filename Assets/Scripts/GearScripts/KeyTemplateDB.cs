using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewKeyTemplateDB", menuName = "ScriptableObjects/KeyTemplateDB")]
public class KeyTemplateDB : TemplateDB<KeyDefinition>
{
    public List<KeyDefinition> keyTemplates;
    public override List<KeyDefinition> Templates => keyTemplates;
}