using System;
using System.Collections.Generic;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    [DisallowMultipleComponent]
    public sealed class CodeFactoryEntityController : MonoBehaviour
    {
        private readonly List<Renderer> renderers = new List<Renderer>();
        private MaterialPropertyBlock propertyBlock;
        private Color baseColor;

        public string EntityId { get; private set; }
        public string SourcePath { get; private set; }
        public string Form { get; private set; }
        public string RoleKey { get; private set; }
        public bool IsPort { get; private set; }
        public bool AgentActive { get; private set; }
        public bool HasDiff { get; private set; }

        public void Configure(
            CodeFactoryLayoutNode layout,
            Color color,
            IEnumerable<Renderer> controlledRenderers)
        {
            EntityId = layout.Entity.Id;
            SourcePath = layout.Entity.Path;
            Form = layout.Render.Visual.Form;
            RoleKey = layout.Render.Key;
            IsPort = layout.IsPort;
            baseColor = color;
            renderers.Clear();
            renderers.AddRange(controlledRenderers);
            ApplyColor(baseColor);
        }

        public void ApplyClassification(string role, Color color)
        {
            RoleKey = role;
            baseColor = color;
            ApplyColor(color);
        }

        public void SetAgentState(bool active, bool hasDiff)
        {
            AgentActive = active;
            HasDiff = hasDiff;
            ApplyColor(active || hasDiff ? new Color(1f, 0.48f, 0.08f) : baseColor);
        }

        private void ApplyColor(Color color)
        {
            foreach (Renderer target in renderers)
            {
                if (target == null)
                {
                    continue;
                }
                Material material = target.sharedMaterial;
                if (material == null)
                {
                    continue;
                }

                propertyBlock ??= new MaterialPropertyBlock();
                target.GetPropertyBlock(propertyBlock);
                if (material.HasProperty("_BaseColor"))
                {
                    propertyBlock.SetColor("_BaseColor", color);
                }
                if (material.HasProperty("_Color"))
                {
                    propertyBlock.SetColor("_Color", color);
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    propertyBlock.SetColor("_EmissionColor", color * 0.2f);
                }
                target.SetPropertyBlock(propertyBlock);
            }
        }
    }

    [DisallowMultipleComponent]
    public sealed class CodeFactoryEdgeController : MonoBehaviour
    {
        private readonly List<Renderer> gateRenderers = new List<Renderer>();
        private readonly List<CodeFactoryPacketMover> packetMovers = new List<CodeFactoryPacketMover>();

        public string EdgeId { get; private set; }
        public string Outcome { get; private set; }
        public string Truth { get; private set; }
        public int CandidateCount { get; private set; }
        public bool Confirmed { get; private set; }

        public void Configure(CodeFactoryEdgeData edge, CodeFactoryTraversalDecision traversal, int candidateCount)
        {
            EdgeId = edge.Id;
            Outcome = traversal.Outcome;
            Truth = edge.Truth;
            CandidateCount = candidateCount;
        }

        public void AddGateRenderer(Renderer target)
        {
            gateRenderers.Add(target);
        }

        public void AddPacketMover(CodeFactoryPacketMover mover)
        {
            packetMovers.Add(mover);
        }

        public void SetConfirmed()
        {
            Confirmed = true;
            Outcome = "confirmed";
            Color cyan = new Color(0.05f, 0.85f, 1f);
            foreach (Renderer target in gateRenderers)
            {
                if (target != null)
                {
                    target.sharedMaterial.color = cyan;
                }
            }
            foreach (CodeFactoryPacketMover mover in packetMovers)
            {
                mover.Flowing = true;
            }
        }
    }

    public sealed class CodeFactoryPacketMover : MonoBehaviour
    {
        public Vector3 P0;
        public Vector3 P1;
        public Vector3 P2;
        public Vector3 P3;
        public float Speed = 0.14f;
        public float Phase;
        public bool Flowing = true;

        private void Update()
        {
            if (!Flowing)
            {
                return;
            }
            Phase = Mathf.Repeat(Phase + Time.deltaTime * Speed, 1f);
            transform.position = Bezier(P0, P1, P2, P3, Phase);
        }

        public static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }
    }
}
