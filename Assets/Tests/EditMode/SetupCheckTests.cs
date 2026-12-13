using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NOPE.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace NOPE.Tests.EditMode
{
    /// <summary>
    /// The decision of the setup warning of NOPE.Editor (#104): a pure function of whether UniTask is installed, the
    /// scripting define symbols of each build target and the active target. SetupWarning only reads the project and
    /// logs what it returns.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class SetupCheckTests
    {
        private const string Android = "Android";

        private static Dictionary<string, IReadOnlyCollection<string>> Targets(params (string Target, string Defines)[] targets)
        {
            return targets.ToDictionary(t => t.Target, t => SetupCheck.Symbols(t.Defines));
        }

        [Test]
        public void NothingInstalled_NothingDefined_SaysNothing()
        {
            Assert.That(SetupCheck.Warning(false, Targets(("Standalone", ""), (Android, "")), Android), Is.Null);
        }

        [Test]
        public void UniTaskInstalled_NoBackendForAnyTarget_SaysHowToTurnTheOverloadsOn()
        {
            var warning = SetupCheck.Warning(true, Targets(("Standalone", "SOMETHING_ELSE"), (Android, "")), Android);

            Assert.That(warning, Is.EqualTo(
                "NOPE: UniTask (com.cysharp.unitask) is installed, but the active build target, Android, defines neither NOPE_UNITASK nor "
                + "NOPE_AWAITABLE, so NOPE is compiled without its async overloads. To use them, add NOPE_UNITASK (or NOPE_AWAITABLE on "
                + "Unity 6 or later) in Player Settings › Other Settings › Scripting Define Symbols, for Android and for every other build "
                + "target you ship: scripting define symbols are stored per build target. If NOPE's synchronous API is all you need, define "
                + "NOPE_NO_SETUP_WARNING to turn this check off."));
        }

        [TestCase("NOPE_UNITASK")]
        [TestCase("NOPE_AWAITABLE")]
        [TestCase("NOPE_UNITASK;NOPE_AWAITABLE")]
        public void UniTaskInstalled_TheActiveTargetHasABackend_SaysNothing(string defines)
        {
            Assert.That(SetupCheck.Warning(true, Targets(("Standalone", defines), (Android, defines)), Android), Is.Null);
        }

        [Test]
        public void UniTaskDefinedForAnotherTarget_NotForTheActiveOne_NamesBoth_InstalledOrNot()
        {
            var expected = "NOPE: NOPE_UNITASK is defined for Standalone, but not for the active build target, Android, so NOPE's UniTask "
                           + "overloads are not compiled for Android. Scripting define symbols are stored per build target: add NOPE_UNITASK "
                           + "for Android in Player Settings › Other Settings › Scripting Define Symbols. If Android is meant to go without, "
                           + "define NOPE_NO_SETUP_WARNING to turn this check off.";
            var targets = Targets(("Standalone", "NOPE_UNITASK"), (Android, ""));

            Assert.That(SetupCheck.Warning(true, targets, Android), Is.EqualTo(expected));
            Assert.That(SetupCheck.Warning(false, targets, Android), Is.EqualTo(expected), "UniTask copied into Assets/ is not a package");
        }

        [Test]
        public void UniTaskDefinedForSeveralTargets_ListsThemInOrder()
        {
            var warning = SetupCheck.Warning(true, Targets(("iPhone", "NOPE_UNITASK"), ("Standalone", "A;NOPE_UNITASK"), ("WebGL", ""), (Android, "")), Android);

            Assert.That(warning, Does.StartWith("NOPE: NOPE_UNITASK is defined for Standalone, iPhone, but not for the active build target, Android,"));
        }

        [Test]
        public void TheActiveTargetChoseAwaitable_UniTaskElsewhere_StillWarnsAboutUniTask()
        {
            var warning = SetupCheck.Warning(true, Targets(("Standalone", "NOPE_UNITASK"), (Android, "NOPE_AWAITABLE")), Android);

            Assert.That(warning, Does.StartWith("NOPE: NOPE_UNITASK is defined for Standalone, but not for the active build target, Android, so NOPE's UniTask overloads"));
        }

        [Test]
        public void BothBackendsElsewhere_NeitherHere_NamesEachTarget()
        {
            var warning = SetupCheck.Warning(false, Targets(("Standalone", "NOPE_UNITASK"), ("iPhone", "NOPE_AWAITABLE"), (Android, "")), Android);

            Assert.That(warning, Does.StartWith(
                "NOPE: NOPE_UNITASK is defined for Standalone and NOPE_AWAITABLE for iPhone, but not for the active build target, Android, "
                + "so NOPE's UniTask and Awaitable overloads are not compiled for Android. Scripting define symbols are stored per build "
                + "target: add the symbol you use for Android"));
        }

        [Test]
        public void OptOut_OnTheActiveTarget_SilencesEveryCase()
        {
            Assert.That(SetupCheck.Warning(true, Targets(("Standalone", "NOPE_UNITASK"), (Android, "NOPE_NO_SETUP_WARNING")), Android), Is.Null);
            Assert.That(SetupCheck.Warning(true, Targets((Android, "NOPE_NO_SETUP_WARNING")), Android), Is.Null);
        }

        [Test]
        public void OptOut_OnlyOnAnotherTarget_DoesNotSilenceTheActiveOne()
        {
            Assert.That(SetupCheck.Warning(true, Targets(("Standalone", "NOPE_UNITASK;NOPE_NO_SETUP_WARNING"), (Android, "")), Android), Is.Not.Null);
        }

        [Test]
        public void ASymbolCountsOnlyWhenItMatchesExactly()
        {
            var targets = Targets(("Standalone", "NOPE_UNITASK_EXTRA;nope_unitask"), (Android, "NOPE_UNITASKS"));

            Assert.That(SetupCheck.Warning(false, targets, Android), Is.Null);
            Assert.That(SetupCheck.Warning(true, targets, Android), Does.Contain("defines neither NOPE_UNITASK nor NOPE_AWAITABLE"));
        }

        [Test]
        public void AnActiveTargetWithoutAnEntry_HasNoSymbols()
        {
            Assert.That(SetupCheck.Warning(true, Targets(), "Server"), Does.Contain("the active build target, Server, defines neither"));
            Assert.That(SetupCheck.Warning(false, Targets(("Standalone", "NOPE_UNITASK")), "Server"),
                Does.StartWith("NOPE: NOPE_UNITASK is defined for Standalone, but not for the active build target, Server,"));
        }

        [Test]
        public void Symbols_SplitsPlayerSettingsText()
        {
            Assert.That(SetupCheck.Symbols(" NOPE_UNITASK ; ;A;"), Is.EqualTo(new[] { "NOPE_UNITASK", "A" }));
            Assert.That(SetupCheck.Symbols("A,NOPE_UNITASK B;C"), Is.EqualTo(new[] { "A", "NOPE_UNITASK", "B", "C" }), "Unity also separates by , and space");
            Assert.That(SetupCheck.Symbols(""), Is.Empty);
            Assert.That(SetupCheck.Symbols(null), Is.Empty);
        }

        // The editor session's memory of the warning, as SetupWarning keeps it in SessionState.
        private sealed class Remembered : SetupCheck.ILogState
        {
            public string Logged { get; set; }
        }

        [Test]
        public void Report_TheSameWarningAgain_IsNotLoggedAgain()
        {
            var state = new Remembered();
            var log = new List<string>();

            SetupCheck.Report("a", state, log.Add);
            SetupCheck.Report("a", state, log.Add);

            Assert.That(log, Is.EqualTo(new[] { "a" }));
            Assert.That(state.Logged, Is.EqualTo("a"));
        }

        [Test]
        public void Report_AChangedWarning_IsLoggedAgain()
        {
            var state = new Remembered();
            var log = new List<string>();

            SetupCheck.Report("a", state, log.Add);
            SetupCheck.Report("b", state, log.Add);
            SetupCheck.Report("a", state, log.Add);

            Assert.That(log, Is.EqualTo(new[] { "a", "b", "a" }));
        }

        [Test]
        public void Report_NothingToSay_ForgetsTheLastWarning_SoThatItIsLoggedWhenItComesBack()
        {
            var state = new Remembered();
            var log = new List<string>();

            SetupCheck.Report("a", state, log.Add);
            SetupCheck.Report(null, state, log.Add);
            Assert.That(state.Logged, Is.Null);
            SetupCheck.Report("a", state, log.Add);

            Assert.That(log, Is.EqualTo(new[] { "a", "a" }));
        }

        [Test]
        public void ChangingTheActiveBuildTarget_RearmsTheWarning()
        {
            var saved = SetupWarning.State;
            var state = new Remembered();
            var log = new List<string>();
            try
            {
                SetupWarning.State = state;
                SetupCheck.Report("a", state, log.Add);

                ((IActiveBuildTargetChanged)new SetupWarning()).OnActiveBuildTargetChanged(BuildTarget.StandaloneWindows64, BuildTarget.Android);
                Assert.That(state.Logged, Is.Null);
                SetupCheck.Report("a", state, log.Add);

                Assert.That(log, Is.EqualTo(new[] { "a", "a" }));
            }
            finally
            {
                SetupWarning.State = saved;
            }
        }

        [Test]
        public void ACheckThatThrows_NeverThrowsIntoTheReload_AndWarnsOnceNamingNOPE()
        {
            var (state, log, check) = (SetupWarning.State, SetupWarning.Log, SetupWarning.Check);
            var logged = new List<string>();
            try
            {
                SetupWarning.State = new Remembered();
                SetupWarning.Log = logged.Add;
                SetupWarning.Check = () => throw new ArgumentException("no such build target");

                Assert.DoesNotThrow(SetupWarning.Run);
                Assert.DoesNotThrow(SetupWarning.Run);
                // Forgotten, so that the report calls the log again, and the log itself throws.
                SetupWarning.State.Logged = null;
                SetupWarning.Log = _ => throw new InvalidOperationException("the console is gone");
                Assert.DoesNotThrow(SetupWarning.Run);

                Assert.That(logged, Is.EqualTo(new[]
                {
                    "NOPE: the setup check of NOPE.Editor could not read the project's build settings and is skipped "
                    + "(ArgumentException: no such build target). Define NOPE_NO_SETUP_WARNING to turn the check off.",
                }));
            }
            finally
            {
                (SetupWarning.State, SetupWarning.Log, SetupWarning.Check) = (state, log, check);
            }
        }

        [Test]
        public void TheBuildTargets_AreTheEditorsNamedTargets_WithoutObsoleteOrUnknown()
        {
            var names = SetupWarning.Targets().Select(target => target.TargetName).ToList();
            // What is obsolete depends on the Editor (Stadia is from 2023.1, not on 2022.3): read this one's fields.
            var fields = typeof(NamedBuildTarget).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.FieldType == typeof(NamedBuildTarget))
                .Select(field => (Obsolete: field.IsDefined(typeof(ObsoleteAttribute), false), Name: ((NamedBuildTarget)field.GetValue(null)).TargetName))
                .ToList();
            var current = fields.Where(field => !field.Obsolete && !string.IsNullOrEmpty(field.Name)).Select(field => field.Name).Distinct().ToList();

            Assert.That(names, Is.EquivalentTo(current));
            Assert.That(names, Is.Unique);
            Assert.That(names, Does.Contain(NamedBuildTarget.Standalone.TargetName));
            Assert.That(names, Does.Contain(NamedBuildTarget.Server.TargetName));
            Assert.That(names, Does.Contain(NamedBuildTarget.Android.TargetName));
            Assert.That(names, Does.Not.Contain(string.Empty));
            foreach (var obsolete in fields.Where(field => field.Obsolete).Select(field => field.Name).Except(current))
            {
                Assert.That(names, Does.Not.Contain(obsolete));
            }
        }

        [Test]
        public void TheCheckReadsEveryTargetOfThisEditor_WithoutAnException()
        {
            // The check itself, on this Editor's targets and this project's settings: an exception would leave it (Run
            // catches it, the check does not), so each Unity version of the CI runs it on its own targets.
            Assert.DoesNotThrow(() => SetupWarning.Check());
        }
    }
}
