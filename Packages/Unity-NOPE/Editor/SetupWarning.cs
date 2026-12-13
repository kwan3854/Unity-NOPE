using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace NOPE.Editor
{
    /// <summary>
    /// Logs <see cref="SetupCheck"/>'s warning once, after each domain reload and after a change of the active build
    /// target (#104). Editor only: nothing of it reaches a player.
    /// </summary>
    /// <remarks>
    /// A change of the active build target recompiles the scripts (the platform's UNITY_* symbols change), so the
    /// check that follows the reload reads the new target. The callback itself only re-arms the warning: the symbols
    /// this assembly was compiled with still belong to the previous target while it runs.
    /// <para>
    /// A setup helper must never break a domain reload: <see cref="Run"/> catches everything, and an unexpected
    /// failure is at most one warning that names NOPE, once per editor session. The build targets come from
    /// <see cref="NamedBuildTarget"/>'s own fields, never from <see cref="NamedBuildTarget.FromBuildTargetGroup"/>,
    /// which throws for every retired <see cref="BuildTargetGroup"/>.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    internal sealed class SetupWarning : IActiveBuildTargetChanged
    {
        // The warning last logged in this editor session: a reload logs it again only when it changed.
        private const string Logged = "NOPE.Editor.SetupWarning.Logged";

        /// <summary>Where the editor session keeps the warning last logged. Tests swap it for their own.</summary>
        internal static SetupCheck.ILogState State = new Session();

        /// <summary>Where a warning goes. Tests swap it for their own.</summary>
        internal static Action<string> Log = message => Debug.LogWarning(message);

        /// <summary>The check itself: the warning for the project as it is, or null. Tests swap it for their own.</summary>
        internal static Func<string> Check = ReadProject;

        static SetupWarning()
        {
            EditorApplication.delayCall += Run;
        }

        public int callbackOrder => 0;

        public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget)
        {
            try
            {
                State.Logged = null;
            }
            catch (Exception)
            {
                // Nothing to re-arm: the next reload logs the warning or not, as the session state allows.
            }
        }

        internal static void Run()
        {
            try
            {
#if NOPE_NO_SETUP_WARNING
                // Turned off: no scan, and a warning logged before the opt-out may be logged again once it is gone.
                SetupCheck.Report(null, State, Log);
#else
                SetupCheck.Report(Check(), State, Log);
#endif
            }
            catch (Exception e)
            {
                try
                {
                    SetupCheck.Report(SetupCheck.Failure(e), State, Log);
                }
                catch (Exception)
                {
                    // Even the report failed: a setup helper stays silent rather than break the reload.
                }
            }
        }

        private static string ReadProject()
        {
            var targets = Targets();
            var active = ActiveTarget(targets);
            // No named build target for the active one (NamedBuildTarget.Unknown, BuildTarget.NoTarget): nothing to check.
            if (string.IsNullOrEmpty(active.TargetName)) return null;
            return SetupCheck.Warning(UniTaskInstalled(), DefinesPerTarget(targets, active), active.TargetName);
        }

        private static NamedBuildTarget ActiveTarget(IReadOnlyList<NamedBuildTarget> targets)
        {
            var group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            if (group == BuildTargetGroup.Unknown) return default;
            if (group == BuildTargetGroup.Standalone && EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server)
            {
                return NamedBuildTarget.Server;
            }

            // Server shares Standalone's group and is chosen above.
            var named = targets.FirstOrDefault(target => target.TargetName != NamedBuildTarget.Server.TargetName && target.ToBuildTargetGroup() == group);
            if (!string.IsNullOrEmpty(named.TargetName)) return named;

            // A platform without a field of its own (GameCoreXboxSeries and GameCoreXboxOne; PS5 on 2022.3). The active
            // group is one this Editor builds for, never a retired one, so FromBuildTargetGroup has a name for it.
            return NamedBuildTarget.FromBuildTargetGroup(group);
        }

        /// <summary>
        /// The Player Settings symbols of every build target. The active target's entry also holds the symbols this
        /// assembly was compiled with, which come from the same project settings and from what else defines symbols
        /// for every assembly (a csc.rsp, a build profile).
        /// </summary>
        private static Dictionary<string, IReadOnlyCollection<string>> DefinesPerTarget(IReadOnlyList<NamedBuildTarget> targets, NamedBuildTarget active)
        {
            var defines = new Dictionary<string, IReadOnlyCollection<string>>();
            foreach (var target in targets)
            {
                defines[target.TargetName] = SetupCheck.Symbols(PlayerSettings.GetScriptingDefineSymbols(target));
            }

            defines.TryGetValue(active.TargetName, out var own);
            defines[active.TargetName] = (own ?? new string[0]).Concat(CompiledSymbols()).Distinct().ToList();
            return defines;
        }

        /// <summary>
        /// Every named build target of this Editor: <see cref="NamedBuildTarget"/>'s public static fields, without the
        /// obsolete ones (Stadia, CloudRendering) and Unknown. Each Editor has the fields of its own platforms, so this
        /// list follows the Editor without a version check.
        /// </summary>
        internal static IReadOnlyList<NamedBuildTarget> Targets()
        {
            return typeof(NamedBuildTarget).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.FieldType == typeof(NamedBuildTarget) && !field.IsDefined(typeof(ObsoleteAttribute), false))
                .Select(field => (NamedBuildTarget)field.GetValue(null))
                .Where(target => !string.IsNullOrEmpty(target.TargetName))
                .GroupBy(target => target.TargetName)
                .Select(same => same.First())
                .ToList();
        }

        private static IEnumerable<string> CompiledSymbols()
        {
#if NOPE_UNITASK
            yield return SetupCheck.UniTask;
#endif
#if NOPE_AWAITABLE
            yield return SetupCheck.Awaitable;
#endif
#if NOPE_NO_SETUP_WARNING
            yield return SetupCheck.OptOut;
#endif
            yield break;
        }

        private static bool UniTaskInstalled()
        {
            // NOPE_UNITASK_INSTALLED comes from this assembly's versionDefines: com.cysharp.unitask 2.0.0 or later is a
            // package of the project. UniTask copied into Assets/ is not a package, and the check does not see it.
#if NOPE_UNITASK_INSTALLED
            return true;
#else
            return false;
#endif
        }

        /// <summary>The editor session's memory of the warning last logged (SessionState: it ends with the Editor).</summary>
        private sealed class Session : SetupCheck.ILogState
        {
            public string Logged
            {
                get
                {
                    var text = SessionState.GetString(SetupWarning.Logged, string.Empty);
                    return text.Length == 0 ? null : text;
                }
                set
                {
                    if (value == null) SessionState.EraseString(SetupWarning.Logged);
                    else SessionState.SetString(SetupWarning.Logged, value);
                }
            }
        }
    }
}
