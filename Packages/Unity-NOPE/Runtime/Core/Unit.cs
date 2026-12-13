#nullable enable

using System;
using System.Diagnostics;
using NOPE.Runtime.Core.Result;

namespace NOPE.Runtime.Core
{
    /// <summary>
    /// A simple "Unit" type representing "no meaningful value".
    /// Used for <see cref="Result{T,E}"/> when no success value is needed.
    /// Every <see cref="Unit"/> equals every other. <see cref="IEquatable{T}"/> lets
    /// <c>EqualityComparer&lt;Unit&gt;.Default</c> compare two of them without boxing, so comparing two
    /// <c>Result&lt;Unit, E&gt;</c> values allocates nothing.
    /// </summary>
    [DebuggerDisplay("()")]
    public readonly struct Unit : IEquatable<Unit>
    {
        /// <summary>The value of <see cref="Unit"/>; the same as <c>default(Unit)</c>.</summary>
        public static readonly Unit Value;

        /// <summary>Always <c>true</c>: every <see cref="Unit"/> equals every other.</summary>
        public static bool operator ==(Unit left, Unit right) => true;

        /// <summary>Always <c>false</c>: every <see cref="Unit"/> equals every other.</summary>
        public static bool operator !=(Unit left, Unit right) => false;

        // Explicit on purpose (#102): a public Equals(Unit) would make unit.Equals(default) bind to it and return
        // true, where 1.6.0 binds it to Equals(object) with null and returns false.
        bool IEquatable<Unit>.Equals(Unit other) => true;

        /// <summary><c>true</c> when <paramref name="obj"/> is a (boxed) <see cref="Unit"/>, as in 1.6.0.</summary>
        public override bool Equals(object? obj) => obj is Unit;

        /// <summary>Always <c>0</c>: every <see cref="Unit"/> has the same hash code.</summary>
        public override int GetHashCode() => 0;

        /// <summary><c>()</c>, the text of the unit value, so <c>Result&lt;Unit, E&gt;</c> prints <c>Success(())</c> (#90).</summary>
        public override string ToString() => "()";
    }
}
