using System.Collections.Generic;
using System.Linq;
using NOPE.Editor;
using NUnit.Framework;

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
            Assert.That(SetupCheck.Symbols(""), Is.Empty);
            Assert.That(SetupCheck.Symbols(null), Is.Empty);
        }
    }
}
