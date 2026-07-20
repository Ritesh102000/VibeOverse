using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Command-palette-style overlay with two modes: Quick Open (⌘P,
    /// fuzzy file matching over the linked tree) and text search (⌘⇧F,
    /// case-insensitive scan across files, executed on Enter). Arrow keys
    /// navigate, Enter opens, Escape closes.
    /// </summary>
    internal sealed class FinderOverlay
    {
        private const int MaxIndexedFiles = 4000;
        private const int MaxResults = 200;
        private const float RowHeight = 24f;

        private sealed class Result
        {
            public string Path;
            public string Label;
            public int Line;
            public string Preview;
        }

        private readonly WorkspaceSession session;
        private readonly List<string> fileIndex = new List<string>();
        private readonly List<Result> results = new List<Result>();
        private readonly List<Rect> rowRects = new List<Rect>();
        private Rect lastCardRect;
        private Rect lastListRect;

        private bool open;
        private bool textMode;
        private string query = string.Empty;
        private int selected;
        private float scrollY;
        private bool indexBuilt;
        private string searchedQuery;

        public FinderOverlay(WorkspaceSession session)
        {
            this.session = session;
        }

        public bool IsOpen => open;

        public void Open(bool searchText)
        {
            if (!session.IsLinked)
            {
                return;
            }
            open = true;
            textMode = searchText;
            query = string.Empty;
            searchedQuery = null;
            selected = 0;
            scrollY = 0f;
            results.Clear();
            if (!indexBuilt)
            {
                RebuildIndex();
            }
            if (!textMode)
            {
                FilterFiles();
            }
        }

        public void Close()
        {
            open = false;
        }

        public void InvalidateIndex()
        {
            indexBuilt = false;
        }

        private void RebuildIndex()
        {
            fileIndex.Clear();
            indexBuilt = true;
            Walk(session.RootPath);
        }

        private void Walk(string directory)
        {
            if (fileIndex.Count >= MaxIndexedFiles
                || !WorkspaceIO.TryListDirectory(
                    session.RootPath, directory,
                    out string[] directories, out string[] files))
            {
                return;
            }
            foreach (string file in files)
            {
                if (fileIndex.Count >= MaxIndexedFiles)
                {
                    return;
                }
                fileIndex.Add(file);
            }
            foreach (string child in directories)
            {
                Walk(child);
            }
        }

        public void HandleInput(WorkspaceUiContext ui)
        {
            if (!open)
            {
                return;
            }

            // Clicks resolve here against last frame's rects so they can
            // never fall through to the panels underneath the overlay.
            if (ui.ClickPending)
            {
                ui.ClickPending = false;
                bool hitRow = false;
                for (int i = 0; i < rowRects.Count && i < results.Count; i++)
                {
                    if (rowRects[i].Contains(ui.Pointer))
                    {
                        OpenSelected(ui, i);
                        hitRow = true;
                        break;
                    }
                }
                if (!hitRow && !lastCardRect.Contains(ui.Pointer))
                {
                    Close();
                    return;
                }
            }
            float wheel = ui.ConsumeScroll(lastListRect);
            if (!Mathf.Approximately(wheel, 0f))
            {
                scrollY = WorkspaceWidgets.ScrollByWheel(
                    scrollY, wheel, RowHeight);
            }

            bool queryChanged = false;
            foreach (char character in ui.TypedText)
            {
                if (character >= ' ' && character != '\x7F')
                {
                    query += character;
                    queryChanged = true;
                }
            }
            if (ui.Fired.Contains(Key.Backspace) && query.Length > 0)
            {
                query = query.Substring(0, query.Length - 1);
                queryChanged = true;
            }
            if (queryChanged && !textMode)
            {
                FilterFiles();
                selected = 0;
            }

            if (ui.Fired.Contains(Key.DownArrow))
            {
                selected = Mathf.Min(selected + 1, results.Count - 1);
            }
            if (ui.Fired.Contains(Key.UpArrow))
            {
                selected = Mathf.Max(selected - 1, 0);
            }
            if (ui.Fired.Contains(Key.Enter))
            {
                if (textMode && searchedQuery != query)
                {
                    SearchText(ui);
                }
                else
                {
                    OpenSelected(ui, selected);
                }
            }
        }

        /// <summary>Subsequence fuzzy match; file-name hits rank first.</summary>
        private void FilterFiles()
        {
            results.Clear();
            string needle = query.ToLowerInvariant();
            List<(int score, string path)> scored = new List<(int, string)>();
            foreach (string path in fileIndex)
            {
                string name = Path.GetFileName(path).ToLowerInvariant();
                string full = path.ToLowerInvariant();
                int score;
                if (needle.Length == 0)
                {
                    score = 0;
                }
                else if (Subsequence(name, needle))
                {
                    score = 100 + (name.StartsWith(needle, StringComparison.Ordinal) ? 50 : 0)
                        - name.Length / 4;
                }
                else if (Subsequence(full, needle))
                {
                    score = 10 - full.Length / 32;
                }
                else
                {
                    continue;
                }
                scored.Add((score, path));
            }
            scored.Sort((a, b) => b.score.CompareTo(a.score));
            int count = Mathf.Min(scored.Count, MaxResults);
            string root = session.RootPath;
            for (int i = 0; i < count; i++)
            {
                string relative = scored[i].path.Length > root.Length
                    ? scored[i].path.Substring(root.Length + 1)
                    : scored[i].path;
                results.Add(new Result { Path = scored[i].path, Label = relative });
            }
        }

        private static bool Subsequence(string haystack, string needle)
        {
            int h = 0;
            for (int n = 0; n < needle.Length; n++)
            {
                char c = needle[n];
                while (h < haystack.Length && haystack[h] != c)
                {
                    h++;
                }
                if (h >= haystack.Length)
                {
                    return false;
                }
                h++;
            }
            return true;
        }

        private void SearchText(WorkspaceUiContext ui)
        {
            results.Clear();
            searchedQuery = query;
            selected = 0;
            scrollY = 0f;
            if (query.Length < 2)
            {
                ui.Notify("Type at least two characters, then Enter.");
                return;
            }
            string root = session.RootPath;
            foreach (string path in fileIndex)
            {
                if (results.Count >= MaxResults)
                {
                    break;
                }
                string text;
                try
                {
                    FileInfo info = new FileInfo(path);
                    if (info.Length > WorkspaceIO.MaxFileBytes)
                    {
                        continue;
                    }
                    text = File.ReadAllText(path);
                    if (text.IndexOf('\0') >= 0)
                    {
                        continue;
                    }
                }
                catch
                {
                    continue;
                }

                string[] lines = text.Replace("\r\n", "\n").Split('\n');
                string relative = path.Length > root.Length
                    ? path.Substring(root.Length + 1)
                    : path;
                for (int i = 0; i < lines.Length && results.Count < MaxResults; i++)
                {
                    if (lines[i].IndexOf(
                        query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    results.Add(new Result
                    {
                        Path = path,
                        Line = i,
                        Label = $"{relative}:{i + 1}",
                        Preview = lines[i].Trim()
                    });
                }
            }
            ui.Notify($"{results.Count} match(es).");
        }

        private void OpenSelected(WorkspaceUiContext ui, int index)
        {
            if (index < 0 || index >= results.Count)
            {
                return;
            }
            Result result = results[index];
            string error = session.OpenFile(result.Path);
            if (error != null)
            {
                ui.Notify(error);
                return;
            }
            if (textMode && session.Active != null)
            {
                OpenDocument document = session.Active;
                int line = Mathf.Clamp(result.Line, 0, document.Lines.Count - 1);
                int column = document.Lines[line].IndexOf(
                    query, StringComparison.OrdinalIgnoreCase);
                if (column >= 0)
                {
                    document.SelectRange(line, column, line, column + query.Length);
                }
                else
                {
                    document.ClearSelection();
                    document.PlaceCaret(line, 0);
                }
                document.FollowCaret = true;
            }
            Close();
        }

        public void Draw(Rect inner, WorkspaceUiContext ui)
        {
            if (!open)
            {
                return;
            }
            GUI.DrawTexture(inner, WorkspaceTheme.BackdropTex);

            float width = Mathf.Min(640f, inner.width - 120f);
            Rect card = new Rect(
                inner.center.x - width * 0.5f, inner.y + 70f, width, 420f);
            Rect content = WorkspaceTheme.DrawCard(
                card, textMode ? "SEARCH IN FOLDER" : "GO TO FILE");

            Rect input = new Rect(content.x + 10f, content.y + 8f, content.width - 20f, 26f);
            GUI.DrawTexture(input, WorkspaceTheme.AccentTex);
            GUI.DrawTexture(
                new Rect(input.x + 1f, input.y + 1f, input.width - 2f, input.height - 2f),
                WorkspaceTheme.InputTex);
            string caret = Time.unscaledTime % 1f < 0.55f ? "▏" : " ";
            string hint = textMode ? "search: " : "open: ";
            GUI.Label(
                new Rect(input.x + 8f, input.y, input.width - 16f, input.height),
                hint + query + caret
                + (textMode && searchedQuery != query ? "   (Enter searches)" : ""),
                WorkspaceTheme.InputText);

            Rect list = new Rect(
                content.x, input.yMax + 6f, content.width,
                content.yMax - input.yMax - 10f);
            lastCardRect = card;
            lastListRect = list;
            float rowHeight = textMode ? RowHeight * 1.6f : RowHeight;
            float contentHeight = results.Count * rowHeight + 6f;
            scrollY = Mathf.Clamp(
                scrollY, 0f, Mathf.Max(0f, contentHeight - list.height));

            rowRects.Clear();
            GUI.BeginGroup(list);
            float y = -scrollY;
            for (int i = 0; i < results.Count; i++)
            {
                Rect row = new Rect(0f, y, list.width - 6f, rowHeight);
                rowRects.Add(new Rect(
                    list.x + row.x, list.y + row.y, row.width, row.height));
                Vector2 local = ui.Pointer - new Vector2(list.x, list.y);
                bool hovered = row.Contains(local) && list.Contains(ui.Pointer);
                if (i == selected)
                {
                    GUI.DrawTexture(row, WorkspaceTheme.RailActiveTex);
                }
                else if (hovered)
                {
                    GUI.DrawTexture(row, WorkspaceTheme.HoverTex);
                }
                GUI.Label(
                    new Rect(12f, y, row.width - 20f, RowHeight),
                    results[i].Label,
                    WorkspaceTheme.TreeItemActive);
                if (textMode && results[i].Preview != null)
                {
                    GUI.Label(
                        new Rect(12f, y + RowHeight - 4f, row.width - 20f, RowHeight),
                        results[i].Preview,
                        WorkspaceTheme.TreeItem);
                }
                y += rowHeight;
            }
            GUI.EndGroup();
        }
    }
}
