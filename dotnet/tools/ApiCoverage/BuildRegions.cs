using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// The build region of each line of a runtime source file: <see cref="None"/> (always compiled),
    /// <see cref="UniTask"/> (inside <c>#if NOPE_UNITASK</c>), <see cref="Awaitable"/> (inside
    /// <c>#if NOPE_AWAITABLE</c>), or <see cref="Unity"/> (inside <c>#if UNITY_5_3_OR_NEWER</c>). The
    /// runtime uses only these conditions, without <c>#else</c> and without nesting; anything else is
    /// rejected, so that a new kind of region cannot be counted under a wrong name.
    /// <see cref="Unity"/> regions are further restricted to <see cref="UnityRegionAllowedFiles"/> and
    /// may not declare <c>public</c> types or members because .NET API, coverage, and mutation gates do
    /// not compile <c>UNITY_5_3_OR_NEWER</c>.
    /// </summary>
    internal static class BuildRegions
    {
        public const string None = "none";
        public const string UniTask = "NOPE_UNITASK";
        public const string Awaitable = "NOPE_AWAITABLE";
        public const string Unity = "UNITY_5_3_OR_NEWER";

        public static readonly IReadOnlyList<string> All = new[] { None, UniTask, Awaitable, Unity };

        /// <summary>
        /// Runtime source files (relative to <c>Packages/Unity-NOPE/Runtime/Core/</c>) that are allowed
        /// to contain internal <c>#if UNITY_5_3_OR_NEWER</c> blocks verified by Unity CI instead of .NET.
        /// </summary>
        public static readonly IReadOnlyList<string> UnityRegionAllowedFiles = new[]
        {
            "Maybe/Maybe.Alive.cs",
            "Maybe/MaybeAliveExtensions.cs",
        };

        private static readonly Regex PublicModifier = new Regex(@"\bpublic\b", RegexOptions.Compiled);

        /// <summary>The region of every line; index 0 is line 1. A directive line belongs to the region it opens or closes.</summary>
        public static string[] OfLines(string source, string name)
        {
            var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var regions = new string[lines.Length];
            var current = None;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("#if", StringComparison.Ordinal) && (line.Length == 3 || char.IsWhiteSpace(line[3])))
                {
                    if (current != None) throw Unsupported(name, i, "a nested #if");
                    var condition = WithoutComment(line.Substring(3));
                    if (condition == Unity && !IsUnityRegionAllowed(name))
                    {
                        throw Unsupported(
                            name,
                            i,
                            "the condition '" + Unity + "' in an unlisted file (allowed: " + string.Join(", ", UnityRegionAllowedFiles) + ")");
                    }

                    current = condition switch
                    {
                        UniTask => UniTask,
                        Awaitable => Awaitable,
                        Unity => Unity,
                        _ => throw Unsupported(name, i, "the condition '" + condition + "'"),
                    };
                    regions[i] = current;
                }
                else if (line.StartsWith("#endif", StringComparison.Ordinal))
                {
                    if (current == None) throw Unsupported(name, i, "an #endif without #if");
                    regions[i] = current;
                    current = None;
                }
                else if (line.StartsWith("#else", StringComparison.Ordinal) || line.StartsWith("#elif", StringComparison.Ordinal))
                {
                    throw Unsupported(name, i, "#else / #elif");
                }
                else
                {
                    if (current == Unity && PublicModifier.IsMatch(WithoutComment(line)))
                    {
                        throw new NotSupportedException(
                            name + "(" + (i + 1) + "): a public declaration inside #if " + Unity
                            + " is not allowed because .NET API, coverage, and mutation gates do not compile " + Unity + ".");
                    }

                    regions[i] = current;
                }
            }

            if (current != None) throw Unsupported(name, lines.Length - 1, "an #if without #endif");
            return regions;
        }

        internal static bool IsUnityRegionAllowed(string name)
        {
            var normalized = (name ?? string.Empty).Replace('\\', '/');
            for (var i = 0; i < UnityRegionAllowedFiles.Count; i++)
            {
                var allowed = UnityRegionAllowedFiles[i];
                if (string.Equals(normalized, allowed, StringComparison.Ordinal)
                    || normalized.EndsWith("/" + allowed, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string WithoutComment(string text)
        {
            var comment = text.IndexOf("//", StringComparison.Ordinal);
            return (comment < 0 ? text : text.Substring(0, comment)).Trim();
        }

        private static NotSupportedException Unsupported(string name, int index, string what)
        {
            return new NotSupportedException(
                name + "(" + (index + 1) + "): " + what + " is not a build region this tool knows. "
                + "Known: #if NOPE_UNITASK, #if NOPE_AWAITABLE and #if UNITY_5_3_OR_NEWER (allowlisted files only), not nested, without #else. Extend BuildRegions first.");
        }
    }
}
