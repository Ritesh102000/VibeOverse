using System.Collections.Generic;
using ObliteratusAI.CameraSystem;
using ObliteratusAI.Interactions;
using ObliteratusAI.Player;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// The plot terminal's pop-up workspace: an agentic-IDE-styled screen
    /// composed of dockable panel cards (explorer, code editor, agent,
    /// console) around an icon rail, header, and status bar. Backed by a
    /// <see cref="WorkspaceSession"/> for real folder linking, browsing,
    /// and editing. Opening locks player movement, interaction, camera
    /// orbit, and the cursor; Escape or ✕ closes (Escape cancels an open
    /// name prompt first).
    ///
    /// Input runs through the new Input System only: typed text arrives
    /// via Keyboard.onTextInput, special keys get manual auto-repeat, and
    /// pointer clicks are resolved against GUI-space rects.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectWorkspaceScreen : MonoBehaviour
    {
        private const float HeaderHeight = 42f;
        private const float StatusHeight = 26f;
        private const float RailWidth = 46f;
        private const float Gap = 8f;
        private const float RepeatDelay = 0.45f;
        private const float RepeatInterval = 0.04f;

        private static readonly string[] RailIcons = { "▤", "⎇", "◇", "▦", "⚙" };

        private sealed class MenuEntry
        {
            public string Label;
            public string Shortcut;
            public int Action;
            public bool IsSeparator => Label == "-";
        }

        private sealed class Menu
        {
            public string Title;
            public float X;
            public float Width;
            public MenuEntry[] Entries;
        }

        private const int ActNewFile = 1, ActNewFolder = 2, ActLinkFolder = 3,
            ActRefresh = 4, ActSave = 5, ActCloseTab = 6, ActExit = 7,
            ActUndo = 8, ActRedo = 9, ActCut = 10, ActCopy = 11, ActPaste = 12,
            ActFind = 13, ActSelectAll = 14, ActClearSelection = 15,
            ActSelectLine = 16, ActZoomIn = 17, ActZoomOut = 18, ActZoomReset = 19,
            ActShowTerminal = 20, ActShowTasks = 21, ActNextTab = 22,
            ActPrevTab = 23, ActGoStart = 24, ActGoEnd = 25, ActRun = 26,
            ActKill = 27, ActClearTerminal = 28, ActShortcuts = 29, ActAbout = 30,
            ActToggleExplorer = 31, ActToggleConsole = 32, ActToggleAgent = 33,
            ActQuickOpen = 34, ActSearchFolder = 35;

        private const float MenuStartX = 186f;
        private const float MenuItemHeight = 26f;
        private const float MenuSeparatorHeight = 9f;
        private const float MenuDropdownWidth = 252f;
        private static readonly Key[] RepeatKeys =
        {
            Key.Backspace, Key.Delete, Key.Enter, Key.Tab,
            Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow,
            Key.Home, Key.End, Key.PageUp, Key.PageDown
        };

        private readonly WorkspaceSession session = new WorkspaceSession();
        private readonly WorkspaceProcessRunner processRunner = new WorkspaceProcessRunner();
        private readonly WorkspaceProcessRunner shellRunner = new WorkspaceProcessRunner();
        private readonly WorkspaceProcessRunner agentRunner = new WorkspaceProcessRunner();
        private readonly WorkspaceUiContext ui = new WorkspaceUiContext();
        private readonly List<char> typedBuffer = new List<char>();
        private readonly Dictionary<Key, float> keyRepeatAt = new Dictionary<Key, float>();

        private ExplorerPanel explorer;
        private SourceControlPanel sourceControl;
        private SettingsPanel settings;
        private CodeEditorPanel editor;
        private AgentPanel agent;
        private ConsolePanel console;
        private FinderOverlay finder;

        /// <summary>Left-slot view: 0 = explorer, 1 = source control,
        /// 2 = settings.</summary>
        private int leftMode;

        private PlayerMotor playerMotor;
        private PlayerInteractor playerInteractor;
        private ThirdPersonCamera orbitCamera;
        private UnityEngine.Camera worldCamera;
        private float previousTimeScale = 1f;
        private float uiScale = 1f;
        private bool open;
        private Menu[] menus;
        private int openMenu = -1;
        private bool helpOverlay;
        private float explorerWidth = 236f;
        private float agentWidth = 300f;
        private float consoleHeight = 128f;
        private bool explorerVisible = true;
        private bool agentVisible = true;
        private bool consoleVisible = true;
        private int draggingSplitter = -1;

        public bool IsOpen => open;

        private void Awake()
        {
            finder = new FinderOverlay(session);
            explorer = new ExplorerPanel(session, OnWorkspaceRefreshed);
            sourceControl = new SourceControlPanel(session);
            console = new ConsolePanel(session, processRunner, shellRunner);
            settings = new SettingsPanel(processRunner, console.FocusOutput);
            editor = new CodeEditorPanel(session, processRunner, console.FocusOutput);
            agent = new AgentPanel(session, agentRunner, OnWorkspaceRefreshed);
            BuildMenus();
        }

        private void OnWorkspaceRefreshed()
        {
            session.RefreshGitStatus(force: true);
            finder.InvalidateIndex();
        }

        private void BuildMenus()
        {
            MenuEntry Item(string label, int action, string shortcut = "") =>
                new MenuEntry { Label = label, Shortcut = shortcut, Action = action };
            MenuEntry Separator() => new MenuEntry { Label = "-" };

            menus = new[]
            {
                new Menu
                {
                    Title = "File",
                    Entries = new[]
                    {
                        Item("New File", ActNewFile),
                        Item("New Folder", ActNewFolder),
                        Separator(),
                        Item("Link Folder…", ActLinkFolder),
                        Item("Refresh Explorer", ActRefresh),
                        Separator(),
                        Item("Save", ActSave, "⌘S"),
                        Item("Close Tab", ActCloseTab, "⌘W"),
                        Separator(),
                        Item("Exit Editor", ActExit, "Esc")
                    }
                },
                new Menu
                {
                    Title = "Edit",
                    Entries = new[]
                    {
                        Item("Undo", ActUndo, "⌘Z"),
                        Item("Redo", ActRedo, "⇧⌘Z"),
                        Separator(),
                        Item("Cut", ActCut, "⌘X"),
                        Item("Copy", ActCopy, "⌘C"),
                        Item("Paste", ActPaste, "⌘V"),
                        Separator(),
                        Item("Find", ActFind, "⌘F")
                    }
                },
                new Menu
                {
                    Title = "Selection",
                    Entries = new[]
                    {
                        Item("Select All", ActSelectAll, "⌘A"),
                        Item("Select Line", ActSelectLine),
                        Item("Clear Selection", ActClearSelection)
                    }
                },
                new Menu
                {
                    Title = "View",
                    Entries = new[]
                    {
                        Item("Toggle Explorer", ActToggleExplorer, "⌘B"),
                        Item("Toggle Console", ActToggleConsole, "⌘J"),
                        Item("Toggle Agent Panel", ActToggleAgent),
                        Separator(),
                        Item("Show Terminal", ActShowTerminal),
                        Item("Show Tasks", ActShowTasks),
                        Separator(),
                        Item("Zoom In", ActZoomIn, "⌘="),
                        Item("Zoom Out", ActZoomOut, "⌘-"),
                        Item("Reset Zoom", ActZoomReset)
                    }
                },
                new Menu
                {
                    Title = "Go",
                    Entries = new[]
                    {
                        Item("Go to File…", ActQuickOpen, "⌘P"),
                        Item("Search in Folder…", ActSearchFolder, "⇧⌘F"),
                        Separator(),
                        Item("Next Tab", ActNextTab),
                        Item("Previous Tab", ActPrevTab),
                        Separator(),
                        Item("Start of File", ActGoStart),
                        Item("End of File", ActGoEnd)
                    }
                },
                new Menu
                {
                    Title = "Run",
                    Entries = new[]
                    {
                        Item("Run File", ActRun, "⌘R"),
                        Item("Kill Process", ActKill),
                        Separator(),
                        Item("Clear Terminal", ActClearTerminal)
                    }
                },
                new Menu
                {
                    Title = "Terminal",
                    Entries = new[]
                    {
                        Item("Focus Terminal", ActShowTerminal),
                        Item("Show Tasks", ActShowTasks),
                        Separator(),
                        Item("Clear", ActClearTerminal),
                        Item("Kill Process", ActKill)
                    }
                },
                new Menu
                {
                    Title = "Window",
                    Entries = new[]
                    {
                        Item("Zoom In", ActZoomIn, "⌘="),
                        Item("Zoom Out", ActZoomOut, "⌘-"),
                        Item("Reset Zoom", ActZoomReset),
                        Separator(),
                        Item("Exit Editor", ActExit, "Esc")
                    }
                },
                new Menu
                {
                    Title = "Help",
                    Entries = new[]
                    {
                        Item("Keyboard Shortcuts", ActShortcuts),
                        Item("About Obliteratus Code", ActAbout)
                    }
                }
            };

            float x = MenuStartX;
            foreach (Menu menu in menus)
            {
                menu.X = x;
                menu.Width = 18f + menu.Title.Length * 7.4f;
                x += menu.Width;
            }
        }

        private void OnDestroy()
        {
            // Play-mode exit and domain reloads must never orphan child
            // processes.
            processRunner.Shutdown();
            shellRunner.Shutdown();
            agentRunner.Shutdown();
        }

        public void Open(GameObject interactor)
        {
            if (open || interactor == null)
            {
                return;
            }
            session.RestoreOnce();
            session.RefreshGitStatus(force: true);
            uiScale = PlayerPrefs.GetFloat("workspace.uiScale", DefaultUiScale());
            explorerWidth = PlayerPrefs.GetFloat("workspace.explorerW", 236f);
            agentWidth = PlayerPrefs.GetFloat("workspace.agentW", 300f);
            consoleHeight = PlayerPrefs.GetFloat("workspace.consoleH", 128f);
            explorerVisible = PlayerPrefs.GetInt("workspace.showExplorer", 1) == 1;
            agentVisible = PlayerPrefs.GetInt("workspace.showAgent", 1) == 1;
            consoleVisible = PlayerPrefs.GetInt("workspace.showConsole", 1) == 1;
            leftMode = PlayerPrefs.GetInt("workspace.leftMode", 0);

            playerMotor = interactor.GetComponent<PlayerMotor>();
            playerInteractor = interactor.GetComponent<PlayerInteractor>();
            orbitCamera = FindFirstObjectByType<ThirdPersonCamera>();
            if (playerMotor != null)
            {
                playerMotor.enabled = false;
            }
            if (playerInteractor != null)
            {
                playerInteractor.enabled = false;
            }
            if (orbitCamera != null)
            {
                // Freezing the camera also parks its Escape handler, so
                // this screen owns Escape and the cursor while open.
                orbitCamera.enabled = false;
            }

            // The editor covers the whole screen, so stop rendering the
            // world and pause the simulation — the editor stays smooth
            // and nothing advances behind it.
            worldCamera = UnityEngine.Camera.main;
            if (worldCamera != null)
            {
                worldCamera.enabled = false;
            }
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput += OnTextInput;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            open = true;
        }

        public void Close()
        {
            if (!open)
            {
                return;
            }
            session.PersistState();
            WorkspaceAgentActivity.PublishWorkspaceClosed(session.RootPath);
            SavePanelPrefs();

            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnTextInput;
            }
            typedBuffer.Clear();
            keyRepeatAt.Clear();

            if (playerMotor != null)
            {
                playerMotor.enabled = true;
            }
            if (playerInteractor != null)
            {
                playerInteractor.enabled = true;
            }
            if (orbitCamera != null)
            {
                orbitCamera.enabled = true;
            }
            if (worldCamera != null)
            {
                worldCamera.enabled = true;
            }
            Time.timeScale = previousTimeScale;
            playerMotor = null;
            playerInteractor = null;
            orbitCamera = null;
            worldCamera = null;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            open = false;
        }

        private void OnTextInput(char character)
        {
            if (open && typedBuffer.Count < 256)
            {
                typedBuffer.Add(character);
            }
        }

        private void Update()
        {
            processRunner.Drain();
            shellRunner.Drain();
            agentRunner.Drain();
            if (!open)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (helpOverlay)
                {
                    helpOverlay = false;
                }
                else if (finder.IsOpen)
                {
                    finder.Close();
                }
                else if (openMenu >= 0)
                {
                    openMenu = -1;
                }
                else if (editor.FindActive)
                {
                    editor.CloseFind();
                }
                else if (explorer.PromptActive)
                {
                    explorer.CancelPrompt();
                }
                else
                {
                    Close();
                    return;
                }
            }

            Mouse mouse = Mouse.current;
            ui.ScrollDelta = 0f;
            ui.PointerHeld = false;
            if (mouse != null)
            {
                // Pointer converts into the scaled (logical) UI space the
                // whole screen renders in.
                Vector2 position = mouse.position.ReadValue();
                ui.Pointer = new Vector2(
                    position.x / uiScale,
                    (Screen.height - position.y) / uiScale);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    ui.ClickPending = true;
                }
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    ui.RightClickPending = true;
                }
                ui.PointerHeld = mouse.leftButton.isPressed;
                ui.ScrollDelta = mouse.scroll.ReadValue().y;
            }

            if (helpOverlay && ui.ClickPending)
            {
                helpOverlay = false;
                ui.ClickPending = false;
            }

            // A click anywhere outside the name prompt dismisses it, so a
            // forgotten prompt can never silently keep the editor deaf.
            if (explorer.PromptActive
                && ui.ClickPending
                && !explorer.PromptInputRect.Contains(ui.Pointer))
            {
                explorer.CancelPrompt();
            }

            bool chordHeld = keyboard != null
                && (keyboard.leftCommandKey.isPressed
                    || keyboard.rightCommandKey.isPressed
                    || keyboard.leftCtrlKey.isPressed
                    || keyboard.rightCtrlKey.isPressed);
            ui.TypedText = chordHeld || typedBuffer.Count == 0
                ? string.Empty
                : new string(typedBuffer.ToArray());
            typedBuffer.Clear();

            ui.Fired.Clear();
            if (keyboard != null)
            {
                foreach (Key key in RepeatKeys)
                {
                    if (KeyFires(keyboard, key))
                    {
                        ui.Fired.Add(key);
                    }
                }
            }
            bool shiftHeld = keyboard != null && keyboard.shiftKey.isPressed;
            ui.ShiftHeld = shiftHeld;
            ui.AltHeld = keyboard != null && keyboard.altKey.isPressed;
            bool ctrlOnly = keyboard != null
                && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)
                && !keyboard.leftCommandKey.isPressed
                && !keyboard.rightCommandKey.isPressed;
            ui.CommentChord = chordHeld && keyboard.slashKey.wasPressedThisFrame;
            ui.ReplaceChord = chordHeld && keyboard.hKey.wasPressedThisFrame;
            ui.GotoChord = ctrlOnly && keyboard.gKey.wasPressedThisFrame;
            ui.DeleteLineChord = chordHeld && shiftHeld
                && keyboard.kKey.wasPressedThisFrame;
            ui.InsertLineChord = chordHeld && keyboard.enterKey.wasPressedThisFrame;
            if (chordHeld && keyboard.bKey.wasPressedThisFrame)
            {
                explorerVisible = !explorerVisible;
                SavePanelPrefs();
            }
            if (chordHeld && keyboard.jKey.wasPressedThisFrame)
            {
                consoleVisible = !consoleVisible;
                SavePanelPrefs();
            }
            ui.SaveChord = chordHeld && keyboard.sKey.wasPressedThisFrame;
            ui.PasteChord = chordHeld && keyboard.vKey.wasPressedThisFrame;
            ui.UndoChord = chordHeld && !shiftHeld && keyboard.zKey.wasPressedThisFrame;
            ui.RedoChord = chordHeld
                && ((shiftHeld && keyboard.zKey.wasPressedThisFrame)
                    || keyboard.yKey.wasPressedThisFrame);
            ui.CloseTabChord = chordHeld && keyboard.wKey.wasPressedThisFrame;
            ui.CopyChord = chordHeld && keyboard.cKey.wasPressedThisFrame;
            ui.CutChord = chordHeld && keyboard.xKey.wasPressedThisFrame;
            ui.SelectAllChord = chordHeld && keyboard.aKey.wasPressedThisFrame;
            ui.FindChord = chordHeld && !shiftHeld && keyboard.fKey.wasPressedThisFrame;
            ui.RunChord = chordHeld && keyboard.rKey.wasPressedThisFrame;
            if (chordHeld && keyboard.pKey.wasPressedThisFrame)
            {
                finder.Open(searchText: false);
            }
            if (chordHeld && shiftHeld && keyboard.fKey.wasPressedThisFrame)
            {
                finder.Open(searchText: true);
            }
            if (chordHeld && keyboard.equalsKey.wasPressedThisFrame)
            {
                AdjustUiScale(0.1f);
            }
            if (chordHeld && keyboard.minusKey.wasPressedThisFrame)
            {
                AdjustUiScale(-0.1f);
            }

            // The finder overlay is modal: while open it owns all input.
            if (finder.IsOpen)
            {
                finder.HandleInput(ui);
                return;
            }

            // Menus resolve before panels so dropdown clicks can never
            // fall through to the widgets underneath.
            HandleMenuInput();
            HandleSplitters();

            // Input-sink order: the visible left panel, then the console
            // and agent inputs claim clicks/typing before the editor.
            // Hidden panels are skipped so their stale rects from the
            // last draw can never steal clicks.
            if (explorerVisible && leftMode == 0)
            {
                explorer.HandleInput(ui);
            }
            if (explorerVisible && leftMode == 1)
            {
                sourceControl.HandleInput(ui);
            }
            if (explorerVisible && leftMode == 2)
            {
                settings.HandleInput(ui);
            }
            if (consoleVisible)
            {
                console.HandleInput(ui);
            }
            else
            {
                console.ClearFocus();
            }
            if (agentVisible)
            {
                agent.HandleInput(ui);
            }
            else
            {
                agent.ClearFocus();
            }
            ui.PromptActive = explorer.PromptActive;
            ui.TerminalFocused = consoleVisible && console.InputFocused;
            ui.AgentFocused = agentVisible && agent.InputFocused;
            ui.SourceControlFocused = explorerVisible
                && ((leftMode == 1 && sourceControl.InputFocused)
                    || (leftMode == 2 && settings.InputFocused));
            if (ui.TerminalFocused || ui.AgentFocused || ui.SourceControlFocused)
            {
                // A focused input row owns typing and editing keys; the
                // editor must not receive the same keystrokes.
                ui.TypedText = string.Empty;
                ui.Fired.Clear();
            }
            editor.HandleInput(ui);
        }

        private Rect MenuLabelRect(Menu menu)
        {
            return new Rect(menu.X, 6f, menu.Width, HeaderHeight - 12f);
        }

        private void HandleMenuInput()
        {
            if (openMenu >= 0)
            {
                for (int i = 0; i < menus.Length; i++)
                {
                    if (i != openMenu && MenuLabelRect(menus[i]).Contains(ui.Pointer))
                    {
                        openMenu = i;
                    }
                }
            }

            if (!ui.ClickPending)
            {
                return;
            }

            for (int i = 0; i < menus.Length; i++)
            {
                if (MenuLabelRect(menus[i]).Contains(ui.Pointer))
                {
                    openMenu = openMenu == i ? -1 : i;
                    ui.ClickPending = false;
                    return;
                }
            }

            if (openMenu < 0)
            {
                return;
            }

            Menu open = menus[openMenu];
            float y = HeaderHeight;
            foreach (MenuEntry entry in open.Entries)
            {
                if (entry.IsSeparator)
                {
                    y += MenuSeparatorHeight;
                    continue;
                }
                Rect item = new Rect(open.X, y, MenuDropdownWidth, MenuItemHeight);
                if (item.Contains(ui.Pointer))
                {
                    ExecuteMenuAction(entry.Action);
                    break;
                }
                y += MenuItemHeight;
            }
            // Any click while a menu is open closes it and is consumed.
            openMenu = -1;
            ui.ClickPending = false;
        }

        private void ExecuteMenuAction(int action)
        {
            OpenDocument document = session.Active;
            switch (action)
            {
                case ActNewFile:
                case ActNewFolder:
                    if (!session.IsLinked)
                    {
                        ui.Notify("Link a folder first.");
                        break;
                    }
                    if (action == ActNewFile)
                    {
                        explorer.BeginCreateFile();
                    }
                    else
                    {
                        explorer.BeginCreateFolder();
                    }
                    break;
                case ActLinkFolder:
                    string linkError = session.LinkFolder();
                    if (linkError != null)
                    {
                        ui.Notify(linkError);
                    }
                    else
                    {
                        explorer.OnWorkspaceRelinked();
                        WorkspaceAgentActivity.PublishWorkspaceLinked(session.RootPath);
                        ui.Notify($"Linked {session.RootName}.");
                    }
                    break;
                case ActRefresh:
                    explorer.RefreshListings();
                    ui.Notify("Explorer refreshed.");
                    break;
                case ActSave:
                    ui.SaveChord = true;
                    break;
                case ActCloseTab:
                    ui.CloseTabChord = true;
                    break;
                case ActExit:
                    Close();
                    break;
                case ActUndo:
                    ui.UndoChord = true;
                    break;
                case ActRedo:
                    ui.RedoChord = true;
                    break;
                case ActCut:
                    ui.CutChord = true;
                    break;
                case ActCopy:
                    ui.CopyChord = true;
                    break;
                case ActPaste:
                    ui.PasteChord = true;
                    break;
                case ActFind:
                    ui.FindChord = true;
                    break;
                case ActSelectAll:
                    ui.SelectAllChord = true;
                    break;
                case ActSelectLine:
                    if (document != null)
                    {
                        document.SelectRange(
                            document.CaretLine, 0,
                            document.CaretLine,
                            document.Lines[document.CaretLine].Length);
                    }
                    break;
                case ActClearSelection:
                    document?.ClearSelection();
                    break;
                case ActZoomIn:
                    AdjustUiScale(0.1f);
                    break;
                case ActZoomOut:
                    AdjustUiScale(-0.1f);
                    break;
                case ActZoomReset:
                    uiScale = DefaultUiScale();
                    PlayerPrefs.SetFloat("workspace.uiScale", uiScale);
                    ui.Notify($"UI scale {uiScale:F1}×");
                    break;
                case ActShowTerminal:
                    console.FocusShell();
                    break;
                case ActShowTasks:
                    console.FocusTasks();
                    break;
                case ActNextTab:
                case ActPrevTab:
                    if (session.Documents.Count > 0)
                    {
                        int step = action == ActNextTab ? 1 : -1;
                        session.ActiveIndex =
                            (session.ActiveIndex + step + session.Documents.Count)
                            % session.Documents.Count;
                    }
                    break;
                case ActGoStart:
                    if (document != null)
                    {
                        document.ClearSelection();
                        document.PlaceCaret(0, 0);
                        document.FollowCaret = true;
                    }
                    break;
                case ActGoEnd:
                    if (document != null)
                    {
                        document.ClearSelection();
                        document.PlaceCaret(
                            document.Lines.Count - 1,
                            document.Lines[document.Lines.Count - 1].Length);
                        document.FollowCaret = true;
                    }
                    break;
                case ActRun:
                    ui.RunChord = true;
                    break;
                case ActKill:
                    processRunner.Kill();
                    break;
                case ActClearTerminal:
                    console.ClearOutput();
                    break;
                case ActQuickOpen:
                    finder.Open(searchText: false);
                    break;
                case ActSearchFolder:
                    finder.Open(searchText: true);
                    break;
                case ActToggleExplorer:
                    explorerVisible = !explorerVisible;
                    SavePanelPrefs();
                    break;
                case ActToggleConsole:
                    consoleVisible = !consoleVisible;
                    SavePanelPrefs();
                    break;
                case ActToggleAgent:
                    agentVisible = !agentVisible;
                    SavePanelPrefs();
                    break;
                case ActShortcuts:
                    helpOverlay = true;
                    break;
                case ActAbout:
                    ui.Notify("Obliteratus Code — the city is your IDE. Prototype 0.2.");
                    break;
            }
        }

        /// <summary>HiDPI default: on Retina displays physical pixels make
        /// 12 px fonts unreadable, so the UI renders through a scale
        /// matrix derived from display DPI. Cmd/Ctrl +/- adjusts it.</summary>
        private static float DefaultUiScale()
        {
            float dpi = Screen.dpi;
            float scale = dpi > 0f
                ? dpi / 110f
                : Screen.height / 1100f;
            return Mathf.Clamp(scale, 1f, 2.75f);
        }

        private void AdjustUiScale(float delta)
        {
            uiScale = Mathf.Clamp(uiScale + delta, 1f, 2.75f);
            PlayerPrefs.SetFloat("workspace.uiScale", uiScale);
            ui.Notify($"UI scale {uiScale:F1}×");
        }

        /// <summary>Initial press plus manual auto-repeat, because the
        /// Input System exposes no OS key repeat for non-text keys.</summary>
        private bool KeyFires(Keyboard keyboard, Key key)
        {
            var control = keyboard[key];
            if (control.wasPressedThisFrame)
            {
                keyRepeatAt[key] = Time.unscaledTime + RepeatDelay;
                return true;
            }
            if (!control.isPressed)
            {
                keyRepeatAt.Remove(key);
                return false;
            }
            if (keyRepeatAt.TryGetValue(key, out float nextAt)
                && Time.unscaledTime >= nextAt)
            {
                keyRepeatAt[key] = Time.unscaledTime + RepeatInterval;
                return true;
            }
            return false;
        }

        private void OnDisable()
        {
            Close();
        }

        private void OnGUI()
        {
            if (!open)
            {
                return;
            }
            WorkspaceTheme.EnsureReady();

            // Fullscreen at logical scale: the whole UI renders through a
            // DPI-derived scale matrix so text stays readable on Retina
            // displays; the world camera is off, so the canvas is the
            // entire frame.
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            Rect inner = new Rect(
                0f, 0f, Screen.width / uiScale, Screen.height / uiScale);
            GUI.DrawTexture(inner, WorkspaceTheme.CanvasTex);

            DrawHeader(inner);
            DrawRail(inner);
            DrawPanels(inner);
            DrawStatusBar(inner);
            if (openMenu >= 0)
            {
                DrawMenuDropdown();
            }
            finder.Draw(inner, ui);
            if (helpOverlay)
            {
                DrawHelpOverlay(inner);
            }
            GUI.matrix = previousMatrix;

            // A click that hit no widget is consumed at the end of the
            // frame's repaint so it cannot leak into the next frame.
            if (Event.current.type == EventType.Repaint)
            {
                ui.ClickPending = false;
                ui.RightClickPending = false;
            }
        }

        private void DrawHeader(Rect inner)
        {
            Rect bar = new Rect(inner.x, inner.y, inner.width, HeaderHeight);
            GUI.DrawTexture(
                new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), WorkspaceTheme.BorderTex);
            GUI.Label(
                new Rect(bar.x + 16f, bar.y, MenuStartX - 20f, bar.height),
                "⬡ OBLITERATUS",
                WorkspaceTheme.HeaderTitle);

            for (int i = 0; i < menus.Length; i++)
            {
                Rect label = MenuLabelRect(menus[i]);
                bool isOpen = i == openMenu;
                if (isOpen)
                {
                    GUI.DrawTexture(label, WorkspaceTheme.RailActiveTex);
                }
                else if (label.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(label, WorkspaceTheme.HoverTex);
                }
                GUI.Label(label, menus[i].Title,
                    isOpen ? WorkspaceTheme.Tab : WorkspaceTheme.TabMuted);
            }

            float pillWidth = Mathf.Min(300f, bar.width - 46f - MenuStartX
                - (menus[menus.Length - 1].X + menus[menus.Length - 1].Width) + MenuStartX);
            Rect pill = new Rect(bar.xMax - 56f - pillWidth, bar.y + 9f, pillWidth, 24f);
            if (pill.width > 120f)
            {
                GUI.DrawTexture(pill, WorkspaceTheme.BorderTex);
                GUI.DrawTexture(
                    new Rect(pill.x + 1f, pill.y + 1f, pill.width - 2f, pill.height - 2f),
                    pill.Contains(ui.Pointer)
                        ? WorkspaceTheme.RailActiveTex
                        : WorkspaceTheme.InputTex);
                GUI.Label(pill,
                    session.RootName ?? "Search or run a command…",
                    WorkspaceTheme.Pill);
                if (ui.Clicked(pill))
                {
                    ui.Notify("The command palette arrives with the workspace update.");
                }
            }

            Rect close = new Rect(bar.xMax - 46f, bar.y + 7f, 34f, 28f);
            bool hovered = close.Contains(ui.Pointer);
            if (hovered)
            {
                GUI.DrawTexture(close, WorkspaceTheme.HoverTex);
            }
            GUI.Label(close, "✕", WorkspaceTheme.MutedCenter);
            if (ui.Clicked(close, hovered))
            {
                Close();
            }
        }

        private void DrawMenuDropdown()
        {
            Menu menu = menus[openMenu];
            float height = 12f;
            foreach (MenuEntry entry in menu.Entries)
            {
                height += entry.IsSeparator ? MenuSeparatorHeight : MenuItemHeight;
            }

            Rect dropdown = new Rect(menu.X, HeaderHeight, MenuDropdownWidth, height);
            GUI.DrawTexture(dropdown, WorkspaceTheme.BorderTex);
            GUI.DrawTexture(
                new Rect(dropdown.x + 1f, dropdown.y + 1f,
                    dropdown.width - 2f, dropdown.height - 2f),
                WorkspaceTheme.RailTex);

            float y = HeaderHeight;
            foreach (MenuEntry entry in menu.Entries)
            {
                if (entry.IsSeparator)
                {
                    GUI.DrawTexture(
                        new Rect(dropdown.x + 10f, y + MenuSeparatorHeight * 0.5f,
                            dropdown.width - 20f, 1f),
                        WorkspaceTheme.BorderTex);
                    y += MenuSeparatorHeight;
                    continue;
                }
                Rect item = new Rect(dropdown.x, y, dropdown.width, MenuItemHeight);
                if (item.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(item, WorkspaceTheme.HoverTex);
                }
                GUI.Label(
                    new Rect(item.x + 14f, item.y, item.width - 90f, item.height),
                    entry.Label,
                    WorkspaceTheme.TreeItemActive);
                if (entry.Shortcut.Length > 0)
                {
                    GUI.Label(
                        new Rect(item.xMax - 76f, item.y, 62f, item.height),
                        entry.Shortcut,
                        WorkspaceTheme.StatusRight);
                }
                y += MenuItemHeight;
            }
        }

        private void DrawHelpOverlay(Rect inner)
        {
            GUI.DrawTexture(inner, WorkspaceTheme.BackdropTex);
            Rect card = new Rect(
                inner.center.x - 280f, inner.center.y - 230f, 560f, 460f);
            Rect content = WorkspaceTheme.DrawCard(card, "KEYBOARD SHORTCUTS");

            (string chord, string what)[] rows =
            {
                ("⌘S", "Save file"),
                ("⌘W", "Close tab"),
                ("⌘Z / ⇧⌘Z", "Undo / redo"),
                ("⌘X / ⌘C / ⌘V", "Cut / copy / paste"),
                ("⌘A", "Select all"),
                ("⇧ + arrows", "Extend selection"),
                ("⌘F, Enter / ⇧Enter", "Find, next / previous match"),
                ("⌘R", "Run the active file"),
                ("⌘= / ⌘-", "Zoom UI in / out"),
                ("PageUp / PageDown", "Scroll by page"),
                ("Esc", "Close overlay, find, prompt, then editor"),
                ("E (in world)", "Open this terminal")
            };
            float y = content.y + 10f;
            foreach ((string chord, string what) in rows)
            {
                GUI.Label(
                    new Rect(content.x + 20f, y, 180f, 24f),
                    chord,
                    WorkspaceTheme.TreeItemActive);
                GUI.Label(
                    new Rect(content.x + 205f, y, content.width - 220f, 24f),
                    what,
                    WorkspaceTheme.Body);
                y += 27f;
            }
            GUI.Label(
                new Rect(content.x, content.yMax - 34f, content.width, 24f),
                "Ctrl works in place of ⌘ · click anywhere to close",
                WorkspaceTheme.MutedCenter);
        }

        private void DrawRail(Rect inner)
        {
            Rect rail = new Rect(
                inner.x, inner.y + HeaderHeight, RailWidth,
                inner.height - HeaderHeight - StatusHeight);
            GUI.DrawTexture(rail, WorkspaceTheme.RailTex);
            GUI.DrawTexture(
                new Rect(rail.xMax - 1f, rail.y, 1f, rail.height), WorkspaceTheme.BorderTex);

            // Explorer and source control share the left slot VS Code
            // style (clicking the active view collapses it); agent and
            // console toggle their own panels.
            for (int i = 0; i < RailIcons.Length; i++)
            {
                Rect slot = new Rect(rail.x, rail.y + 10f + i * 46f, rail.width, 40f);
                bool active = i switch
                {
                    0 => explorerVisible && leftMode == 0,
                    1 => explorerVisible && leftMode == 1,
                    2 => agentVisible,
                    3 => consoleVisible,
                    4 => explorerVisible && leftMode == 2,
                    _ => false
                };
                if (active)
                {
                    GUI.DrawTexture(slot, WorkspaceTheme.RailActiveTex);
                    GUI.DrawTexture(
                        new Rect(slot.x, slot.y, 2f, slot.height), WorkspaceTheme.AccentTex);
                }
                else if (slot.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(slot, WorkspaceTheme.HoverTex);
                }
                GUI.Label(slot, RailIcons[i], WorkspaceTheme.RailIcon);
                if (ui.Clicked(slot))
                {
                    switch (i)
                    {
                        case 0:
                        case 1:
                            if (explorerVisible && leftMode == i)
                            {
                                explorerVisible = false;
                            }
                            else
                            {
                                leftMode = i;
                                explorerVisible = true;
                            }
                            break;
                        case 2:
                            agentVisible = !agentVisible;
                            break;
                        case 3:
                            consoleVisible = !consoleVisible;
                            break;
                        case 4:
                            if (explorerVisible && leftMode == 2)
                            {
                                explorerVisible = false;
                            }
                            else
                            {
                                leftMode = 2;
                                explorerVisible = true;
                            }
                            break;
                    }
                    SavePanelPrefs();
                }
            }
        }

        private Rect PanelArea()
        {
            float width = Screen.width / uiScale;
            float height = Screen.height / uiScale;
            return new Rect(
                RailWidth + Gap,
                HeaderHeight + Gap,
                width - RailWidth - Gap * 2f,
                height - HeaderHeight - StatusHeight - Gap * 2f);
        }

        private void ComputeLayout(
            out Rect explorerRect,
            out Rect editorRect,
            out Rect consoleRect,
            out Rect agentRect)
        {
            Rect area = PanelArea();
            float ew = explorerVisible ? explorerWidth : 0f;
            float aw = agentVisible ? agentWidth : 0f;
            explorerRect = new Rect(area.x, area.y, ew, area.height);
            agentRect = new Rect(area.xMax - aw, area.y, aw, area.height);
            float centerX = area.x + (explorerVisible ? ew + Gap : 0f);
            float centerRight = agentVisible ? agentRect.x - Gap : area.xMax;
            float ch = consoleVisible ? consoleHeight : 0f;
            editorRect = new Rect(
                centerX, area.y, centerRight - centerX,
                area.height - (consoleVisible ? ch + Gap : 0f));
            consoleRect = new Rect(
                centerX, editorRect.yMax + Gap, centerRight - centerX, ch);
        }

        /// <summary>Drag the gaps between panels to resize them; sizes
        /// persist across sessions.</summary>
        private void HandleSplitters()
        {
            ComputeLayout(out Rect explorerRect, out Rect editorRect,
                out Rect consoleRect, out Rect agentRect);
            Rect area = PanelArea();
            Rect explorerSplit = new Rect(
                explorerRect.xMax - 1f, area.y, Gap + 2f, area.height);
            Rect agentSplit = new Rect(
                agentRect.x - Gap - 1f, area.y, Gap + 2f, area.height);
            Rect consoleSplit = new Rect(
                editorRect.x, editorRect.yMax - 1f, editorRect.width, Gap + 2f);

            if (ui.ClickPending)
            {
                if (explorerVisible && explorerSplit.Contains(ui.Pointer))
                {
                    draggingSplitter = 0;
                    ui.ClickPending = false;
                }
                else if (agentVisible && agentSplit.Contains(ui.Pointer))
                {
                    draggingSplitter = 1;
                    ui.ClickPending = false;
                }
                else if (consoleVisible && consoleSplit.Contains(ui.Pointer))
                {
                    draggingSplitter = 2;
                    ui.ClickPending = false;
                }
            }
            if (draggingSplitter < 0)
            {
                return;
            }
            if (!ui.PointerHeld)
            {
                draggingSplitter = -1;
                SavePanelPrefs();
                return;
            }
            switch (draggingSplitter)
            {
                case 0:
                    explorerWidth = Mathf.Clamp(ui.Pointer.x - area.x, 160f, 440f);
                    break;
                case 1:
                    agentWidth = Mathf.Clamp(area.xMax - ui.Pointer.x, 200f, 500f);
                    break;
                case 2:
                    consoleHeight = Mathf.Clamp(area.yMax - ui.Pointer.y, 72f, 420f);
                    break;
            }
        }

        private void SavePanelPrefs()
        {
            PlayerPrefs.SetFloat("workspace.explorerW", explorerWidth);
            PlayerPrefs.SetFloat("workspace.agentW", agentWidth);
            PlayerPrefs.SetFloat("workspace.consoleH", consoleHeight);
            PlayerPrefs.SetInt("workspace.showExplorer", explorerVisible ? 1 : 0);
            PlayerPrefs.SetInt("workspace.showAgent", agentVisible ? 1 : 0);
            PlayerPrefs.SetInt("workspace.showConsole", consoleVisible ? 1 : 0);
            PlayerPrefs.SetInt("workspace.leftMode", leftMode);
        }

        private void DrawPanels(Rect inner)
        {
            ComputeLayout(out Rect explorerRect, out Rect editorRect,
                out Rect consoleRect, out Rect agentRect);

            if (explorerVisible)
            {
                switch (leftMode)
                {
                    case 0:
                        explorer.Draw(explorerRect, ui);
                        break;
                    case 1:
                        sourceControl.Draw(explorerRect, ui);
                        break;
                    default:
                        settings.Draw(explorerRect, ui);
                        break;
                }
            }
            editor.Draw(editorRect, ui);
            if (consoleVisible)
            {
                console.Draw(consoleRect, ui);
            }
            if (agentVisible)
            {
                agent.Draw(agentRect, ui);
            }

            // Splitter affordance on hover/drag.
            if (explorerVisible)
            {
                Rect split = new Rect(
                    explorerRect.xMax + 2f, explorerRect.y, 3f, explorerRect.height);
                if (draggingSplitter == 0
                    || new Rect(split.x - 4f, split.y, 11f, split.height)
                        .Contains(ui.Pointer))
                {
                    GUI.DrawTexture(split, WorkspaceTheme.AccentTex);
                }
            }
            if (agentVisible)
            {
                Rect split = new Rect(
                    agentRect.x - Gap + 2f, agentRect.y, 3f, agentRect.height);
                if (draggingSplitter == 1
                    || new Rect(split.x - 4f, split.y, 11f, split.height)
                        .Contains(ui.Pointer))
                {
                    GUI.DrawTexture(split, WorkspaceTheme.AccentTex);
                }
            }
            if (consoleVisible)
            {
                Rect split = new Rect(
                    consoleRect.x, consoleRect.y - Gap + 2f, consoleRect.width, 3f);
                if (draggingSplitter == 2
                    || new Rect(split.x, split.y - 4f, split.width, 11f)
                        .Contains(ui.Pointer))
                {
                    GUI.DrawTexture(split, WorkspaceTheme.AccentTex);
                }
            }
        }

        private void DrawStatusBar(Rect inner)
        {
            Rect bar = new Rect(
                inner.x, inner.yMax - StatusHeight, inner.width, StatusHeight);
            GUI.DrawTexture(
                new Rect(bar.x, bar.y, bar.width, 1f), WorkspaceTheme.BorderTex);
            int changeCount = 0;
            if (session.GitStatus != null)
            {
                foreach (char state in session.GitStatus.Values)
                {
                    if (state != '•')
                    {
                        changeCount++;
                    }
                }
            }
            string branchPart = session.GitBranch != null
                ? $"   ⎇ {session.GitBranch}"
                    + (changeCount > 0 ? $" • {changeCount}" : "")
                : "";
            string left = ui.ActiveNotice
                ?? (session.IsLinked
                    ? $"<color=#98C379>●</color> {session.RootName} — linked{branchPart}"
                    : "<color=#98C379>●</color> plot-terminal — no folder linked");
            GUI.Label(
                new Rect(bar.x + 14f, bar.y, bar.width * 0.6f, bar.height),
                left,
                WorkspaceTheme.StatusLeft);

            OpenDocument document = session.Active;
            string right = document != null
                ? $"Ln {document.CaretLine + 1}, Col {document.CaretColumn + 1}    UTF-8"
                : "UTF-8";
            GUI.Label(
                new Rect(bar.xMax - 314f, bar.y, 300f, bar.height),
                right,
                WorkspaceTheme.StatusRight);
        }
    }
}
