#if !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The public API of the runtime assembly under test, by reflection, with the names the allocation cases
    /// use: <c>ResultExtensions.Map(Result&lt;TOriginal, E&gt;, Func&lt;TOriginal, TNew&gt;)</c>,
    /// <c>Maybe&lt;T&gt;.HasValue</c>, <c>Result&lt;T, E&gt;.op_Implicit(T)</c>, <c>Unit.Value</c>.
    /// The same members as dotnet/tools/ApiCoverage lists: public methods, property accessors, operators and fields.
    /// </summary>
    internal static class PublicApi
    {
        private const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>Every public member with its name; the value says whether its signature has a task type.</summary>
        public static SortedDictionary<string, bool> Members()
        {
            var members = new SortedDictionary<string, bool>(StringComparer.Ordinal);
            foreach (var type in typeof(Result<,>).Assembly.GetExportedTypes())
            {
                foreach (var field in type.GetFields(Declared)) Add(members, TypeName(type) + "." + field.Name, false);
                foreach (var constructor in type.GetConstructors(Declared))
                {
                    Add(members, TypeName(type) + "..ctor(" + Parameters(constructor) + ")", false);
                }

                foreach (var method in type.GetMethods(Declared))
                {
                    var isAccessor = method.IsSpecialName && method.Name.StartsWith("get_", StringComparison.Ordinal);
                    var name = isAccessor
                        ? TypeName(type) + "." + method.Name.Substring(4)
                        : TypeName(type) + "." + method.Name + "(" + Parameters(method) + ")";
                    Add(members, name, IsTask(method.ReturnType) || method.GetParameters().Any(p => IsTask(p.ParameterType)));
                }
            }

            return members;
        }

        /// <summary>"ResultExtensions.Map" for "ResultExtensions.Map(…)": the overloads of one name on one type.</summary>
        public static string Family(string member)
        {
            var end = member.IndexOf('(');
            return end < 0 ? member : member.Substring(0, end);
        }

        private static void Add(SortedDictionary<string, bool> members, string name, bool isAsync)
        {
            if (members.ContainsKey(name)) throw new InvalidOperationException("Two public members are printed as " + name);
            members.Add(name, isAsync);
        }

        private static string Parameters(MethodBase method)
        {
            return string.Join(", ", method.GetParameters().Select(p => TypeName(p.ParameterType)));
        }

        private static bool IsTask(Type type)
        {
            if (type.HasElementType) return IsTask(type.GetElementType());
            if (type.Name.StartsWith("UniTask", StringComparison.Ordinal) || type.Name.StartsWith("Awaitable", StringComparison.Ordinal)) return true;
            return type.IsGenericType && type.GetGenericArguments().Any(IsTask);
        }

        private static string TypeName(Type type)
        {
            if (type.IsByRef) return "out " + TypeName(type.GetElementType());
            if (type.IsArray) return TypeName(type.GetElementType()) + "[]";
            if (type.IsGenericParameter) return type.Name;
            if (type == typeof(bool)) return "bool";
            if (type == typeof(int)) return "int";
            if (type == typeof(object)) return "object";
            if (!type.IsGenericType) return type.Name;
            var name = type.Name.Substring(0, type.Name.IndexOf('`'));
            return name + "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">";
        }
    }

    /// <summary>
    /// The allocation cases as one list: complete (every public member), unambiguous, and identical to
    /// docs/testing/allocation-baseline.md. Runs on .NET, where the cases of every test can be collected
    /// without running them.
    /// </summary>
    [Category("DotnetOnly")]
    public sealed class AllocationCatalogueTests
    {
        private const string BaselineFile = "docs/testing/allocation-baseline.md";

#if NOPE_UNITASK
        private static readonly string AsyncSection = Sections.UniTask;
        private static readonly string PendingSection = Sections.UniTaskPending;
#elif NOPE_AWAITABLE
        private static readonly string AsyncSection = Sections.Awaitable;
        private static readonly string PendingSection = Sections.AwaitablePending;
#else
        private static readonly string AsyncSection = null;
        private static readonly string PendingSection = null;
#endif

        private static readonly Lazy<List<KeyValuePair<string, AllocCase>>> Cases = new Lazy<List<KeyValuePair<string, AllocCase>>>(Collect);

        /// <summary>
        /// Members that have no allocation case, with the reason: section, member, reason. A member is listed
        /// here or has at least one measured case; never both, never neither.
        /// </summary>
        private static readonly string[][] Exemptions = Array.Empty<string[]>();

        [Test]
        public void Catalogue_EveryPublicMember_HasAMeasuredCaseOrAnExemption()
        {
            var problems = new List<string>();
            var api = PublicApi.Members();
            CheckSection(Sections.Sync, api.Where(m => !m.Value).Select(m => m.Key), problems);
            if (AsyncSection != null) CheckSection(AsyncSection, api.Where(m => m.Value).Select(m => m.Key), problems);

            AssertNone(problems);
        }

        [Test]
        public void Catalogue_EveryCase_IsDeclaredOnce_InASectionOfThisBuild()
        {
            var problems = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in Cases.Value)
            {
                var allocCase = entry.Value;
                if (!seen.Add(entry.Key + " | " + allocCase.Name)) problems.Add("declared twice: " + entry.Key + ": " + allocCase.Name);
                if (entry.Key != Sections.Sync && entry.Key != AsyncSection && entry.Key != PendingSection)
                {
                    problems.Add("a case of another build: " + entry.Key + ": " + allocCase.Name);
                }

                if ((allocCase.Kind == CaseKind.Pending) != Sections.IsPending(entry.Key))
                {
                    problems.Add("pending cases and pending sections belong together: " + entry.Key + ": " + allocCase.Name);
                }

                if (allocCase.Path.IndexOf('|') >= 0 || allocCase.Path.Length == 0) problems.Add("a path is a short text without '|': " + allocCase.Name);
                if (allocCase.Kind == CaseKind.NotMeasured && string.IsNullOrEmpty(allocCase.Note)) problems.Add("no reason: " + allocCase.Name);
            }

            AssertNone(problems);
        }

        /// <summary>Issue #72, scope 3: one representative per family for the pending path.</summary>
        [Test]
        public void Catalogue_EveryAsynchronousFamily_HasAPendingCase()
        {
            if (AsyncSection == null) return;

            var api = PublicApi.Members();
            var pending = new HashSet<string>(
                Cases.Value.Where(c => c.Key == PendingSection && !c.Value.IsHarness).Select(c => PublicApi.Family(c.Value.Member)), StringComparer.Ordinal);
            var families = new SortedSet<string>(api.Where(m => m.Value).Select(m => PublicApi.Family(m.Key)), StringComparer.Ordinal);

            Assert.That(families.Where(f => !pending.Contains(f)), Is.Empty, "families without a case in \"" + PendingSection + "\"");
            Assert.That(
                Cases.Value.Where(c => c.Key == PendingSection && !c.Value.IsHarness && (!api.TryGetValue(c.Value.Member, out var isAsync) || !isAsync)).Select(c => c.Value.Member),
                Is.Empty,
                "pending cases that name no asynchronous member");
        }

        /// <summary>
        /// docs/testing/allocation-baseline.md is what the cases generate. With NOPE_ALLOCATION_BASELINE set to
        /// the path of the file, the test writes it instead (the tables of this build; the others and the
        /// Unity columns are kept).
        /// </summary>
        [Test]
        public void Baseline_IsCurrent()
        {
            var target = AllocationBaseline.TargetPath;
            if (target != null)
            {
                // The three .NET builds may run at the same time, each with other tables.
                using (var gate = new Mutex(false, "NOPE.AllocationBaseline"))
                {
                    gate.WaitOne();
                    try
                    {
                        var before = File.Exists(target) ? File.ReadAllText(target) : string.Empty;
                        File.WriteAllText(target, Generate(before), new UTF8Encoding(false));
                    }
                    finally
                    {
                        gate.ReleaseMutex();
                    }
                }

                return;
            }

            var path = Path.Combine(RepositoryRoot(), BaselineFile);
            Assert.That(File.Exists(path), Is.True, path + " does not exist. " + HowToWrite);
            var committed = File.ReadAllText(path).Replace("\r\n", "\n");
            var generated = Generate(committed);
            if (generated == committed) return;

            Assert.Fail(BaselineFile + " is not what the allocation cases generate: " + FirstDifference(committed, generated) + ". " + HowToWrite);
        }

        private const string HowToWrite =
            "Write it with NOPE_ALLOCATION_BASELINE=<path of the file> (the section \"Regenerating\" of the file has the commands).";

        /// <summary>The file for this build's cases, keeping what only another build or a Unity run knows.</summary>
        private static string Generate(string existingText)
        {
            var existing = BaselineDocument.Parse(existingText);
            var document = new BaselineDocument();
            foreach (var title in Sections.All)
            {
                var old = existing.Find(title);
                var cases = Cases.Value.Where(c => c.Key == title).Select(c => c.Value).ToList();
                if (cases.Count == 0)
                {
                    // A table of another build: kept as it is.
                    if (old != null) document.Sections.Add(old);
                    continue;
                }

                var section = new BaselineSection { Title = title };
                section.Columns.Add(BaselineDocument.DotNet8);
                section.Columns.Add(BaselineDocument.DotNet9);
                if (old != null && !Sections.IsPending(title))
                {
                    foreach (var column in old.Columns.Where(c => !BaselineDocument.IsDotNetColumn(c))) section.AddColumn(column);
                }

                var awaitable = Sections.IsAwaitable(title);
                foreach (var allocCase in cases.OrderBy(c => c.Member, StringComparer.Ordinal))
                {
                    var row = new BaselineRow { Member = allocCase.Member, Path = allocCase.Path, Note = allocCase.NoteFor(awaitable) };
                    if (allocCase.Kind != CaseKind.NotMeasured)
                    {
                        row.Cells[BaselineDocument.DotNet8] = Number(allocCase.BytesOn(8, awaitable));
                        row.Cells[BaselineDocument.DotNet9] = Number(allocCase.BytesOn(9, awaitable));
                        var oldRow = old == null ? null : old.Find(allocCase.Member, allocCase.Path);
                        if (oldRow != null)
                        {
                            foreach (var cell in oldRow.Cells.Where(c => !BaselineDocument.IsDotNetColumn(c.Key))) row.Cells[cell.Key] = cell.Value;
                        }
                    }

                    section.Rows.Add(row);
                }

                document.Sections.Add(section);
            }

            // The exemptions of this build's sections; those of the other builds are kept.
            var mine = new HashSet<string>(new[] { Sections.Sync, AsyncSection }.Where(s => s != null), StringComparer.Ordinal);
            var lines = existing.Exemptions.Where(l => l.StartsWith("- ", StringComparison.Ordinal) && !mine.Any(s => l.StartsWith("- " + s + ": ", StringComparison.Ordinal))).ToList();
            lines.AddRange(Exemptions.Select(e => "- " + e[0] + ": `" + e[1] + "`: " + e[2]));
            lines.Sort(StringComparer.Ordinal);
            if (lines.Count == 0) lines.Add("None: every public member has at least one measured path.");
            document.Exemptions.AddRange(lines);

            return document.Render();
        }

        /// <summary>Every problem on its own line: NUnit would print only the first ten of a collection.</summary>
        private static void AssertNone(List<string> problems)
        {
            if (problems.Count > 0) Assert.Fail(problems.Count + " problem(s):" + Environment.NewLine + string.Join(Environment.NewLine, problems));
        }

        private static void CheckSection(string section, IEnumerable<string> api, List<string> problems)
        {
            var members = new HashSet<string>(api, StringComparer.Ordinal);
            var measured = new HashSet<string>(
                Cases.Value.Where(c => c.Key == section && !c.Value.IsHarness && c.Value.Kind == CaseKind.Measured).Select(c => c.Value.Member), StringComparer.Ordinal);
            var named = new HashSet<string>(
                Cases.Value.Where(c => c.Key == section && !c.Value.IsHarness).Select(c => c.Value.Member), StringComparer.Ordinal);
            var exempt = new HashSet<string>(Exemptions.Where(e => e[0] == section).Select(e => e[1]), StringComparer.Ordinal);

            foreach (var member in members.OrderBy(m => m, StringComparer.Ordinal))
            {
                if (measured.Contains(member) && exempt.Contains(member)) problems.Add(section + ": measured and exempt: " + member);
                if (!measured.Contains(member) && !exempt.Contains(member)) problems.Add(section + ": no measured case and no exemption: " + member);
            }

            foreach (var member in named.Concat(exempt).Distinct().OrderBy(m => m, StringComparer.Ordinal))
            {
                if (!members.Contains(member)) problems.Add(section + ": not a public member of this build: " + member);
            }
        }

        private static List<KeyValuePair<string, AllocCase>> Collect()
        {
            var fixtures = typeof(AllocationFixture).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(AllocationFixture).IsAssignableFrom(t))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .ToList();

            return AllocationRun.Collect(() =>
            {
                foreach (var fixture in fixtures)
                {
                    var instance = Activator.CreateInstance(fixture);
                    var tests = fixture.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                        .Where(m => m.GetCustomAttributes(typeof(TestAttribute), true).Length > 0)
                        .OrderBy(m => m.Name, StringComparer.Ordinal);
                    foreach (var test in tests) test.Invoke(instance, null);
                }
            });
        }

        private static string Number(long bytes)
        {
            return bytes < 0 ? "?" : bytes.ToString(CultureInfo.InvariantCulture);
        }

        private static string FirstDifference(string committed, string generated)
        {
            var a = committed.Split('\n');
            var b = generated.Split('\n');
            for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                var left = i < a.Length ? a[i] : "<end of file>";
                var right = i < b.Length ? b[i] : "<end of file>";
                if (left != right) return "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " is \"" + left + "\", generated \"" + right + "\"";
            }

            return "no difference";
        }

        private static string RepositoryRoot()
        {
            for (var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); directory != null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Packages", "Unity-NOPE", "package.json"))) return directory.FullName;
            }

            throw new InvalidOperationException("No repository above " + TestContext.CurrentContext.TestDirectory);
        }
    }
}
#endif
