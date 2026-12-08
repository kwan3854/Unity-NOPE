using System;
using System.Collections.Generic;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// The build region of each line of a runtime source file: <see cref="None"/> (always compiled),
    /// <see cref="UniTask"/> (inside <c>#if NOPE_UNITASK</c>) or <see cref="Awaitable"/> (inside
    /// <c>#if NOPE_AWAITABLE</c>). The Unity adapters (#147) add the conditions of Unity's built-in
    /// modules, which every measured build defines: <c>#if NOPE_WEBREQUEST_SUPPORT</c> and
    /// <c>#if NOPE_JSONSERIALIZE_SUPPORT</c> are in the region none, and
    /// <c>#if NOPE_WEBREQUEST_SUPPORT &amp;&amp; NOPE_UNITASK</c> / <c>&amp;&amp; NOPE_AWAITABLE</c> in the flavor's region.
    /// Only the conditions in <see cref="Conditions"/> are known, without <c>#else</c> and without nesting;
    /// anything else is rejected, so that a new kind of region cannot be counted under a wrong name.
    /// </summary>
    internal static class BuildRegions
    {
        public const string None = "none";
        public const string UniTask = "NOPE_UNITASK";
        public const string Awaitable = "NOPE_AWAITABLE";

        public static readonly IReadOnlyList<string> All = new[] { None, UniTask, Awaitable };

        /// <summary>Every known <c>#if</c> condition and the region of the lines it encloses.</summary>
        public static readonly IReadOnlyDictionary<string, string> Conditions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [UniTask] = UniTask,
            [Awaitable] = Awaitable,
            ["NOPE_WEBREQUEST_SUPPORT"] = None,
            ["NOPE_JSONSERIALIZE_SUPPORT"] = None,
            ["NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK"] = UniTask,
            ["NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE"] = Awaitable,
        };

        /// <summary>The region of every line; index 0 is line 1. A directive line belongs to the region it opens or closes.</summary>
        public static string[] OfLines(string source, string name)
        {
            var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var regions = new string[lines.Length];
            var current = None;
            var open = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("#if", StringComparison.Ordinal) && (line.Length == 3 || char.IsWhiteSpace(line[3])))
                {
                    if (open) throw Unsupported(name, i, "a nested #if");
                    var condition = WithoutComment(line.Substring(3));
                    if (!Conditions.TryGetValue(condition, out current)) throw Unsupported(name, i, "the condition '" + condition + "'");
                    open = true;
                    regions[i] = current;
                }
                else if (line.StartsWith("#endif", StringComparison.Ordinal))
                {
                    if (!open) throw Unsupported(name, i, "an #endif without #if");
                    regions[i] = current;
                    current = None;
                    open = false;
                }
                else if (line.StartsWith("#else", StringComparison.Ordinal) || line.StartsWith("#elif", StringComparison.Ordinal))
                {
                    throw Unsupported(name, i, "#else / #elif");
                }
                else
                {
                    regions[i] = current;
                }
            }

            if (open) throw Unsupported(name, lines.Length - 1, "an #if without #endif");
            return regions;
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
                + "Known: #if " + string.Join(", #if ", Conditions.Keys) + "; not nested, without #else. Extend BuildRegions first.");
        }
    }
}
