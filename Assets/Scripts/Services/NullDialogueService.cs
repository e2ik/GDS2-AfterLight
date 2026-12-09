public sealed class NullDialogueService : IDialogueService
{
    public static readonly NullDialogueService Instance = new NullDialogueService();

    private NullDialogueService() { }

    public bool IsAvailable => false;
    public bool IsDialogueActive => false;
    public NPCDialogue CurrentNPC => null;
    public void StartDialogue(DialogueData dialogue, Player player = null, NPCDialogue npc = null, bool startedByInteract = false) { }
}
