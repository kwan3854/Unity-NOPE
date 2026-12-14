#if !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>One public member of the runtime assembly, as the catalogue lists it.</summary>
    internal sealed class ApiMember
    {
        public ApiMember(string name, string section, MemberInfo info)
        {
            Name = name;
            Section = section;
            Info = info;
        }

        /// <summary>The name the allocation cases use: <c>ResultExtensions.Map(Result&lt;TOriginal, E&gt;, Func&lt;TOriginal, TNew&gt;)</c>.</summary>
        public string Name { get; }

        /// <summary>
        /// The table of the member: <see cref="Sections.Sync"/>, or the table of the task type in its signature; for
        /// a member of a Unity adapter (#147), the adapter table of the same kind.
        /// </summary>
        public string Section { get; }

        /// <summary>The definition: a method, a constructor or a field of the runtime assembly.</summary>
        public MemberInfo Info { get; }
    }

    /// <summary>
    /// The public API of the runtime assembly under test, by reflection, with the names the allocation cases
    /// use: <c>ResultExtensions.Map(Result&lt;TOriginal, E&gt;, Func&lt;TOriginal, TNew&gt;)</c>,
    /// <c>Maybe&lt;T&gt;.HasValue</c>, <c>Result&lt;T, E&gt;.op_Implicit(T)</c>, <c>Unit.Value</c>.
    /// The same members as dotnet/tools/ApiCoverage lists: public methods, property accessors, operators and
    /// fields that code can read at run time.
    /// </summary>
    internal static class PublicApi
    {
        private const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>Every public member of the assembly of <c>Result&lt;T, E&gt;</c>, by name.</summary>
        public static SortedDictionary<string, ApiMember> Members()
        {
            return Members(typeof(Result<,>).Assembly.GetExportedTypes());
        }

        /// <summary>The public members of these types, by name. Two members never share a name: see <see cref="Name"/>.</summary>
        public static SortedDictionary<string, ApiMember> Members(IEnumerable<Type> types)
        {
            var found = new List<MemberInfo>();
            foreach (var type in types)
            {
                // Not a constant (the members of an enum, a const) and not the value__ field of an enum: the
                // compiler copies a constant into the code that uses it, so no call reads the field and there
                // is nothing to measure. ApiCoverage leaves the same fields out (ApiScanner).
                found.AddRange(type.GetFields(Declared).Where(field => !field.IsSpecialName && !field.IsLiteral));
                found.AddRange(type.GetConstructors(Declared));
                found.AddRange(type.GetMethods(Declared));
            }

            // Not a member that is obsolete as an error, the overloads reserved for #105: no call outside an obsolete
            // member compiles, and the body only throws, so there is nothing to measure. ApiCoverage keeps them, and
            // ReservedOverloadTests calls each one. Catalogue_LeavesOutOnlyTheOverloadsReservedFor105 pins the rule.
            found.RemoveAll(IsObsoleteAsAnError);

            // The short name first. Members that would share it get the longer one: the generic parameters of the
            // method, and the return type of a conversion operator.
            var shortNames = found.GroupBy(member => Name(member, false), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            var members = new SortedDictionary<string, ApiMember>(StringComparer.Ordinal);
            foreach (var member in found)
            {
                var name = Name(member, false);
                if (shortNames[name] > 1) name = Name(member, true);
                if (members.ContainsKey(name)) throw new InvalidOperationException("Two public members are printed as " + name);
                members.Add(name, new ApiMember(name, SectionOf(member), member));
            }

            return members;
        }

        /// <summary>A member that carries <c>[Obsolete(message, true)]</c>: a call to it does not compile.</summary>
        public static bool IsObsoleteAsAnError(MemberInfo member)
        {
            var obsolete = (ObsoleteAttribute)Attribute.GetCustomAttribute(member, typeof(ObsoleteAttribute), false);
            return obsolete != null && obsolete.IsError;
        }

        /// <summary>"ResultExtensions.Map" for "ResultExtensions.Map(…)": the overloads of one name on one type.</summary>
        public static string Family(string member)
        {
            var end = member.IndexOf('(');
            return end < 0 ? member : member.Substring(0, end);
        }

        /// <summary>
        /// <c>Type.Member(Parameters)</c>; a property is named without its accessor prefix and its parentheses.
        /// <paramref name="full"/>: with what tells two members of the same short name apart.
        /// </summary>
        private static string Name(MemberInfo member, bool full)
        {
            var type = TypeName(member.DeclaringType);
            if (member is FieldInfo) return type + "." + member.Name;
            if (member is ConstructorInfo constructor) return type + "..ctor(" + Parameters(constructor) + ")";

            var method = (MethodInfo)member;
            if (method.IsSpecialName && method.Name.StartsWith("get_", StringComparison.Ordinal)) return type + "." + method.Name.Substring(4);

            var name = type + "." + method.Name;
            if (full && method.IsGenericMethodDefinition) name += "<" + string.Join(", ", method.GetGenericArguments().Select(TypeName)) + ">";
            name += "(" + Parameters(method) + ")";
            if (full && (method.Name == "op_Implicit" || method.Name == "op_Explicit")) name += " : " + TypeName(method.ReturnType);
            return name;
        }

        /// <summary>The types of the Unity adapters (#147), whose members have tables of their own.</summary>
        private static readonly string[] AdapterTypes = { "NopeError", "NopeJson", "NopeWebRequest" };

        private const string AdapterNamespace = "NOPE.Runtime.UnityKit";

        /// <summary>
        /// The table of a member: by the task type in its signature, whatever the build defines. A member of a Unity
        /// adapter goes to the adapter table of that kind; NopeError, which every build compiles, has its own.
        /// </summary>
        private static string SectionOf(MemberInfo member)
        {
            var section = TaskSectionOf(member);
            var type = member.DeclaringType;
            if (type == null || type.Namespace != AdapterNamespace || Array.IndexOf(AdapterTypes, type.Name) < 0) return section;
            if (section == Sections.UniTask) return Sections.AdapterUniTask;
            if (section == Sections.Awaitable) return Sections.AdapterAwaitable;
            return type.Name == "NopeError" ? Sections.AdapterError : Sections.AdapterModules;
        }

        private static string TaskSectionOf(MemberInfo member)
        {
            var method = member as MethodBase;
            if (method == null) return Sections.Sync;

            var types = method.GetParameters().Select(p => p.ParameterType).ToList();
            if (method is MethodInfo info) types.Add(info.ReturnType);
            if (types.Any(type => Mentions(type, "UniTask"))) return Sections.UniTask;
            return types.Any(type => Mentions(type, "Awaitable")) ? Sections.Awaitable : Sections.Sync;
        }

        private static string Parameters(MethodBase method)
        {
            return string.Join(", ", method.GetParameters().Select(Parameter));
        }

        private static string Parameter(ParameterInfo parameter)
        {
            var type = parameter.ParameterType;
            if (!type.IsByRef) return TypeName(type);
            var modifier = parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ";
            return modifier + TypeName(type.GetElementType());
        }

        private static bool Mentions(Type type, string taskType)
        {
            if (type.HasElementType) return Mentions(type.GetElementType(), taskType);
            if (type.Name.StartsWith(taskType, StringComparison.Ordinal)) return true;
            return type.IsGenericType && type.GetGenericArguments().Any(argument => Mentions(argument, taskType));
        }

        private static string TypeName(Type type)
        {
            if (type.IsByRef) return TypeName(type.GetElementType());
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
    /// The members that the IL of a method refers to: what it calls (call, callvirt, newobj), the methods it
    /// makes delegates of (ldftn) and the fields it reads or writes. Enough to see which overload a case calls.
    /// </summary>
    internal static class IlReferences
    {
        private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null))
            .ToDictionary(opCode => opCode.Value);

        public static List<MemberInfo> Of(MethodBase method)
        {
            var references = new List<MemberInfo>();
            var body = method.GetMethodBody();
            if (body == null) return references;

            var il = body.GetILAsByteArray();
            var module = method.Module;
            var typeArguments = method.DeclaringType != null && method.DeclaringType.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
            var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
            Type constrained = null;
            for (var at = 0; at < il.Length;)
            {
                short value = il[at++];
                if (value == 0xFE) value = unchecked((short)(0xFE00 | il[at++]));
                if (!OpCodesByValue.TryGetValue(value, out var opCode))
                {
                    throw new InvalidOperationException("Unknown opcode 0x" + value.ToString("X4", CultureInfo.InvariantCulture) + " in " + method);
                }

                switch (opCode.OperandType)
                {
                    case OperandType.InlineNone:
                        break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar:
                        at += 1;
                        break;
                    case OperandType.InlineVar:
                        at += 2;
                        break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR:
                        at += 8;
                        break;
                    case OperandType.InlineSwitch:
                        at += 4 + (4 * BitConverter.ToInt32(il, at));
                        break;
                    case OperandType.InlineType:
                        if (opCode == OpCodes.Constrained) constrained = module.ResolveType(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        at += 4;
                        continue;
                    case OperandType.InlineMethod:
                    case OperandType.InlineField:
                    case OperandType.InlineTok:
                        var member = module.ResolveMember(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        at += 4;
                        references.Add(constrained == null ? member : Implementation(constrained, member));
                        break;
                    default:
                        at += 4;
                        break;
                }

                constrained = null;
            }

            return references;
        }

        /// <summary>
        /// <c>constrained. T callvirt Object::Equals(object)</c> calls the override of T when T has one: that
        /// override is the member the call reaches.
        /// </summary>
        private static MemberInfo Implementation(Type constrained, MemberInfo member)
        {
            var method = member as MethodInfo;
            if (method == null || method.DeclaringType == constrained) return member;
            var parameters = method.GetParameters().Select(p => p.ParameterType).ToArray();
            var own = constrained.GetMethod(
                method.Name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, parameters, null);
            return own ?? member;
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

        /// <summary>The asynchronous tables this build has cases for: one per task type it compiles.</summary>
        private static readonly string[] AsyncSections =
        {
#if NOPE_UNITASK
            Sections.UniTask,
#endif
#if NOPE_AWAITABLE
            Sections.Awaitable,
#endif
        };

        /// <summary>The tables of the Unity adapters (#147) this build compiles.</summary>
        private static readonly string[] AdapterSections =
        {
            Sections.AdapterError,
#if NOPE_WEBREQUEST_SUPPORT || NOPE_JSONSERIALIZE_SUPPORT
            Sections.AdapterModules,
#endif
#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK
            Sections.AdapterUniTask,
#endif
#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE
            Sections.AdapterAwaitable,
#endif
        };

        /// <summary>The tables of this build in which every public member needs a measured case or an exemption.</summary>
        private static readonly string[] MemberSections = new[] { Sections.Sync }.Concat(AsyncSections).Concat(AdapterSections).ToArray();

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
            foreach (var section in MemberSections)
            {
                CheckSection(section, api.Values.Where(m => m.Section == section).Select(m => m.Name), problems);
            }

            foreach (var member in api.Values.Where(m => !MemberSections.Contains(m.Section)))
            {
                problems.Add("a member of \"" + member.Section + "\", for which this build has no cases: " + member.Name);
            }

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
                if (!MemberSections.Contains(entry.Key) && !AsyncSections.Select(Sections.PendingOf).Contains(entry.Key))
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

        /// <summary>
        /// The catalogue leaves out the members that are obsolete as an error (<see cref="PublicApi.Members(IEnumerable{Type})"/>),
        /// which must be the overloads reserved for #105 and nothing else: a member that becomes obsolete as an error
        /// for another reason needs its own decision here, not a silent exit from the catalogue. Three per backend are
        /// left (MapError, Finally, ToResultWith); #238 made the other four real overloads, which have cases.
        /// </summary>
        [Test]
        public void Catalogue_LeavesOutOnlyTheOverloadsReservedFor105()
        {
            var left = typeof(Result<,>).Assembly.GetExportedTypes()
                .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(PublicApi.IsObsoleteAsAnError)
                .ToList();
            foreach (var member in left)
            {
                var message = ((ObsoleteAttribute)Attribute.GetCustomAttribute(member, typeof(ObsoleteAttribute), false)).Message;
                StringAssert.StartsWith("Reserved for #105: ", message, member.DeclaringType + "." + member.Name);
            }
#if NOPE_UNITASK && NOPE_AWAITABLE
            Assert.That(left, Has.Count.EqualTo(6));
#elif NOPE_UNITASK || NOPE_AWAITABLE
            Assert.That(left, Has.Count.EqualTo(3));
#else
            Assert.That(left, Is.Empty);
#endif
        }

        /// <summary>Issue #72, scope 3: one representative per family for the pending path.</summary>
        [Test]
        public void Catalogue_EveryAsynchronousFamily_HasAPendingCase()
        {
            var api = PublicApi.Members();
            foreach (var section in AsyncSections)
            {
                var pendingSection = Sections.PendingOf(section);
                var pendingCases = Cases.Value.Where(c => c.Key == pendingSection && !c.Value.IsHarness).Select(c => c.Value.Member).ToList();
                var pending = new HashSet<string>(pendingCases.Select(PublicApi.Family), StringComparer.Ordinal);
                var families = new SortedSet<string>(api.Values.Where(m => m.Section == section).Select(m => PublicApi.Family(m.Name)), StringComparer.Ordinal);

                Assert.That(families.Where(f => !pending.Contains(f)), Is.Empty, "families without a case in \"" + pendingSection + "\"");
                Assert.That(
                    pendingCases.Where(member => !api.TryGetValue(member, out var found) || found.Section != section),
                    Is.Empty,
                    "cases of \"" + pendingSection + "\" that name no member of \"" + section + "\"");
            }
        }

        /// <summary>
        /// A case measures the member it names, with that signature: the IL of its call refers to exactly that
        /// overload. Without this, <c>Ok.Equals(null)</c> passes as a case of <c>Equals(object)</c> while C# binds
        /// it to <c>Equals(Result&lt;T, E&gt;)</c> through the implicit conversion from the error type.
        /// </summary>
        [Test]
        public void Catalogue_EveryCase_CallsTheMemberItNames()
        {
            var api = PublicApi.Members();
            var problems = new List<string>();
            var checkedCases = 0;
            foreach (var entry in Cases.Value)
            {
                var allocCase = entry.Value;
                if (allocCase.IsHarness || allocCase.Action == null || !api.TryGetValue(allocCase.Member, out var member)) continue;

                checkedCases++;
                var called = IlReferences.Of(allocCase.Action.Method);
                if (called.Any(reference => IsSameMember(reference, member.Info))) continue;

                var names = called.Where(reference => reference.Module == member.Info.Module)
                    .Select(reference => api.Values.FirstOrDefault(m => IsSameMember(reference, m.Info)))
                    .Where(m => m != null).Select(m => m.Name).Distinct().ToList();
                problems.Add(entry.Key + ": " + allocCase.Name + " does not call that member; it calls "
                    + (names.Count == 0 ? "no public member" : string.Join(" and ", names)));
            }

            Assert.That(checkedCases, Is.GreaterThan(0), "no case was checked");
            AssertNone(problems);
        }

        /// <summary>
        /// What the list of members leaves out and how it tells overloads apart, on types made for this test:
        /// an enum (its value__ field and its literals are no members to measure), a constant, two methods that
        /// differ only in their generic parameters, two conversions from one type, and ref, in and out.
        /// </summary>
        [Test]
        public void Catalogue_PublicApi_LeavesConstantsOut_AndTellsOverloadsApart()
        {
            var names = PublicApi.Members(new[] { typeof(ProbeKind), typeof(ProbeApi), typeof(ProbeNumber) }).Keys.ToList();

            Assert.That(names, Is.EqualTo(new[]
            {
                "ProbeApi.Modifiers(ref int, in int, out int)",
                "ProbeApi.Parse(String)",
                "ProbeApi.Parse<T>(String)",
                "ProbeApi.Value",
                "ProbeNumber.op_Implicit(ProbeNumber) : Int64",
                "ProbeNumber.op_Implicit(ProbeNumber) : int",
            }));
        }

        private enum ProbeKind
        {
            None,
            Some,
        }

        private static class ProbeApi
        {
            public const int Limit = 3;

            public static readonly int Value = Limit;

            public static int Parse(string text)
            {
                return text.Length;
            }

            public static T Parse<T>(string text)
            {
                return default(T);
            }

            public static void Modifiers(ref int changed, in int read, out int written)
            {
                written = changed + read;
            }
        }

        private readonly struct ProbeNumber
        {
            public static implicit operator int(ProbeNumber number)
            {
                return 0;
            }

            public static implicit operator long(ProbeNumber number)
            {
                return 0L;
            }
        }

        /// <summary>
        /// A reference from IL and a definition are the same member when they share the metadata token of the
        /// module: the token of a method is that of its definition, whatever the type arguments.
        /// </summary>
        private static bool IsSameMember(MemberInfo reference, MemberInfo definition)
        {
            return reference.Module == definition.Module && reference.MetadataToken == definition.MetadataToken;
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

        [Test]
        public void DebugCodeExpectationHelpers_SetMonoDebugBit_AndFlagStaleBaselineCells()
        {
            Assert.That(BaselineDocument.RuntimeOf("Unity 6000.0 Mono (debug C#)"), Is.EqualTo(On.MonoDebug));
            Assert.That(BaselineDocument.RuntimeOf("Unity 6000.0 Mono"), Is.EqualTo(On.Mono));

            Action noOp = () => { };
            var debugCase = new MemberCases("M").Zero("p", noOp).AllocatesOnDebug().Cases[0];
            Assert.That(debugCase.AllocatesOn(On.Mono, false), Is.False);
            Assert.That(debugCase.AllocatesOn(On.MonoDebug, false), Is.True);
            Assert.That(debugCase.AllocatesOn(On.MonoDebug, true), Is.True);
            Assert.That(debugCase.NoteFor(false), Is.EqualTo(string.Empty));

            var awaitableOnlyDebug = new MemberCases("M").Zero("p", noOp).AllocatesOnDebugWithPooling().Cases[0];
            Assert.That(awaitableOnlyDebug.AllocatesOn(On.MonoDebug, false), Is.False);
            Assert.That(awaitableOnlyDebug.AllocatesOn(On.MonoDebug, true), Is.True);

            var unityZero = new MemberCases("M").Bytes(24, "p", noOp).Differs(On.Unity, "r").Cases[0];
            Assert.That(unityZero.AllocatesOn(On.MonoDebug, false), Is.False);

            Assert.Throws<InvalidOperationException>(() => new MemberCases("M").Bytes(24, "p", noOp).AllocatesOnDebug());
            Assert.Throws<InvalidOperationException>(() => new MemberCases("M").Bytes(24, "p", noOp).AllocatesOnDebugWithPooling());

            Assert.That(BaselineDocument.IsStale("0", debugCase.AllocatesOn(On.MonoDebug, false)), Is.True);
            Assert.That(BaselineDocument.IsStale("120", debugCase.AllocatesOn(On.MonoDebug, false)), Is.False);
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
                    // A table of another build: kept as it is, with the lines of its Unity columns.
                    if (old != null)
                    {
                        document.Sections.Add(old);
                        document.Sources.AddRange(existing.Sources.Where(s => s.Table == title));
                    }

                    continue;
                }

                var section = new BaselineSection { Title = title };
                section.Columns.Add(BaselineDocument.DotNet8);
                section.Columns.Add(BaselineDocument.DotNet9);
                if (old != null && !Sections.IsPending(title))
                {
                    // A Unity column is kept with the line that says which run wrote it, and not without one.
                    foreach (var column in old.Columns.Where(c => !BaselineDocument.IsDotNetColumn(c)))
                    {
                        var source = existing.FindSource(column, title);
                        if (source == null) continue;
                        section.AddColumn(column);
                        document.Sources.Add(source);
                    }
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
                            // A cell that says the opposite of what the case expects there today (an allocation
                            // or none) is older than the case: it is dropped, and the next Unity run records it.
                            foreach (var cell in oldRow.Cells.Where(c => section.Columns.Contains(c.Key) && !BaselineDocument.IsDotNetColumn(c.Key)))
                            {
                                var expected = allocCase.AllocatesOn(BaselineDocument.RuntimeOf(cell.Key), awaitable);
                                if (!BaselineDocument.IsStale(cell.Value, expected)) row.Cells[cell.Key] = cell.Value;
                            }
                        }
                    }

                    section.Rows.Add(row);
                }

                document.Sections.Add(section);
            }

            // The exemptions of this build's sections; those of the other builds are kept.
            var mine = new HashSet<string>(MemberSections, StringComparer.Ordinal);
            var lines = existing.Exemptions.Where(l => l.StartsWith("- ", StringComparison.Ordinal) && !mine.Any(s => l.StartsWith("- " + s + ": ", StringComparison.Ordinal))).ToList();
            lines.AddRange(Exemptions.Select(e => "- " + e[0] + ": `" + e[1] + "`: " + e[2]));
            lines.Sort(StringComparer.Ordinal);
            if (lines.Count == 0)
            {
                lines.Add("None: every public member that a call can reach has at least one measured path. "
                    + "The overloads reserved for #105 are left out: they are obsolete as errors, "
                    + "so no call to them compiles, and their body only throws.");
            }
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

        /// <summary>Invokes every <see cref="TestAttribute"/> method on every <see cref="AllocationFixture"/> in this build.</summary>
        internal static void InvokeAllFixtures()
        {
            var fixtures = typeof(AllocationFixture).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(AllocationFixture).IsAssignableFrom(t))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .ToList();

            foreach (var fixture in fixtures)
            {
                var instance = Activator.CreateInstance(fixture);
                var tests = fixture.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(m => m.GetCustomAttributes(typeof(TestAttribute), true).Length > 0)
                    .OrderBy(m => m.Name, StringComparer.Ordinal);
                foreach (var test in tests) test.Invoke(instance, null);
            }
        }

        private static List<KeyValuePair<string, AllocCase>> Collect()
        {
            return AllocationRun.Collect(InvokeAllFixtures);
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
