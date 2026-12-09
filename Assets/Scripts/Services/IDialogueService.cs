public interface IDialogueService
{
    bool IsAvailable { get; }
    bool IsDialogueActive { get; }
    NPCDialogue CurrentNPC { get; }
    void StartDialogue(DialogueData dialogue, Player player = null, NPCDialogue npc = null, bool startedByInteract = false);
}
