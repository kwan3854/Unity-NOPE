using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(NOPE.Tests.Runner.StandaloneTestRunCallback))]

namespace NOPE.Tests.Runner
{
    public sealed class StandaloneTestRunCallback : ITestRunCallback
    {
        private const string ResultsArg = "-nopeTestResults";
        private const string NUnitEngineVersion = "3.5.0.0";
        private const string TimeFormat = "u";

        private ITest _rootTest;
        private string _resultsPath;

        public void RunStarted(ITest testsToRun)
        {
            if (Application.isEditor)
            {
                return;
            }

            if (_rootTest != null)
            {
                return;
            }

            _resultsPath = GetArgValue(ResultsArg);
            if (string.IsNullOrEmpty(_resultsPath))
            {
                return;
            }

            _rootTest = testsToRun;

            string backend =
#if ENABLE_IL2CPP
                "IL2CPP";
#elif ENABLE_CORECLR
                "CoreCLR";
#elif ENABLE_MONO
                "Mono";
#else
                "Unknown";
#endif

            Console.WriteLine(
                $"[NOPE-TEST] RuntimeInfo: Unity={Application.unityVersion} Platform={Application.platform} " +
                $"Backend={backend} Framework=\"{RuntimeInformation.FrameworkDescription}\" " +
                $"CLR={Environment.Version} Arch={RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine($"[NOPE-TEST] RunStarted: TestCases={testsToRun.TestCaseCount}");
        }

        public void TestStarted(ITest test)
        {
        }

        public void TestFinished(ITestResult result)
        {
            if (Application.isEditor || string.IsNullOrEmpty(_resultsPath))
            {
                return;
            }

            if (result.HasChildren)
            {
                return;
            }

            if (result.ResultState.Status == TestStatus.Failed)
            {
                Console.WriteLine($"[NOPE-TEST] FAIL: {result.FullName}");
                if (!string.IsNullOrEmpty(result.Message))
                {
                    Console.WriteLine($"  Message: {result.Message}");
                }
                if (!string.IsNullOrEmpty(result.StackTrace))
                {
                    Console.WriteLine($"  StackTrace: {result.StackTrace}");
                }
            }
        }

        public void RunFinished(ITestResult testResults)
        {
            if (Application.isEditor || string.IsNullOrEmpty(_resultsPath))
            {
                return;
            }

            if (testResults.Test != _rootTest)
            {
                return;
            }

            int total = testResults.PassCount + testResults.FailCount + testResults.SkipCount + testResults.InconclusiveCount;

            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(_resultsPath));
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                using (var writer = XmlWriter.Create(_resultsPath, new XmlWriterSettings { Indent = true }))
                {
                    var testRunNode = new TNode("test-run");
                    testRunNode.AddAttribute("id", "2");
                    testRunNode.AddAttribute("testcasecount", total.ToString());
                    testRunNode.AddAttribute("result", testResults.ResultState.Status.ToString());
                    testRunNode.AddAttribute("total", total.ToString());
                    testRunNode.AddAttribute("passed", testResults.PassCount.ToString());
                    testRunNode.AddAttribute("failed", testResults.FailCount.ToString());
                    testRunNode.AddAttribute("inconclusive", testResults.InconclusiveCount.ToString());
                    testRunNode.AddAttribute("skipped", testResults.SkipCount.ToString());
                    testRunNode.AddAttribute("asserts", testResults.AssertCount.ToString());
                    testRunNode.AddAttribute("engine-version", NUnitEngineVersion);
                    testRunNode.AddAttribute("clr-version", Environment.Version.ToString());
                    testRunNode.AddAttribute("start-time", testResults.StartTime.ToString(TimeFormat));
                    testRunNode.AddAttribute("end-time", testResults.EndTime.ToString(TimeFormat));
                    testRunNode.AddAttribute("duration", testResults.Duration.ToString(System.Globalization.CultureInfo.InvariantCulture));

                    testRunNode.ChildNodes.Add(testResults.ToXml(true));
                    testRunNode.WriteTo(writer);
                    writer.Flush();
                }

                Console.WriteLine(
                    $"[NOPE-TEST] RunFinished: Result={testResults.ResultState.Status} " +
                    $"Total={total} Passed={testResults.PassCount} Failed={testResults.FailCount} " +
                    $"Skipped={testResults.SkipCount} Inconclusive={testResults.InconclusiveCount} " +
                    $"Duration={testResults.Duration:F3}s XML={_resultsPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NOPE-TEST] ERROR writing results XML: {ex}");
                Application.Quit(3);
                return;
            }

            if (total == 0)
            {
                Console.WriteLine("[NOPE-TEST] ERROR: 0 tests executed.");
                Application.Quit(3);
                return;
            }

            int exitCode = (testResults.FailCount > 0 || testResults.ResultState.Status == TestStatus.Failed) ? 2 : 0;
            Application.Quit(exitCode);
        }

        private static string GetArgValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
