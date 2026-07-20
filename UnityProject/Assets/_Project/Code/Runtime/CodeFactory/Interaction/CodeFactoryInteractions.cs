using System;
using ObliteratusAI.Interactions;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    [DisallowMultipleComponent]
    public sealed class CodeFactoryModal : MonoBehaviour
    {
        private string title;
        private string message;
        private string[] actions;
        private Action<int> callback;

        public bool IsOpen => callback != null;

        public void Show(string modalTitle, string modalMessage, string[] modalActions, Action<int> onSelected)
        {
            title = modalTitle;
            message = modalMessage;
            actions = modalActions;
            callback = onSelected;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            if (callback == null)
            {
                return;
            }
            const float width = 480f;
            float height = 150f + actions.Length * 34f;
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.Box(panel, string.Empty);
            GUI.Label(new Rect(panel.x + 22f, panel.y + 18f, panel.width - 44f, 28f), title);
            GUI.Label(new Rect(panel.x + 22f, panel.y + 52f, panel.width - 44f, 48f), message);
            for (int i = 0; i < actions.Length; i++)
            {
                if (GUI.Button(new Rect(panel.x + 22f, panel.y + 108f + i * 34f, panel.width - 44f, 28f), actions[i]))
                {
                    Action<int> selected = callback;
                    callback = null;
                    selected(i);
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    break;
                }
            }
        }
    }

    [DisallowMultipleComponent]
    public sealed class CodeFactoryConfirmationGate : MonoBehaviour, IInteractable
    {
        private CodeFactoryEdgeController edge;
        private CodeFactoryModal modal;

        public string InteractionPrompt => edge != null && edge.Confirmed
            ? "Route confirmed"
            : "Confirm route destination";

        public void Configure(CodeFactoryEdgeController edgeController, CodeFactoryModal modalController)
        {
            edge = edgeController;
            modal = modalController;
        }

        public void Interact(GameObject interactor)
        {
            if (edge == null || edge.Confirmed || modal == null)
            {
                return;
            }
            modal.Show(
                "Confirm destination",
                "This route match has not been verified against rewrite configuration.",
                new[] { "Confirm", "Cancel" },
                selected =>
                {
                    if (selected == 0)
                    {
                        edge.SetConfirmed();
                    }
                });
        }
    }

    [DisallowMultipleComponent]
    public sealed class CodeFactoryClassifyInteractable : MonoBehaviour, IInteractable
    {
        private static readonly string[] Roles =
        {
            "logic", "config", "tooling", "test", "persistence", "presentation", "security", "unknown"
        };

        private CodeFactoryEntityController entity;
        private CodeFactoryThemeData theme;
        private CodeFactoryModal modal;

        public string InteractionPrompt => "Classify " + (entity != null ? entity.name : "file");

        public void Configure(
            CodeFactoryEntityController entityController,
            CodeFactoryThemeData themeData,
            CodeFactoryModal modalController)
        {
            entity = entityController;
            theme = themeData;
            modal = modalController;
        }

        public void Interact(GameObject interactor)
        {
            if (entity == null || modal == null)
            {
                return;
            }
            modal.Show(
                "Classify " + entity.name,
                "Choose the primary semantic role. This prototype keeps the answer in memory.",
                Roles,
                selected => ApplyRole(Roles[selected]));
        }

        private void ApplyRole(string role)
        {
            if (!theme.Roles.TryGetValue(role, out CodeFactoryVisualRule visual) ||
                !CodeFactoryWorldBuilder.TryParseColor(visual.Colour, out Color color))
            {
                color = Color.gray;
            }
            entity.ApplyClassification(role, color);
        }
    }
}
