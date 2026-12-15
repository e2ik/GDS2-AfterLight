using System;
using System.Collections.Generic;
using FMODUnity;

[Serializable]
public class GearInstance : IGearInstance
{
    string IGearInstance.InstanceGUID => InstanceGUID;
    public string InstanceGUID;
    public string InstTemplateID;
    public ERarity Rarity;

    public float InstBonusAttack;
    public float InstBonusDefense;
    public float InstBonusHumanity;
    public float InstBonusCrit;

    public List<ERarity> LineRarities = new List<ERarity>();

    public int PickupOrder;
    public bool IsNew = true;

    public EventReference pickupSound;
}