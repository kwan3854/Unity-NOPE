using System;
using System.Collections.Generic;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>The Unity runtimes on which a case may differ from .NET.</summary>
    [Flags]
    public enum On
    {
        None = 0,

        /// <summary>Unity's Mono, editor and player.</summary>
        Mono = 1,

        /// <summary>An IL2CPP player.</summary>
        Il2Cpp = 2,

        /// <summary>Unity 7 on CoreCLR, editor and player.</summary>
        CoreClr = 4,

        /// <summary>Every Unity runtime.</summary>
        Unity = Mono | Il2Cpp | CoreClr,
    }

    public enum CaseKind
    {
        /// <summary>A call that is measured on every runtime.</summary>
        Measured,

        /// <summary>An asynchronous call on an input that is still pending: bytes on .NET only (issue #72, scope 3).</summary>
        Pending,

        /// <summary>A path that is listed with the reason why nothing is measured (it throws, for example).</summary>
        NotMeasured,
    }

    /// <summary>
    /// One row of docs/testing/allocation-baseline.md: a public member, one path through it, and what a
    /// call allocates there today.
    /// </summary>
    public sealed class AllocCase
    {
        public AllocCase(string member, string path, CaseKind kind, long bytes, Action action, string note)
        {
            Member = member;
            Path = path;
            Kind = kind;
            Bytes = bytes;
            Action = action;
            Note = note;
        }

        /// <summary>The member as PublicApi prints it, or a row of the test's own inputs in parentheses.</summary>
        public string Member { get; }

        public string Path { get; }

        public CaseKind Kind { get; }

        /// <summary>Bytes per call on .NET with UniTask or without a task type (every target framework, unless <see cref="BytesOnNet8"/> is set).</summary>
        public long Bytes { get; }

        /// <summary>Bytes per call on .NET 8 when they differ from <see cref="Bytes"/>; -1 otherwise.</summary>
        public long BytesOnNet8 { get; set; } = -1;

        /// <summary>
        /// Bytes per call on .NET in the Awaitable flavor, where the code runs against the Awaitable double. The
        /// double allocates every Awaitable (Unity takes them from a pool), so this number is the double's cost
        /// plus the library's; -1 when the case has none (a synchronous case, or a UniTask-only one).
        /// </summary>
        public long DoubleBytes { get; set; } = -1;

        /// <summary>The same on .NET 8 when it differs; -1 otherwise.</summary>
        public long DoubleBytesOnNet8 { get; set; } = -1;

        public Action Action { get; }

        /// <summary>Printed in the last column of the baseline: a reason, a deviation, what a number contains.</summary>
        public string Note { get; set; }

        /// <summary>
        /// The Unity runtimes on which the case allocates although <see cref="Bytes"/> is zero, or allocates
        /// nothing although it is not. Everywhere else Unity asserts zero exactly where <see cref="Bytes"/> is zero.
        /// </summary>
        public On Differs { get; set; }

        /// <summary>Why <see cref="Differs"/> is set, for the baseline.</summary>
        public string DiffersReason { get; set; }

        /// <summary>The same as <see cref="Differs"/>, for the Awaitable flavor.</summary>
        public On DiffersWithAwaitable { get; set; }

        public string DiffersWithAwaitableReason { get; set; }

        /// <summary>True for a row that is not a member of the public API: what the test's own inputs cost.</summary>
        public bool IsHarness => Member.StartsWith("(", StringComparison.Ordinal);

        public string Name => Member + " [" + Path + "]";

        /// <summary>The bytes one call allocates on this .NET runtime; -1 when the case has no number for the flavor.</summary>
        public long BytesOn(int dotnetMajor, bool awaitable)
        {
            if (awaitable) return dotnetMajor == 8 && DoubleBytesOnNet8 >= 0 ? DoubleBytesOnNet8 : DoubleBytes;
            return dotnetMajor == 8 && BytesOnNet8 >= 0 ? BytesOnNet8 : Bytes;
        }

        /// <summary>The notes column of the baseline: the remark, then the reason of a deviation in this flavor.</summary>
        public string NoteFor(bool awaitable)
        {
            var reason = awaitable ? DiffersWithAwaitableReason : DiffersReason;
            if (Note == null) return reason ?? string.Empty;
            return reason == null ? Note : Note + "; " + reason;
        }

        /// <summary>Whether a Unity runtime of this kind is expected to allocate.</summary>
        public bool AllocatesOn(On unity, bool awaitable)
        {
            var differs = awaitable ? DiffersWithAwaitable : Differs;
            var allocates = Bytes > 0;
            return (differs & unity) != 0 ? !allocates : allocates;
        }
    }

    /// <summary>
    /// The cases of one member, in the order of its paths:
    /// <c>Member("…").Zero("success", () => …).Bytes(104, "failure", () => …)</c>.
    /// </summary>
    public sealed class MemberCases
    {
        private readonly string _member;
        private readonly List<AllocCase> _cases = new List<AllocCase>();

        public MemberCases(string member)
        {
            _member = member;
        }

        public IReadOnlyList<AllocCase> Cases => _cases;

        /// <summary>The call allocates nothing.</summary>
        public MemberCases Zero(string path, Action action)
        {
            return Add(path, CaseKind.Measured, 0, action, null);
        }

        /// <summary>The call allocates exactly this many bytes on .NET, and allocates in Unity.</summary>
        public MemberCases Bytes(long bytes, string path, Action action)
        {
            return Add(path, CaseKind.Measured, bytes, action, null);
        }

        /// <summary>An input that is still pending when the member is called: exact bytes on .NET, not run in Unity.</summary>
        public MemberCases Pending(long bytes, string path, Action action)
        {
            return Add(path, CaseKind.Pending, bytes, action, null);
        }

        /// <summary>A path that is not measured, with the reason (the baseline lists it).</summary>
        public MemberCases NotMeasured(string path, string reason)
        {
            return Add(path, CaseKind.NotMeasured, 0, null, reason);
        }

        /// <summary>The last case allocates this many bytes on .NET 8 (the number given before is that of .NET 9).</summary>
        public MemberCases OnNet8(long bytes)
        {
            Last().BytesOnNet8 = bytes;
            return this;
        }

        /// <summary>
        /// What the last case allocates on .NET in the Awaitable flavor, against the Awaitable double
        /// (<see cref="AllocCase.DoubleBytes"/>). Not used in the UniTask flavor.
        /// </summary>
        public MemberCases OnDouble(long bytes)
        {
            Last().DoubleBytes = bytes;
            return this;
        }

        /// <summary>The same as <see cref="OnDouble(long)"/> where .NET 8 has a number of its own.</summary>
        public MemberCases OnDouble(long bytes, long bytesOnNet8)
        {
            Last().DoubleBytes = bytes;
            Last().DoubleBytesOnNet8 = bytesOnNet8;
            return this;
        }

        /// <summary>
        /// The last case differs on these Unity runtimes: it allocates there although .NET does not, or the
        /// other way round. The reason is printed in the baseline.
        /// </summary>
        public MemberCases Differs(On unity, string reason)
        {
            var last = Last();
            last.Differs |= unity;
            last.DiffersReason = reason;
            return this;
        }

        /// <summary>The same as <see cref="Differs"/> for the Awaitable flavor, where Unity pools what the double allocates.</summary>
        public MemberCases DiffersWithPooling(On unity, string reason)
        {
            var last = Last();
            last.DiffersWithAwaitable |= unity;
            last.DiffersWithAwaitableReason = reason;
            return this;
        }

        /// <summary>A remark on the last case, printed in the baseline.</summary>
        public MemberCases Note(string note)
        {
            var last = Last();
            last.Note = last.Note == null ? note : last.Note + "; " + note;
            return this;
        }

        private MemberCases Add(string path, CaseKind kind, long bytes, Action action, string note)
        {
            _cases.Add(new AllocCase(_member, path, kind, bytes, action, note));
            return this;
        }

        private AllocCase Last()
        {
            if (_cases.Count == 0) throw new InvalidOperationException(_member + ": no case to modify yet");
            return _cases[_cases.Count - 1];
        }
    }
}
