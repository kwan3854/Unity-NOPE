using System;
using System.Collections.Generic;
using System.Linq;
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
    /// </remarks>
    [InitializeOnLoad]
    internal sealed class SetupWarning : IActiveBuildTargetChanged
    {
        // The warning last logged in this editor session: a reload logs it again only when it changed.
        private const string Logged = "NOPE.Editor.SetupWarning.Logged";

        static SetupWarning()
        {
            EditorApplication.delayCall += Run;
        }

        public int callbackOrder => 0;

        public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget)
        {
            SessionState.EraseString(Logged);
        }

        private static void Run()
        {
            var active = ActiveTarget();
            var warning = SetupCheck.Warning(UniTaskInstalled(), DefinesPerTarget(active), active.TargetName);
            if (warning == null)
            {
                SessionState.EraseString(Logged);
                return;
            }

            if (SessionState.GetString(Logged, string.Empty) == warning) return;
            SessionState.SetString(Logged, warning);
            Debug.LogWarning(warning);
        }

        private static NamedBuildTarget ActiveTarget()
        {
            var group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            return group == BuildTargetGroup.Standalone && EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server
                ? NamedBuildTarget.Server
                : NamedBuildTarget.FromBuildTargetGroup(group);
        }

        /// <summary>
        /// The Player Settings symbols of every build target. The active target's entry also holds the symbols this
        /// assembly was compiled with, which come from the same project settings and from what else defines symbols
        /// for every assembly (a csc.rsp, a build profile).
        /// </summary>
        private static Dictionary<string, IReadOnlyCollection<string>> DefinesPerTarget(NamedBuildTarget active)
        {
            var defines = new Dictionary<string, IReadOnlyCollection<string>>();
            foreach (var target in Targets().Concat(new[] { active }))
            {
                defines[target.TargetName] = SetupCheck.Symbols(PlayerSettings.GetScriptingDefineSymbols(target));
            }

            defines[active.TargetName] = defines[active.TargetName].Concat(CompiledSymbols()).Distinct().ToList();
            return defines;
        }

        private static IEnumerable<NamedBuildTarget> Targets()
        {
            var targets = new List<NamedBuildTarget> { NamedBuildTarget.Server };
            foreach (BuildTargetGroup group in Enum.GetValues(typeof(BuildTargetGroup)))
            {
                if (group == BuildTargetGroup.Unknown) continue;
                try
                {
                    targets.Add(NamedBuildTarget.FromBuildTargetGroup(group));
                }
                catch (ArgumentException)
                {
                    // A group with no named build target of its own, such as a retired platform.
                }
            }

            return targets.GroupBy(target => target.TargetName).Select(same => same.First());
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
    }
}
