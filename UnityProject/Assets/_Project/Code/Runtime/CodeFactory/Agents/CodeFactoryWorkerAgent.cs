using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Workspace;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    /// <summary>
    /// Visible courier for a real workspace agent job. It waits at the
    /// repository terminal, travels to the active project while an agent is
    /// working, then visits changed-file buildings when the player closes
    /// the workspace. This is presentation only; the terminal remains the
    /// sole owner of process execution and confirmation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CodeFactoryWorkerAgent : MonoBehaviour
    {
        private const float MoveSpeed = 4.2f;
        private readonly Queue<Vector3> route = new Queue<Vector3>();
        private string repositoryRoot;
        private string activeUnitId;
        private IReadOnlyDictionary<string, CodeFactoryEntityController> entities;
        private CodeFactoryAgentActivityController activity;
        private WorkspaceAgentActivity.RunEvent pendingResult;
        private Transform visual;
        private TextMesh statusLabel;
        private Renderer[] accentRenderers = Array.Empty<Renderer>();
        private Material workerMaterial;
        private Vector3 home;
        private float hideAt;
        private bool running;

        public void Configure(
            string rootPath,
            string unitId,
            IReadOnlyDictionary<string, CodeFactoryEntityController> entityControllers,
            CodeFactoryAgentActivityController activityController)
        {
            repositoryRoot = string.IsNullOrEmpty(rootPath) ? null : Path.GetFullPath(rootPath);
            activeUnitId = unitId;
            entities = entityControllers;
            activity = activityController;
            // Park beside the terminal, not behind it, so the courier reads
            // clearly in the first capture frame.
            home = transform.TransformPoint(new Vector3(-2.8f, 0.75f, -10.6f));
            EnsureVisual();
            visual.position = home;
            visual.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            WorkspaceAgentActivity.AgentStarted += HandleStarted;
            WorkspaceAgentActivity.AgentFinished += HandleFinished;
            WorkspaceAgentActivity.WorkspaceClosed += HandleWorkspaceClosed;
        }

        private void OnDisable()
        {
            WorkspaceAgentActivity.AgentStarted -= HandleStarted;
            WorkspaceAgentActivity.AgentFinished -= HandleFinished;
            WorkspaceAgentActivity.WorkspaceClosed -= HandleWorkspaceClosed;
        }

        private void Update()
        {
            if (visual == null || !visual.gameObject.activeSelf)
            {
                return;
            }
            if (route.Count > 0)
            {
                Vector3 destination = route.Peek();
                Vector3 direction = destination - visual.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                {
                    visual.rotation = Quaternion.Slerp(
                        visual.rotation,
                        Quaternion.LookRotation(direction.normalized, Vector3.up),
                        Time.unscaledDeltaTime * 8f);
                }
                visual.position = Vector3.MoveTowards(
                    visual.position,
                    destination,
                    MoveSpeed * Time.unscaledDeltaTime);
                if (Vector3.Distance(visual.position, destination) < 0.08f)
                {
                    route.Dequeue();
                    if (route.Count == 0 && !running)
                    {
                        SetStatus(pendingResult != null && pendingResult.Success ? "DIFF READY" : "JOB FAILED");
                        ApplyColor(pendingResult != null && pendingResult.Success
                            ? new Color(0.2f, 1f, 0.55f)
                            : new Color(1f, 0.2f, 0.18f));
                        hideAt = Time.unscaledTime + 4f;
                    }
                }
            }
            else if (hideAt > 0f && Time.unscaledTime >= hideAt)
            {
                visual.gameObject.SetActive(false);
                hideAt = 0f;
            }
        }

        private void HandleStarted(WorkspaceAgentActivity.RunEvent run)
        {
            if (!MatchesRoot(run.RootPath))
            {
                return;
            }
            pendingResult = null;
            running = true;
            route.Clear();
            visual.gameObject.SetActive(true);
            visual.position = home;
            SetStatus(string.IsNullOrEmpty(run.AgentName) ? "AGENT WORKING" : run.AgentName.ToUpperInvariant());
            ApplyColor(new Color(1f, 0.48f, 0.08f));
            EnqueueEntity(activeUnitId);
        }

        private void HandleFinished(WorkspaceAgentActivity.RunEvent run)
        {
            if (!MatchesRoot(run.RootPath))
            {
                return;
            }
            running = false;
            pendingResult = run;
            SetStatus(run.Changes.Count + " FILE DIFF");
        }

        private void HandleWorkspaceClosed(string rootPath)
        {
            if (!MatchesRoot(rootPath))
            {
                return;
            }
            visual.gameObject.SetActive(true);
            route.Clear();
            if (running)
            {
                SetStatus("AGENT WORKING");
                EnqueueEntity(activeUnitId);
                return;
            }
            if (pendingResult == null)
            {
                visual.gameObject.SetActive(false);
                return;
            }

            SetStatus(pendingResult.Changes.Count + " FILE DIFF");
            EnqueueEntity(activeUnitId);
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (WorkspaceGit.ChangeEntry change in pendingResult.Changes)
            {
                CodeFactoryEntityController target = activity?.FindControllerForPath(change.Relative);
                if (target != null && visited.Add(target.EntityId))
                {
                    route.Enqueue(target.transform.position + Vector3.up * 1.3f);
                }
            }
            route.Enqueue(home);
        }

        private void EnqueueEntity(string entityId)
        {
            if (entities != null && !string.IsNullOrEmpty(entityId) &&
                entities.TryGetValue(entityId, out CodeFactoryEntityController target))
            {
                route.Enqueue(target.transform.position + Vector3.up * 1.3f);
            }
        }

        private bool MatchesRoot(string rootPath)
        {
            return !string.IsNullOrEmpty(repositoryRoot) && !string.IsNullOrEmpty(rootPath) &&
                   string.Equals(
                       repositoryRoot.TrimEnd(Path.DirectorySeparatorChar),
                       Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar),
                       StringComparison.Ordinal);
        }

        private void EnsureVisual()
        {
            if (visual != null)
            {
                return;
            }
            GameObject root = new GameObject("RepositoryWorkerAgent");
            root.transform.SetParent(transform, false);
            visual = root.transform;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "WorkerBody";
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.55f, 0.42f);
            RemoveCollider(body);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "WorkerCore";
            core.transform.SetParent(visual, false);
            core.transform.localPosition = new Vector3(0f, 0.72f, -0.38f);
            core.transform.localScale = Vector3.one * 0.24f;
            RemoveCollider(core);
            accentRenderers = new[] { body.GetComponent<Renderer>(), core.GetComponent<Renderer>() };
            workerMaterial = CodeFactoryPrimitiveFactory.CreateMaterial(
                new Color(1f, 0.48f, 0.08f),
                unlit: true);
            foreach (Renderer target in accentRenderers)
            {
                target.sharedMaterial = workerMaterial;
            }

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.time = 2.2f;
            trail.minVertexDistance = 0.08f;
            trail.widthMultiplier = 0.18f;
            trail.startColor = new Color(1f, 0.48f, 0.08f, 0.95f);
            trail.endColor = new Color(0.08f, 0.9f, 1f, 0f);
            trail.sharedMaterial = workerMaterial;

            GameObject label = new GameObject("WorkerStatus");
            label.transform.SetParent(visual, false);
            label.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            statusLabel = label.AddComponent<TextMesh>();
            statusLabel.anchor = TextAnchor.MiddleCenter;
            statusLabel.alignment = TextAlignment.Center;
            statusLabel.fontSize = 48;
            statusLabel.characterSize = 0.05f;
            statusLabel.fontStyle = FontStyle.Bold;
            statusLabel.color = Color.white;
            label.AddComponent<CodeFactoryBillboard>().Configure(true, 30f);
            ApplyColor(new Color(1f, 0.48f, 0.08f));
        }

        private void SetStatus(string value)
        {
            if (statusLabel != null)
            {
                statusLabel.text = value;
            }
        }

        private void ApplyColor(Color color)
        {
            foreach (Renderer target in accentRenderers)
            {
                if (target == null || workerMaterial == null)
                {
                    continue;
                }
                workerMaterial.color = color;
                if (workerMaterial.HasProperty("_BaseColor")) workerMaterial.SetColor("_BaseColor", color);
                if (workerMaterial.HasProperty("_Color")) workerMaterial.SetColor("_Color", color);
                if (workerMaterial.HasProperty("_EmissionColor")) workerMaterial.SetColor("_EmissionColor", color);
            }
        }

        private static void RemoveCollider(GameObject target)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }
        }
    }
}
