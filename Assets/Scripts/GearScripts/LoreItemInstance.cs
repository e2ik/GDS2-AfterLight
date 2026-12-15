using System;
using FMODUnity;

[Serializable]
public class LoreItemInstance : IGearInstance
{
    string IGearInstance.InstanceGUID => InstanceGUID;
    public string InstanceGUID;
    public string InstItemID;

    public int PickupOrder;
    public bool IsNew = true;

    public EventReference pickupSound;
}