using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ObliteratusAI.Workspace
{
    /// <summary>One streamed output line from a child process.</summary>
    public sealed class OutputLine
    {
        public const byte KindStdout = 0;
        public const byte KindStderr = 1;
        public const byte KindSystem = 2;

        public string Text;
        public byte Kind;
    }

    /// <summary>One executable + argument array. Multi-stage jobs (R2:
    /// compile, then run the artifact) chain stages under one job; a
    /// stage only starts when the previous one exited with code 0.
    /// Environment entries (e.g. an agent API key) overlay the inherited
    /// environment and are never echoed to the transcript.</summary>
    public sealed class ProcessStage
    {
        public string Executable;
        public string[] Arguments;
        public Dictionary<string, string> Environment;
        public bool RedirectStandardInput = true;
    }

    /// <summary>A single run and its buffered output.</summary>
    public sealed class RunJob
    {
        public const int StateRunning = 0;
        public const int StateDone = 1;
        public const int StateKilled = 2;
        public const int StateFailed = 3;

        public string Name;
        public string CommandLine;
        public int State;
        public int ExitCode;
        public float StartedAt;
        public float Duration;
        public readonly List<OutputLine> Lines = new List<OutputLine>();
    }

    /// <summary>
    /// The single owner of workspace child processes. Streams are read
    /// character-wise on background tasks so partial lines (prompts with
    /// no trailing newline) become visible, carriage returns overwrite
    /// the current line (progress bars), and ANSI escape sequences are
    /// stripped. Kill signals the whole descendant tree so commands like
    /// `npm run dev` never orphan children. Commands are executable +
    /// argument array — no shell strings, and file content never reaches
    /// a command line.
    /// </summary>
    public sealed class WorkspaceProcessRunner
    {
        private const int MaxBufferedLines = 2000;
        private const int MaxHistory = 20;

        // CSI/OSC/other escape sequences, plus the BEL terminator.
        private static readonly Regex AnsiPattern = new Regex(
            "\x1B(\\[[0-9;?]*[ -/]*[@-~]|\\][^\x07\x1B]*(\x07|\x1B\\\\)?|[@-Z\\\\^_])"
            + "|\x07");

        private sealed class StreamMessage
        {
            public string Text;
            public byte Kind;
            public bool Partial;
        }

        public readonly List<RunJob> History = new List<RunJob>();

        private readonly ConcurrentQueue<StreamMessage> pending =
            new ConcurrentQueue<StreamMessage>();
        private readonly Queue<ProcessStage> stageQueue = new Queue<ProcessStage>();
        private readonly OutputLine[] partialLines = new OutputLine[2];
        private Process process;
        private Task stdoutTask;
        private Task stderrTask;
        private RunJob activeJob;
        private RunJob lastJob;
        private string jobWorkingDirectory;

        public bool IsRunning => activeJob != null;
        public RunJob ActiveOrLast => activeJob ?? lastJob;

        /// <summary>Single-stage convenience wrapper.</summary>
        public string Start(
            string displayName,
            string executable,
            string[] arguments,
            string workingDirectory,
            Dictionary<string, string> environment = null,
            bool redirectStandardInput = true)
        {
            return Start(
                displayName,
                new[]
                {
                    new ProcessStage
                    {
                        Executable = executable,
                        Arguments = arguments,
                        Environment = environment,
                        RedirectStandardInput = redirectStandardInput
                    }
                },
                workingDirectory);
        }

        /// <summary>Starts a (possibly multi-stage) job; returns an error
        /// message or null.</summary>
        public string Start(
            string displayName,
            ProcessStage[] stages,
            string workingDirectory)
        {
            if (IsRunning)
            {
                return "A process is already running — kill it first.";
            }
            if (stages == null || stages.Length == 0)
            {
                return "Nothing to run.";
            }

            StringBuilder description = new StringBuilder();
            foreach (ProcessStage stage in stages)
            {
                if (description.Length > 0)
                {
                    description.Append(" && ");
                }
                description.Append(stage.Executable)
                    .Append(' ')
                    .Append(BuildArgumentLine(stage.Arguments));
            }

            RunJob job = new RunJob
            {
                Name = displayName,
                CommandLine = description.ToString(),
                State = RunJob.StateRunning,
                StartedAt = Time.realtimeSinceStartup
            };

            jobWorkingDirectory = workingDirectory;
            stageQueue.Clear();
            for (int i = 1; i < stages.Length; i++)
            {
                stageQueue.Enqueue(stages[i]);
            }

            activeJob = job;
            string error = StartStage(stages[0]);
            if (error != null)
            {
                activeJob = null;
                stageQueue.Clear();
                return error;
            }
            return null;
        }

        private string StartStage(ProcessStage stage)
        {
            string argumentLine = BuildArgumentLine(stage.Arguments);
            partialLines[0] = null;
            partialLines[1] = null;
            try
            {
                process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = stage.Executable,
                        Arguments = argumentLine,
                        WorkingDirectory = jobWorkingDirectory,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        RedirectStandardInput = stage.RedirectStandardInput,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                if (stage.Environment != null)
                {
                    foreach (KeyValuePair<string, string> entry in stage.Environment)
                    {
                        process.StartInfo.EnvironmentVariables[entry.Key] = entry.Value;
                    }
                }
                process.Start();
                StreamReader stdout = process.StandardOutput;
                StreamReader stderr = process.StandardError;
                stdoutTask = Task.Run(() => ReadStream(stdout, OutputLine.KindStdout));
                stderrTask = Task.Run(() => ReadStream(stderr, OutputLine.KindStderr));
            }
            catch (Exception exception)
            {
                process?.Dispose();
                process = null;
                return $"Could not start: {exception.Message}";
            }

            Append(activeJob, $"$ {stage.Executable} {argumentLine}", OutputLine.KindSystem);
            return null;
        }

        /// <summary>Character-wise reader: newline completes a line,
        /// carriage return restarts it (progress bars), and the
        /// incomplete tail is flushed after every read so prompts that
        /// never send a newline still appear.</summary>
        private void ReadStream(StreamReader reader, byte kind)
        {
            char[] buffer = new char[2048];
            StringBuilder current = new StringBuilder();
            try
            {
                while (true)
                {
                    int count = reader.Read(buffer, 0, buffer.Length);
                    if (count <= 0)
                    {
                        break;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        char character = buffer[i];
                        if (character == '\n')
                        {
                            pending.Enqueue(new StreamMessage
                            {
                                Text = current.ToString(),
                                Kind = kind,
                                Partial = false
                            });
                            current.Clear();
                        }
                        else if (character == '\r')
                        {
                            current.Clear();
                        }
                        else
                        {
                            current.Append(character);
                        }
                    }
                    pending.Enqueue(new StreamMessage
                    {
                        Text = current.ToString(),
                        Kind = kind,
                        Partial = true
                    });
                }
                if (current.Length > 0)
                {
                    pending.Enqueue(new StreamMessage
                    {
                        Text = current.ToString(),
                        Kind = kind,
                        Partial = false
                    });
                }
                pending.Enqueue(new StreamMessage
                {
                    Text = string.Empty,
                    Kind = kind,
                    Partial = true
                });
            }
            catch
            {
                // Stream closed by exit or kill — reader simply ends.
            }
        }

        /// <summary>Main-thread pump; call every frame.</summary>
        public void Drain()
        {
            if (activeJob == null)
            {
                return;
            }

            DrainPending();

            if (process != null && process.HasExited)
            {
                stdoutTask?.Wait(1000);
                stderrTask?.Wait(1000);
                process.WaitForExit();
                DrainPending();

                int exitCode = process.ExitCode;
                if (exitCode == 0 && stageQueue.Count > 0)
                {
                    // Compile stage succeeded — chain into the next stage
                    // under the same job.
                    process.Dispose();
                    process = null;
                    string error = StartStage(stageQueue.Dequeue());
                    if (error != null)
                    {
                        Append(activeJob, error, OutputLine.KindStderr);
                        Finish(-1);
                    }
                    return;
                }
                if (exitCode != 0 && stageQueue.Count > 0)
                {
                    Append(activeJob,
                        "stage failed — remaining stages skipped",
                        OutputLine.KindSystem);
                    stageQueue.Clear();
                }
                Finish(exitCode);
            }
        }

        private void DrainPending()
        {
            while (pending.TryDequeue(out StreamMessage message))
            {
                ProcessMessage(message);
            }
        }

        private void ProcessMessage(StreamMessage message)
        {
            if (activeJob == null)
            {
                return;
            }
            string text = Sanitize(message.Text);
            int slot = message.Kind == OutputLine.KindStderr ? 1 : 0;
            if (message.Partial)
            {
                if (partialLines[slot] != null)
                {
                    partialLines[slot].Text = text;
                }
                else if (text.Length > 0)
                {
                    partialLines[slot] = AppendReturning(activeJob, text, message.Kind);
                }
                return;
            }
            if (partialLines[slot] != null)
            {
                partialLines[slot].Text = text;
                partialLines[slot] = null;
            }
            else
            {
                Append(activeJob, text, message.Kind);
            }
        }

        /// <summary>Writes one line to the running process's stdin.
        /// Returns an error or null.</summary>
        public string SendInput(string line)
        {
            if (process == null || activeJob == null)
            {
                return "No process is running.";
            }
            try
            {
                process.StandardInput.WriteLine(line);
                process.StandardInput.Flush();
                return null;
            }
            catch (Exception exception)
            {
                return $"stdin failed: {exception.Message}";
            }
        }

        /// <summary>Closes stdin (EOF, i.e. Ctrl+D); returns an error or
        /// null.</summary>
        public string CloseInput()
        {
            if (process == null || activeJob == null)
            {
                return "No process is running.";
            }
            try
            {
                process.StandardInput.Close();
                return null;
            }
            catch (Exception exception)
            {
                return $"stdin close failed: {exception.Message}";
            }
        }

        /// <summary>SIGINT to the whole process tree (Ctrl+C) without
        /// ending the job — the process decides how to react.</summary>
        public void Interrupt()
        {
            if (process == null || activeJob == null)
            {
                return;
            }
            try
            {
                if (!process.HasExited)
                {
                    SignalProcessTree(process.Id, "INT");
                    Append(activeJob, "^C", OutputLine.KindSystem);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Interrupt failed: {exception.Message}");
            }
        }

        /// <summary>Appends an annotation line (e.g. echoed commands) to
        /// the active job's buffer.</summary>
        public void AppendSystemLine(string text)
        {
            if (activeJob != null)
            {
                Append(activeJob, text, OutputLine.KindSystem);
            }
        }

        public void Kill()
        {
            if (process == null || activeJob == null)
            {
                return;
            }
            stageQueue.Clear();
            try
            {
                if (!process.HasExited)
                {
                    // The whole descendant tree, deepest first, so
                    // wrappers like `npm run` cannot orphan children.
                    SignalProcessTree(process.Id, "KILL");
                    process.WaitForExit(3000);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Kill failed: {exception.Message}");
            }
            stdoutTask?.Wait(500);
            stderrTask?.Wait(500);
            DrainPending();
            activeJob.State = RunJob.StateKilled;
            Append(activeJob, "process killed", OutputLine.KindSystem);
            Finish(-1, killed: true);
        }

        /// <summary>Kills any live process; call from OnDestroy so play
        /// mode exit and domain reloads never orphan children.</summary>
        public void Shutdown()
        {
            if (IsRunning)
            {
                Kill();
            }
        }

        private void Finish(int exitCode, bool killed = false)
        {
            RunJob job = activeJob;
            job.Duration = Time.realtimeSinceStartup - job.StartedAt;
            job.ExitCode = exitCode;
            if (!killed)
            {
                job.State = exitCode == 0 ? RunJob.StateDone : RunJob.StateFailed;
                Append(job,
                    $"exited with code {exitCode} in {job.Duration:F2}s",
                    OutputLine.KindSystem);
            }
            History.Insert(0, job);
            if (History.Count > MaxHistory)
            {
                History.RemoveAt(History.Count - 1);
            }
            lastJob = job;
            activeJob = null;
            stageQueue.Clear();
            partialLines[0] = null;
            partialLines[1] = null;
            process?.Dispose();
            process = null;
        }

        private static void Append(RunJob job, string text, byte kind)
        {
            AppendReturning(job, text, kind);
        }

        private static OutputLine AppendReturning(RunJob job, string text, byte kind)
        {
            OutputLine line = new OutputLine { Text = text, Kind = kind };
            job.Lines.Add(line);
            if (job.Lines.Count > MaxBufferedLines)
            {
                job.Lines.RemoveAt(0);
            }
            return line;
        }

        private static string Sanitize(string text)
        {
            if (text.IndexOf('\x1b') >= 0 || text.IndexOf('\x07') >= 0)
            {
                text = AnsiPattern.Replace(text, string.Empty);
            }
            if (text.IndexOf('\t') >= 0)
            {
                text = text.Replace("\t", "    ");
            }
            return text;
        }

        private static void SignalProcessTree(int rootPid, string signal)
        {
            List<int> order = new List<int> { rootPid };
            for (int index = 0; index < order.Count; index++)
            {
                foreach (int child in ChildProcessIds(order[index]))
                {
                    if (!order.Contains(child))
                    {
                        order.Add(child);
                    }
                }
            }
            for (int i = order.Count - 1; i >= 0; i--)
            {
                try
                {
                    using Process kill = Process.Start(new ProcessStartInfo
                    {
                        FileName = "/bin/kill",
                        Arguments = $"-{signal} {order[i]}",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardError = true
                    });
                    kill?.WaitForExit(1000);
                }
                catch
                {
                    // Process may already be gone.
                }
            }
        }

        private static int[] ChildProcessIds(int parent)
        {
            try
            {
                using Process pgrep = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/pgrep",
                    Arguments = $"-P {parent}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                });
                string output = pgrep.StandardOutput.ReadToEnd();
                pgrep.WaitForExit(1000);
                List<int> children = new List<int>();
                foreach (string line in output.Split('\n'))
                {
                    if (int.TryParse(line.Trim(), out int pid))
                    {
                        children.Add(pid);
                    }
                }
                return children.ToArray();
            }
            catch
            {
                return Array.Empty<int>();
            }
        }

        private static string BuildArgumentLine(string[] arguments)
        {
            StringBuilder argumentLine = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (argumentLine.Length > 0)
                {
                    argumentLine.Append(' ');
                }
                argumentLine.Append(Quote(argument));
            }
            return argumentLine.ToString();
        }

        private static string Quote(string argument)
        {
            if (argument.Length > 0
                && argument.IndexOfAny(new[] { ' ', '"', '\\', '\'' }) < 0)
            {
                return argument;
            }
            return "\"" + argument.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
