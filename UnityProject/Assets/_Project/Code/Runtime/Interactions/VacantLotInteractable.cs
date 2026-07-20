using ObliteratusAI.UI;
using UnityEngine;

namespace ObliteratusAI.Interactions
{
    /// <summary>
    /// Terminal for the reserved city block: approaching shows the
    /// interaction prompt, and interacting opens the workspace screen —
    /// the code-editor shell that the project linking and file editing
    /// flows will fill in.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VacantLotInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionPrompt = "Access plot terminal";

        public string InteractionPrompt => interactionPrompt;

        public void Interact(GameObject interactor)
        {
            // Get-or-add keeps scenes generated before the screen existed
            // working without a rebuild.
            ProjectWorkspaceScreen screen = GetComponent<ProjectWorkspaceScreen>();
            if (screen == null)
            {
                screen = gameObject.AddComponent<ProjectWorkspaceScreen>();
            }
            screen.Open(interactor);
        }
    }
}
