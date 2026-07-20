using System;
using System.Collections.Generic;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    [CreateAssetMenu(fileName = "CodeFactoryPrefabCatalog", menuName = "OBLITERATUS AI/Code Factory/Prefab Catalog")]
    public sealed class CodeFactoryPrefabCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private string form;
            [SerializeField] private GameObject prefab;
            [SerializeField] private string visualFamily;

            public string Form => form;
            public GameObject Prefab => prefab;
            public string VisualFamily => visualFamily;

            public Entry(string form, GameObject prefab, string visualFamily)
            {
                this.form = form;
                this.prefab = prefab;
                this.visualFamily = visualFamily;
            }
        }

        [SerializeField] private GameObject portPrefab;
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public GameObject PortPrefab => portPrefab;
        public IReadOnlyList<Entry> Entries => entries;

        public bool TryResolve(string form, bool isPort, out GameObject prefab)
        {
            if (isPort && portPrefab != null)
            {
                prefab = portPrefab;
                return true;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (entry != null && entry.Prefab != null &&
                    string.Equals(entry.Form, form, StringComparison.Ordinal))
                {
                    prefab = entry.Prefab;
                    return true;
                }
            }

            prefab = null;
            return false;
        }

        public void SetContents(GameObject newPortPrefab, IEnumerable<Entry> newEntries)
        {
            portPrefab = newPortPrefab;
            entries.Clear();
            if (newEntries != null)
            {
                entries.AddRange(newEntries);
            }
        }
    }

}
