using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueTestTrigger : MonoBehaviour
{
    [SerializeField] private DialogueData testDialogue;
    [SerializeField] private Player player;

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.tKey.wasPressedThisFrame)
        {
            if (!Services.Get<IDialogueService>().IsAvailable)
            {
                Debug.LogWarning("[DialogueTestTrigger] DialogueManager not found.");
                return;
            }

            Services.Get<IDialogueService>().StartDialogue(testDialogue, player);
        }
    }
}