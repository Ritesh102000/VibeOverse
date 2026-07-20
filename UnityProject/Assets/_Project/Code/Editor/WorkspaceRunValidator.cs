using System.Threading;
using ObliteratusAI.Workspace;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Deterministic edit-mode checks for the workspace process runner
    /// using only system binaries (/bin/echo, /bin/zsh), so no language
    /// toolchains are required: streaming, exit codes, two-stage
    /// chaining, failed-stage skipping, and kill.
    /// </summary>
    internal static class WorkspaceRunValidator
    {
        private const float TimeoutSeconds = 20f;

        [MenuItem("OBLITERATUS AI/Validation/Run Workspace Process Test")]
        public static void RunFromMenu()
        {
            bool passed = Validate(out string message);
            if (passed)
            {
                Debug.Log($"Workspace process test passed: {message}");
            }
            else
            {
                Debug.LogError($"Workspace process test failed: {message}");
            }
        }

        internal static bool Validate(out string message)
        {
            if (Application.platform != RuntimePlatform.OSXEditor)
            {
                message = "skipped (macOS-only fixtures)";
                return true;
            }

            string workingDirectory = Application.temporaryCachePath;

            // 1. Single stage: echo streams stdout and exits 0.
            WorkspaceProcessRunner runner = new WorkspaceProcessRunner();
            string error = runner.Start(
                "echo", "/bin/echo", new[] { "hello-workspace" }, workingDirectory);
            if (error != null || !AwaitExit(runner))
            {
                message = $"single-stage start/exit failed: {error ?? "timeout"}";
                return false;
            }
            RunJob job = runner.ActiveOrLast;
            if (job.State != RunJob.StateDone
                || job.ExitCode != 0
                || !HasLine(job, "hello-workspace", OutputLine.KindStdout))
            {
                message = $"single-stage result wrong: state={job.State}, "
                    + $"exit={job.ExitCode}.";
                return false;
            }

            // 2. Two-stage chain: both stages run under one job.
            error = runner.Start(
                "chain",
                new[]
                {
                    Stage("/bin/zsh", "-c", "echo stage-one"),
                    Stage("/bin/zsh", "-c", "echo stage-two")
                },
                workingDirectory);
            if (error != null || !AwaitExit(runner))
            {
                message = $"chain start/exit failed: {error ?? "timeout"}";
                return false;
            }
            job = runner.ActiveOrLast;
            if (job.State != RunJob.StateDone
                || !HasLine(job, "stage-one", OutputLine.KindStdout)
                || !HasLine(job, "stage-two", OutputLine.KindStdout))
            {
                message = "chained stages did not both run.";
                return false;
            }

            // 3. Failing first stage skips the second.
            error = runner.Start(
                "failing-chain",
                new[]
                {
                    Stage("/bin/zsh", "-c", "exit 3"),
                    Stage("/bin/echo", "must-not-run")
                },
                workingDirectory);
            if (error != null || !AwaitExit(runner))
            {
                message = $"failing-chain start/exit failed: {error ?? "timeout"}";
                return false;
            }
            job = runner.ActiveOrLast;
            if (job.State != RunJob.StateFailed
                || job.ExitCode != 3
                || HasLine(job, "must-not-run", OutputLine.KindStdout)
                || !HasLine(job, "stage failed — remaining stages skipped",
                    OutputLine.KindSystem))
            {
                message = $"failed stage did not skip the rest: state={job.State}, "
                    + $"exit={job.ExitCode}.";
                return false;
            }

            // 4. stdin round-trip: cat echoes what we send, EOF ends it.
            error = runner.Start("cat", "/bin/cat", new string[0], workingDirectory);
            if (error != null)
            {
                message = $"cat start failed: {error}";
                return false;
            }
            runner.SendInput("ping-workspace-42");
            float echoDeadline = Time.realtimeSinceStartup + 5f;
            bool echoed = false;
            while (Time.realtimeSinceStartup < echoDeadline && !echoed)
            {
                runner.Drain();
                echoed = HasLine(runner.ActiveOrLast, "ping-workspace-42",
                    OutputLine.KindStdout);
                Thread.Sleep(20);
            }
            runner.CloseInput();
            if (!AwaitExit(runner))
            {
                message = "cat did not exit after stdin close.";
                return false;
            }
            job = runner.ActiveOrLast;
            if (!echoed || job.State != RunJob.StateDone)
            {
                message = $"stdin round-trip failed: echoed={echoed}, "
                    + $"state={job.State}.";
                return false;
            }

            // 5. Partial output: a prompt with no trailing newline must
            // become visible while the process is still running.
            error = runner.Start(
                "prompt",
                new[] { Stage("/bin/zsh", "-c", "printf waiting-prompt; sleep 4") },
                workingDirectory);
            if (error != null)
            {
                message = $"prompt start failed: {error}";
                return false;
            }
            float promptDeadline = Time.realtimeSinceStartup + 3f;
            bool promptSeen = false;
            while (Time.realtimeSinceStartup < promptDeadline && !promptSeen)
            {
                runner.Drain();
                promptSeen = runner.IsRunning
                    && HasLine(runner.ActiveOrLast, "waiting-prompt",
                        OutputLine.KindStdout);
                Thread.Sleep(20);
            }
            runner.Kill();
            if (!promptSeen)
            {
                message = "partial (no-newline) output never became visible.";
                return false;
            }

            // 6. Kill reaps descendants, not just the direct child.
            error = runner.Start(
                "descendants",
                new[] { Stage("/bin/zsh", "-c", "sleep 31417 & wait") },
                workingDirectory);
            if (error != null)
            {
                message = $"descendants start failed: {error}";
                return false;
            }
            Thread.Sleep(500);
            runner.Drain();
            runner.Kill();
            Thread.Sleep(300);
            using (var check = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "/usr/bin/pgrep",
                    Arguments = "-f \"sleep 31417\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }))
            {
                string survivors = check.StandardOutput.ReadToEnd().Trim();
                check.WaitForExit(2000);
                if (survivors.Length > 0)
                {
                    message = $"kill orphaned descendants (pids: {survivors}).";
                    return false;
                }
            }

            // 7. Kill ends a long-running process and clears queued stages.
            error = runner.Start(
                "killable",
                new[]
                {
                    Stage("/bin/zsh", "-c", "sleep 30"),
                    Stage("/bin/echo", "after-kill")
                },
                workingDirectory);
            if (error != null)
            {
                message = $"killable start failed: {error}";
                return false;
            }
            Thread.Sleep(300);
            runner.Drain();
            runner.Kill();
            job = runner.ActiveOrLast;
            if (runner.IsRunning
                || job.State != RunJob.StateKilled
                || HasLine(job, "after-kill", OutputLine.KindStdout))
            {
                message = $"kill did not stop the job cleanly: state={job.State}.";
                return false;
            }

            message = "single-stage echo, two-stage chain, fail-skip, stdin "
                + "round-trip, partial-line flush, descendant reaping, and "
                + "kill all behaved.";
            return true;
        }

        private static ProcessStage Stage(string executable, params string[] arguments)
        {
            return new ProcessStage { Executable = executable, Arguments = arguments };
        }

        private static bool AwaitExit(WorkspaceProcessRunner runner)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (runner.IsRunning)
            {
                runner.Drain();
                if (Time.realtimeSinceStartup > deadline)
                {
                    runner.Kill();
                    return false;
                }
                Thread.Sleep(20);
            }
            return true;
        }

        private static bool HasLine(RunJob job, string text, byte kind)
        {
            foreach (OutputLine line in job.Lines)
            {
                if (line.Kind == kind && line.Text == text)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
