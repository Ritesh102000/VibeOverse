using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    public static class CodeFactoryFocusedTestRunner
    {
        private static TestRunnerApi runner;
        private static Callbacks callbacks;

        [MenuItem("OBLITERATUS AI/Code Factory/Run Focused EditMode Tests")]
        public static void Run()
        {
            if (runner != null)
            {
                Debug.LogWarning("CodeFactory focused tests are already running.");
                return;
            }

            runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            callbacks = new Callbacks();
            runner.RegisterCallbacks(callbacks);
            runner.Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
                testNames = new[] { "ObliteratusAI.Tests.CodeFactoryContractTests" }
            }));
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                Debug.Log("CodeFactory focused EditMode tests started.");
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Debug.Log($"CodeFactory focused EditMode tests finished: " +
                          $"passed={result.PassCount}, failed={result.FailCount}, skipped={result.SkipCount}.");
                runner.UnregisterCallbacks(this);
                Object.DestroyImmediate(runner);
                runner = null;
                callbacks = null;
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.FailCount > 0)
                {
                    Debug.LogError($"CodeFactory test failed: {result.Name}\n{result.Message}\n{result.StackTrace}");
                }
            }
        }
    }
}
