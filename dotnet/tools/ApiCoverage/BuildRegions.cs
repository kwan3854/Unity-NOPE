using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// The build region of each line of a runtime source file: <see cref="None"/> (always compiled),
    /// <see cref="UniTask"/> (inside <c>#if NOPE_UNITASK</c>), <see cref="Awaitable"/> (inside
    /// <c>#if NOPE_AWAITABLE</c>), or <see cref="Unity"/> (inside <c>#if UNITY_5_3_OR_NEWER</c>). The Unity
    /// adapters (#147) add the conditions of Unity's built-in modules, which every measured build defines:
    /// <c>#if NOPE_WEBREQUEST_SUPPORT</c> and <c>#if NOPE_JSONSERIALIZE_SUPPORT</c> are in the region none, and
    /// <c>#if NOPE_WEBREQUEST_SUPPORT &amp;&amp; NOPE_UNITASK</c> / <c>&amp;&amp; NOPE_AWAITABLE</c> in the flavor's region.
    /// Only the conditions in <see cref="Conditions"/> are known, without <c>#else</c> and without nesting;
    /// anything else is rejected, so that a new kind of region cannot be counted under a wrong name. The two
    /// exceptions are <see cref="SyncFastPath"/>, the condition of #82's synchronous fast path, and
    /// <see cref="StateRead"/>, the condition of #197's state read.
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
        /// The condition of #82's synchronous fast path: Unity's Mono and IL2CPP, and the .NET build that coverage and
        /// mutation testing measure (NOPE_SYNC_FAST_PATH). It is not a region of its own. It may only be nested
        /// directly in <c>#if NOPE_UNITASK</c> (that condition itself, not one that includes it), once, with at most one
        /// <c>#else</c> (the entry as CoreCLR compiles it), and the lines of both branches are in the enclosing region.
        /// The measured build compiles the first branch only, so the second may hold nothing but the async signature of
        /// the method whose body follows the <c>#endif</c>: a line there with <c>{</c>, <c>}</c>, <c>;</c> or
        /// <c>=&gt;</c> is refused, as code that coverage, mutation testing and the API gate would never see.
        /// </summary>
        public const string SyncFastPath = "ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH";

        /// <summary>
        /// The condition of #197's state read in the synchronous <c>Ensure</c>, <c>Map</c>, <c>Bind</c> and <c>Match</c>:
        /// Unity's Mono and IL2CPP read <c>IsSuccess</c> of the parameter, and the <c>#else</c> branch, which CoreCLR and
        /// the measured .NET build compile, reads it from a copy. It is not a region of its own. It may only stand at the
        /// top level (not inside another <c>#if</c>), with exactly one <c>#else</c>, and the lines of both branches are in
        /// the region none. The measured build compiles the <c>#else</c> branch only, so the first may hold nothing but the
        /// header of the <c>if</c> whose body follows the <c>#endif</c>: a line there with <c>{</c>, <c>}</c>, <c>;</c> or
        /// <c>=&gt;</c> is refused, as code that coverage, mutation testing and the API gate would never see.
        /// </summary>
        public const string StateRead = "ENABLE_MONO || ENABLE_IL2CPP";

        /// <summary>Every known <c>#if</c> condition and the region of the lines it encloses.</summary>
        public static readonly IReadOnlyDictionary<string, string> Conditions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [UniTask] = UniTask,
            [Awaitable] = Awaitable,
            [Unity] = Unity,
            ["NOPE_WEBREQUEST_SUPPORT"] = None,
            ["NOPE_JSONSERIALIZE_SUPPORT"] = None,
            ["NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK"] = UniTask,
            ["NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE"] = Awaitable,
        };

        /// <summary>
        /// Runtime source files (relative to <c>Packages/Unity-NOPE/Runtime/Core/</c>) that are allowed
        /// to contain internal <c>#if UNITY_5_3_OR_NEWER</c> blocks verified by Unity CI instead of .NET.
        /// </summary>
        public static readonly IReadOnlyList<string> UnityRegionAllowedFiles = new[]
        {
            "Maybe/Maybe.Alive.cs",
            "Maybe/MaybeAliveExtensions.cs",
            "Maybe/SerializableMaybe.cs", // [SerializeField] on the private fields (#85)
        };

        private const string RuntimeCorePrefix = "Packages/Unity-NOPE/Runtime/Core/";

        private static readonly Regex PublicModifier = new Regex(@"\bpublic\b", RegexOptions.Compiled);

        /// <summary>The region of every line; index 0 is line 1. A directive line belongs to the region it opens or closes.</summary>
        public static string[] OfLines(string source, string name)
        {
            var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var regions = new string[lines.Length];
            var current = None;
            var open = false;
            string openCondition = null;
            var fastPath = false;
            var fastPathElse = false;
            var stateRead = false;
            var stateReadElse = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("#if", StringComparison.Ordinal) && (line.Length == 3 || char.IsWhiteSpace(line[3])))
                {
                    var condition = WithoutComment(line.Substring(3));
                    if (stateRead) throw Unsupported(name, i, "a nested #if");
                    if (condition == StateRead)
                    {
                        if (open) throw Unsupported(name, i, "a nested #if");
                        stateRead = true;
                        stateReadElse = false;
                        regions[i] = current;
                        continue;
                    }

                    if (open)
                    {
                        if (condition != SyncFastPath || openCondition != UniTask || fastPath) throw Unsupported(name, i, "a nested #if");
                        fastPath = true;
                        fastPathElse = false;
                        regions[i] = current;
                        continue;
                    }

                    if (condition == Unity && !IsUnityRegionAllowed(name))
                    {
                        throw Unsupported(
                            name,
                            i,
                            "the condition '" + Unity + "' in an unlisted file (allowed: " + string.Join(", ", UnityRegionAllowedFiles) + ")");
                    }

                    if (!Conditions.TryGetValue(condition, out current)) throw Unsupported(name, i, "the condition '" + condition + "'");
                    open = true;
                    openCondition = condition;
                    regions[i] = current;
                }
                else if (line.StartsWith("#endif", StringComparison.Ordinal))
                {
                    if (stateRead)
                    {
                        if (!stateReadElse) throw Unsupported(name, i, "#if " + StateRead + " without its #else");
                        stateRead = false;
                        stateReadElse = false;
                        regions[i] = current;
                        continue;
                    }

                    if (fastPath)
                    {
                        fastPath = false;
                        fastPathElse = false;
                        regions[i] = current;
                        continue;
                    }

                    if (!open) throw Unsupported(name, i, "an #endif without #if");
                    regions[i] = current;
                    current = None;
                    open = false;
                    openCondition = null;
                }
                else if (line.StartsWith("#else", StringComparison.Ordinal) || line.StartsWith("#elif", StringComparison.Ordinal))
                {
                    if (stateRead)
                    {
                        if (stateReadElse || WithoutComment(line) != "#else") throw Unsupported(name, i, "#else / #elif");
                        stateReadElse = true;
                        regions[i] = current;
                        continue;
                    }

                    if (!fastPath || fastPathElse || WithoutComment(line) != "#else") throw Unsupported(name, i, "#else / #elif");
                    fastPathElse = true;
                    regions[i] = current;
                }
                else
                {
                    if (stateRead && !stateReadElse && IsCode(WithoutComment(line)))
                    {
                        throw new NotSupportedException(
                            name + "(" + (i + 1) + "): code in the first branch of #if " + StateRead
                            + ". That branch holds only the header of the if whose body follows the #endif;"
                            + " a line with '{', '}', ';' or '=>' there is never compiled by the measured build.");
                    }

                    if (fastPathElse && IsCode(WithoutComment(line)))
                    {
                        throw new NotSupportedException(
                            name + "(" + (i + 1) + "): code in the #else branch of #if " + SyncFastPath
                            + ". That branch holds only the async signature of the method whose body follows the #endif;"
                            + " a line with '{', '}', ';' or '=>' there is never compiled by the measured build.");
                    }

                    if (current == Unity && PublicModifier.IsMatch(WithoutComment(line)))
                    {
                        throw new NotSupportedException(
                            name + "(" + (i + 1) + "): a public declaration inside #if " + Unity
                            + " is not allowed because .NET API, coverage, and mutation gates do not compile " + Unity + ".");
                    }

                    regions[i] = current;
                }
            }

            if (open || stateRead) throw Unsupported(name, lines.Length - 1, "an #if without #endif");
            return regions;
        }

        internal static bool IsUnityRegionAllowed(string name)
        {
            var normalized = (name ?? string.Empty).Replace('\\', '/');
            var prefixIndex = normalized.LastIndexOf("/" + RuntimeCorePrefix, StringComparison.Ordinal);
            if (prefixIndex >= 0)
            {
                normalized = normalized.Substring(prefixIndex + 1 + RuntimeCorePrefix.Length);
            }
            else if (normalized.StartsWith(RuntimeCorePrefix, StringComparison.Ordinal))
            {
                normalized = normalized.Substring(RuntimeCorePrefix.Length);
            }

            for (var i = 0; i < UnityRegionAllowedFiles.Count; i++)
            {
                if (string.Equals(normalized, UnityRegionAllowedFiles[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a line (without its comment) holds more than a signature: a body, a statement or an expression body.</summary>
        private static bool IsCode(string text) =>
            text.IndexOfAny(new[] { '{', '}', ';' }) >= 0 || text.Contains("=>", StringComparison.Ordinal);

        private static string WithoutComment(string text)
        {
            var comment = text.IndexOf("//", StringComparison.Ordinal);
            return (comment < 0 ? text : text.Substring(0, comment)).Trim();
        }

        private static NotSupportedException Unsupported(string name, int index, string what)
        {
            return new NotSupportedException(
                name + "(" + (index + 1) + "): " + what + " is not a build region this tool knows. "
                + "Known: #if " + string.Join(", #if ", Conditions.Keys) + " (#if " + Unity + " in allowlisted files only); "
                + "not nested, without #else, but #if " + SyncFastPath + " once directly inside #if " + UniTask + " (with one #else)"
                + " and #if " + StateRead + " at the top level (with one #else). "
                + "Extend BuildRegions first.");
        }
    }
}
