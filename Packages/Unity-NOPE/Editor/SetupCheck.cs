using System.Collections.Generic;
using System.Linq;

namespace NOPE.Editor
{
    /// <summary>
    /// Decides whether the project's scripting define symbols leave NOPE without async overloads that the project
    /// probably wants (#104). It reads nothing itself: <see cref="SetupWarning"/> reads the project, calls
    /// <see cref="Warning"/> and logs the result.
    /// </summary>
    /// <remarks>
    /// NOPE stays opt-in in 1.x: the async overloads compile only with <c>NOPE_UNITASK</c> or <c>NOPE_AWAITABLE</c>,
    /// and an installed UniTask does not turn them on (docs/design/03-packaging-and-assemblies.md, K-1). The symbols
    /// are stored per build target, so they get lost on a target the project never set them for. This check names
    /// that early, in the editor, instead of at the next build.
    /// </remarks>
    internal static class SetupCheck
    {
        internal const string UniTask = "NOPE_UNITASK";
        internal const string Awaitable = "NOPE_AWAITABLE";

        /// <summary>The symbol that turns the check off.</summary>
        internal const string OptOut = "NOPE_NO_SETUP_WARNING";

        private const string Where = "Player Settings › Other Settings › Scripting Define Symbols";

        /// <summary>
        /// The warning for the active build target, or null when there is nothing to say.
        /// </summary>
        /// <param name="uniTaskInstalled">The package com.cysharp.unitask is in the project.</param>
        /// <param name="definesPerTarget">
        /// The scripting define symbols of each build target, by target name. The active target's entry holds the
        /// symbols it compiles with.
        /// </param>
        /// <param name="activeTarget">The name of the active build target.</param>
        internal static string Warning(bool uniTaskInstalled, IReadOnlyDictionary<string, IReadOnlyCollection<string>> definesPerTarget, string activeTarget)
        {
            var active = definesPerTarget.TryGetValue(activeTarget, out var symbols) ? symbols : new string[0];
            if (active.Contains(OptOut)) return null;

            // A backend symbol that other targets define and the active one does not: the per-target trap of K-1.
            var lost = new[] { UniTask, Awaitable }
                .Where(symbol => !active.Contains(symbol))
                .Select(symbol => (Symbol: symbol, Targets: TargetsWith(definesPerTarget, activeTarget, symbol)))
                .Where(found => found.Targets.Count > 0)
                .ToList();
            if (lost.Count > 0)
            {
                var defined = string.Join(" and ", lost.Select((found, i) => found.Symbol + (i == 0 ? " is defined for " : " for ") + string.Join(", ", found.Targets)));
                var overloads = string.Join(" and ", lost.Select(found => found.Symbol == UniTask ? "UniTask" : "Awaitable"));
                var add = lost.Count == 1 ? lost[0].Symbol : "the symbol you use";
                return "NOPE: " + defined + ", but not for the active build target, " + activeTarget + ", so NOPE's " + overloads
                       + " overloads are not compiled for " + activeTarget + ". Scripting define symbols are stored per build target: add "
                       + add + " for " + activeTarget + " in " + Where + ". If " + activeTarget + " is meant to go without, define "
                       + OptOut + " to turn this check off.";
            }

            if (uniTaskInstalled && !active.Contains(UniTask) && !active.Contains(Awaitable))
            {
                return "NOPE: UniTask (com.cysharp.unitask) is installed, but the active build target, " + activeTarget
                       + ", defines neither " + UniTask + " nor " + Awaitable + ", so NOPE is compiled without its async overloads. To use them, add "
                       + UniTask + " (or " + Awaitable + " on Unity 6 or later) in " + Where + ", for " + activeTarget
                       + " and for every other build target you ship: scripting define symbols are stored per build target. If NOPE's synchronous API is all you need, define "
                       + OptOut + " to turn this check off.";
            }

            return null;
        }

        /// <summary>
        /// The symbols of a list as Player Settings stores it: separated by semicolons, and also by commas or spaces,
        /// which Unity accepts too (its ScriptingDefinesHelper.DefineSeparators).
        /// </summary>
        internal static IReadOnlyCollection<string> Symbols(string defines)
        {
            return (defines ?? string.Empty).Split(Separators).Select(symbol => symbol.Trim()).Where(symbol => symbol.Length > 0).ToList();
        }

        private static readonly char[] Separators = { ';', ',', ' ' };

        /// <summary>What the editor session remembers of the warning: the text last logged, or null.</summary>
        internal interface ILogState
        {
            string Logged { get; set; }
        }

        /// <summary>
        /// Logs a warning once per editor session and text: the same warning after a reload is not logged again, a
        /// changed one is, and a project with nothing to say forgets the last one, so that it is logged again if it
        /// comes back. A change of the active build target re-arms it (the state forgets, SetupWarning).
        /// </summary>
        internal static void Report(string warning, ILogState state, System.Action<string> log)
        {
            if (warning == null)
            {
                state.Logged = null;
                return;
            }

            if (state.Logged == warning) return;
            state.Logged = warning;
            log(warning);
        }

        /// <summary>The one warning of a check that failed: it names NOPE and the failure, and how to turn it off.</summary>
        internal static string Failure(System.Exception e)
        {
            return "NOPE: the setup check of NOPE.Editor could not read the project's build settings and is skipped ("
                   + e.GetType().Name + ": " + e.Message + "). Define " + OptOut + " to turn the check off.";
        }

        private static List<string> TargetsWith(IReadOnlyDictionary<string, IReadOnlyCollection<string>> definesPerTarget, string activeTarget, string symbol)
        {
            return definesPerTarget
                .Where(pair => pair.Key != activeTarget && pair.Value.Contains(symbol))
                .Select(pair => pair.Key)
                .OrderBy(name => name, System.StringComparer.Ordinal)
                .ToList();
        }
    }
}
