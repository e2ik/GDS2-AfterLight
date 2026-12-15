[System.Serializable]
public class PrimaryGemInstance : IGearInstance
{
    string IGearInstance.InstanceGUID => InstanceGUID;
    public string InstTemplateID;
    public string InstanceGUID;
    public int PickupOrder;
    public bool IsNew = true;
}