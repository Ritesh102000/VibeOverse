using System;
using System.Collections.Generic;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    [DisallowMultipleComponent]
    public sealed class CodeFactoryPrefabVisual : MonoBehaviour
    {
        [SerializeField] private Renderer[] accentRenderers = Array.Empty<Renderer>();
        [SerializeField, Min(0.5f)] private float labelHeight = 3.2f;
        [SerializeField] private string visualFamily = "Composite";

        public IReadOnlyList<Renderer> AccentRenderers => accentRenderers;
        public float LabelHeight => labelHeight;
        public string VisualFamily => visualFamily;

        public void Configure(Renderer[] newAccentRenderers, float newLabelHeight, string newVisualFamily)
        {
            accentRenderers = newAccentRenderers ?? Array.Empty<Renderer>();
            labelHeight = Mathf.Max(0.5f, newLabelHeight);
            visualFamily = string.IsNullOrEmpty(newVisualFamily) ? "Composite" : newVisualFamily;
        }
    }
}
