using System;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// A hand-written Awaitable file that must be its UniTask file with the backend names swapped, as the test twins of
    /// <c>dotnet/tools/FlavorTwins</c> are (<see cref="HandWritten.Entry.TwinOf"/>): the web-request adapter until #206
    /// generates it. The swap replaces the UniTask file's <c>#if</c> condition with the twin's, the <c>using</c> of the
    /// task type's namespace with the other backend's, and the task type in every name (<c>GetTextUniTask</c>). The
    /// order of a run of <c>using</c> directives does not count: each file keeps its own sorted order.
    /// </summary>
    internal static class Twin
    {
        private static readonly Regex UsingDirective = new Regex(@"^using [A-Za-z_][A-Za-z0-9_.]*;$", RegexOptions.Compiled);

        /// <summary>The UniTask file's text (LF line ends) with the backend names swapped.</summary>
        public static string Swapped(string uniTaskText, string uniTaskCondition, string awaitableCondition)
        {
            var lines = uniTaskText.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.Trim() == "#if " + uniTaskCondition)
                {
                    lines[i] = line.Replace(uniTaskCondition, awaitableCondition, StringComparison.Ordinal);
                }
                else if (line.Trim() == "using " + Backend.UniTask.UsingNamespace + ";")
                {
                    lines[i] = line.Replace(Backend.UniTask.UsingNamespace, Backend.Awaitable.UsingNamespace, StringComparison.Ordinal);
                }
                else
                {
                    lines[i] = line.Replace(Backend.UniTask.TaskType, Backend.Awaitable.TaskType, StringComparison.Ordinal);
                }
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// Null when <paramref name="twinText"/> is <paramref name="uniTaskText"/> swapped; otherwise the problem, at the
        /// first line that differs (texts with LF line ends).
        /// </summary>
        public static string Compare(string twinName, string twinText, string uniTaskName, string uniTaskText, string uniTaskCondition, string twinCondition)
        {
            var actual = UsingsSorted(twinText);
            var expected = UsingsSorted(Swapped(uniTaskText, uniTaskCondition, twinCondition));
            var i = 0;
            while (i < actual.Length && i < expected.Length && actual[i] == expected[i]) i++;
            if (i == actual.Length && i == expected.Length) return null;
            return twinName + "(" + (i + 1) + "): differs from " + uniTaskName + " with the backend names swapped. The two files are one adapter"
                + " written twice (dotnet/tools/AsyncOverloads/HandWritten.cs): make the same change in both."
                + "\n    file:      " + Program.Shown(i < actual.Length ? actual[i] : null)
                + "\n    expected:  " + Program.Shown(i < expected.Length ? expected[i] : null);
        }

        private static string[] UsingsSorted(string text)
        {
            var lines = text.Split('\n');
            var start = -1;
            for (var i = 0; i <= lines.Length; i++)
            {
                var isUsing = i < lines.Length && UsingDirective.IsMatch(lines[i].Trim());
                if (isUsing && start < 0) start = i;
                if (isUsing || start < 0) continue;
                Array.Sort(lines, start, i - start, StringComparer.Ordinal);
                start = -1;
            }

            return lines;
        }
    }
}
