using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// The types Result&lt;T, E&gt; and Unit: every row of docs/testing/behavior-contract.md, section 2.
    /// Results are checked through IsSuccess, Value and Error, not only through Equals, so a defect in
    /// Equals cannot hide a defect in a factory or a conversion.
    /// </summary>
    public sealed class ResultTypeTests
    {
        private const string ValueMessage = "Attempted to access Value of a failed Result.";
        private const string ErrorMessage = "Attempted to access Error of a successful Result.";

        /// <summary>A payload with value equality, and so a hash code of its own.</summary>
        private sealed class Name
        {
            private readonly string _text;

            public Name(string text)
            {
                _text = text;
            }

            public override bool Equals(object obj) => obj is Name other && other._text == _text;

            public override int GetHashCode() => _text.GetHashCode();
        }

        private static void AssertSuccess<T, E>(Result<T, E> result, T value, string what)
        {
            Assert.That(result.IsSuccess, Is.True, what + ": IsSuccess");
            Assert.That(result.IsFailure, Is.False, what + ": IsFailure");
            Assert.That(result.Value, Is.EqualTo(value), what + ": Value");
        }

        private static void AssertFailure<T, E>(Result<T, E> result, E error, string what)
        {
            Assert.That(result.IsFailure, Is.True, what + ": IsFailure");
            Assert.That(result.IsSuccess, Is.False, what + ": IsSuccess");
            Assert.That(result.Error, Is.EqualTo(error), what + ": Error");
        }

        /// <summary>Every equality entry point gives the same answer, in both directions.</summary>
        private static void AssertEquality<T, E>(Result<T, E> a, Result<T, E> b, bool equal, string what)
        {
            Assert.That(a.Equals(b), Is.EqualTo(equal), what + ": a.Equals(b)");
            Assert.That(b.Equals(a), Is.EqualTo(equal), what + ": b.Equals(a)");
            Assert.That(a.Equals((object)b), Is.EqualTo(equal), what + ": a.Equals((object)b)");
            Assert.That(b.Equals((object)a), Is.EqualTo(equal), what + ": b.Equals((object)a)");
            Assert.That(a == b, Is.EqualTo(equal), what + ": a == b");
            Assert.That(b == a, Is.EqualTo(equal), what + ": b == a");
            Assert.That(a != b, Is.EqualTo(!equal), what + ": a != b");
            Assert.That(b != a, Is.EqualTo(!equal), what + ": b != a");
        }

        private static string Reading<T>(Func<T> read)
        {
            try
            {
                read();
                return "no exception";
            }
            catch (Exception e)
            {
                return e.GetType().FullName + ": " + e.Message;
            }
        }

        // ---- factories and conversions -----------------------------------------------------------

        [Test]
        public void Result_Success_IsASuccessWithTheValue()
        {
            AssertSuccess(Result<int, string>.Success(3), 3, "Success(3)");
            AssertSuccess(Result<int, string>.Success(0), 0, "Success(0)");
        }

        [Test]
        public void Result_Failure_IsAFailureWithTheError()
        {
            AssertFailure(Result<int, string>.Failure("e1"), "e1", "Failure(\"e1\")");
            AssertFailure(Result<string, int>.Failure(0), 0, "Failure(0)");
        }

        [Test]
        public void Result_SuccessAndFailure_AcceptAnyPayload_IncludingNull()
        {
            AssertSuccess(Result<string, string>.Success(null), null, "Success(null)");
            AssertFailure(Result<string, string>.Failure(null), null, "Failure(null)");
            var items = new[] { 1, 2 };
            Assert.That(Result<int[], string>.Success(items).Value, Is.SameAs(items), "the value is stored, not copied");
            var error = new InvalidOperationException("payload");
            Assert.That(Result<int, Exception>.Failure(error).Error, Is.SameAs(error), "the error is stored, not copied");
        }

        [Test]
        public void Result_ImplicitConversionFromT_IsTheSameAsSuccess()
        {
            Result<int, string> fromValue = 3;
            Result<string, int> fromNull = (string)null;

            AssertSuccess(fromValue, 3, "int to Result<int, string>");
            AssertSuccess(fromNull, null, "null string to Result<string, int>");
            Assert.That(fromValue == Result<int, string>.Success(3), Is.True);
        }

        [Test]
        public void Result_ImplicitConversionFromE_IsTheSameAsFailure()
        {
            Result<int, string> fromError = "e1";
            Result<int, string> fromNull = (string)null;

            AssertFailure(fromError, "e1", "string to Result<int, string>");
            AssertFailure(fromNull, null, "null string to Result<int, string>");
            Assert.That(fromError == Result<int, string>.Failure("e1"), Is.True);
        }

        [Test]
        public void Result_ImplicitConversions_WhenTAndEAreTheSameType_ConvertFromTheSameType_SoTheyDoNotCompile_CS0457()
        {
            // Two user-defined conversions from int to Result<int, int>: a conversion from int is ambiguous
            // (CS0457), so Result<T, T> is built with Success / Failure only.
            var sameType = typeof(Result<int, int>).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "op_Implicit")
                .Select(m => m.GetParameters()[0].ParameterType)
                .ToArray();
            var differentTypes = typeof(Result<int, string>).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "op_Implicit")
                .Select(m => m.GetParameters()[0].ParameterType)
                .ToArray();

            Assert.That(sameType, Is.EqualTo(new[] { typeof(int), typeof(int) }));
            CollectionAssert.AreEquivalent(new[] { typeof(int), typeof(string) }, differentTypes);
        }

        // ---- default and state -------------------------------------------------------------------

        [Test]
        public void Result_Default_IsAFailureWithTheDefaultError_EqualToFailureOfDefault()
        {
            var withReferenceError = default(Result<int, string>);
            var withValueError = default(Result<string, int>);

            AssertFailure(withReferenceError, null, "default(Result<int, string>)");
            AssertFailure(withValueError, 0, "default(Result<string, int>)");
            AssertEquality(withReferenceError, Result<int, string>.Failure(null), true, "default(Result<int, string>) and Failure(null)");
            AssertEquality(withValueError, Result<string, int>.Failure(0), true, "default(Result<string, int>) and Failure(0)");
        }

        [Test]
        public void Result_IsSuccessAndIsFailure_AreComplementary()
        {
            foreach (var result in new[] { Result<int, string>.Success(3), Result<int, string>.Failure("e1"), default(Result<int, string>) })
            {
                Assert.That(result.IsFailure, Is.EqualTo(!result.IsSuccess));
            }
        }

        // ---- accessors ---------------------------------------------------------------------------

        [Test]
        public void Result_Value_OnFailure_ThrowsInvalidOperationExceptionWithThisMessage()
        {
            var thrown = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Failure("e1").Value; });

            Assert.That(thrown.Message, Is.EqualTo(ValueMessage));
            Assert.That(Reading(() => default(Result<int, string>).Value), Is.EqualTo("System.InvalidOperationException: " + ValueMessage), "default");
            Assert.That(Result<int, string>.Success(3).Value, Is.EqualTo(3), "on a success");
        }

        [Test]
        public void Result_Error_OnSuccess_ThrowsInvalidOperationExceptionWithThisMessage()
        {
            var thrown = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Success(3).Error; });

            Assert.That(thrown.Message, Is.EqualTo(ErrorMessage));
            Assert.That(Reading(() => Result<string, string>.Success(null).Error), Is.EqualTo("System.InvalidOperationException: " + ErrorMessage), "a success with a null value");
            Assert.That(Result<int, string>.Failure("e1").Error, Is.EqualTo("e1"), "on a failure");
        }

        // ---- equality ----------------------------------------------------------------------------

        [Test]
        public void Result_Equality_SameStateAndEqualPayloads_AreEqual_ThroughEveryEntryPoint()
        {
            AssertEquality(Result<int, string>.Success(1), Result<int, string>.Success(1), true, "Success(1), Success(1)");
            AssertEquality(Result<int, string>.Success(1), Result<int, string>.Success(2), false, "Success(1), Success(2)");
            AssertEquality(Result<int, string>.Failure("a"), Result<int, string>.Failure("a"), true, "Failure(a), Failure(a)");
            AssertEquality(Result<int, string>.Failure("a"), Result<int, string>.Failure("b"), false, "Failure(a), Failure(b)");
            AssertEquality(Result<int, string>.Failure(null), Result<int, string>.Failure(null), true, "Failure(null), Failure(null)");
            AssertEquality(Result<int, string>.Failure("a"), Result<int, string>.Failure(null), false, "Failure(a), Failure(null)");
            AssertEquality(Result<string, string>.Success(null), Result<string, string>.Success(null), true, "Success(null), Success(null)");
            AssertEquality(Result<string, string>.Success(null), Result<string, string>.Success("a"), false, "Success(null), Success(a)");
        }

        [Test]
        public void Result_Equality_PayloadsCompareByTheDefaultEqualityComparer_SoArraysCompareByReference()
        {
            var items = new[] { 1, 2 };
            AssertEquality(Result<int[], string>.Success(items), Result<int[], string>.Success(items), true, "the same array");
            AssertEquality(Result<int[], string>.Success(items), Result<int[], string>.Success(new[] { 1, 2 }), false, "an equal array");

            AssertEquality(Result<Name, string>.Success(new Name("a")), Result<Name, string>.Success(new Name("a")), true, "Equals override of the value");
            AssertEquality(Result<int, Name>.Failure(new Name("a")), Result<int, Name>.Failure(new Name("a")), true, "Equals override of the error");
            AssertEquality(Result<int, string>.Failure(new string(new[] { 'e', '1' })), Result<int, string>.Failure("e1"), true, "two string instances");
        }

        [Test]
        public void Result_Equality_SuccessNeverEqualsFailure_EvenWithEqualPayloads()
        {
            AssertEquality(Result<int, int>.Success(5), Result<int, int>.Failure(5), false, "Success(5), Failure(5)");
            AssertEquality(Result<int, int>.Success(0), default(Result<int, int>), false, "Success(0), default");
            AssertEquality(Result<string, string>.Success(null), Result<string, string>.Failure(null), false, "Success(null), Failure(null)");
        }

        [Test]
        public void Result_EqualsObject_IsTrueOnlyForAnEqualBoxedResultOfTheSameClosedType()
        {
            var ok = Result<int, string>.Success(3);

            Assert.That(ok.Equals((object)Result<int, string>.Success(3)), Is.True, "an equal boxed Result<int, string>");
            Assert.That(ok.Equals((object)Result<int, string>.Success(4)), Is.False, "a different boxed Result<int, string>");
            Assert.That(ok.Equals((object)Result<long, string>.Success(3L)), Is.False, "Result<long, string> with an equal payload");
            Assert.That(ok.Equals((object)Result<int, object>.Success(3)), Is.False, "Result<int, object> with the same payload");
            Assert.That(ok.Equals((object)3), Is.False, "the payload itself");
            Assert.That(ok.Equals(null), Is.False, "null");
            Assert.That(Result<int, string>.Failure("e1").Equals((object)"e1"), Is.False, "the error itself");
        }

        // ---- hash code ---------------------------------------------------------------------------

        [Test]
        public void Result_GetHashCode_IsTheHashCodeOfThePayloadOfTheCurrentState()
        {
            Assert.That(Result<int, string>.Success(5).GetHashCode(), Is.EqualTo(5.GetHashCode()), "a value type value");
            Assert.That(Result<string, string>.Success("v").GetHashCode(), Is.EqualTo("v".GetHashCode()), "a reference type value");
            Assert.That(Result<int, string>.Failure("e1").GetHashCode(), Is.EqualTo("e1".GetHashCode()), "a reference type error");
            Assert.That(Result<string, int>.Failure(7).GetHashCode(), Is.EqualTo(7.GetHashCode()), "a value type error");
            Assert.That(Result<Name, string>.Success(new Name("a")).GetHashCode(), Is.EqualTo(new Name("a").GetHashCode()), "a GetHashCode override");
        }

        [Test]
        public void Result_GetHashCode_IsZeroForANullPayload()
        {
            Assert.That(Result<string, string>.Success(null).GetHashCode(), Is.EqualTo(0), "Success(null)");
            Assert.That(Result<string, string>.Failure(null).GetHashCode(), Is.EqualTo(0), "Failure(null)");
            Assert.That(default(Result<int, string>).GetHashCode(), Is.EqualTo(0), "default");
        }

        [Test]
        public void Result_GetHashCode_SuccessAndFailureWithTheSamePayload_HaveTheSameHashCode_AndAreNotEqual()
        {
            var success = Result<int, int>.Success(5);
            var failure = Result<int, int>.Failure(5);

            Assert.That(success.GetHashCode(), Is.EqualTo(failure.GetHashCode()));
            Assert.That(success.Equals(failure), Is.False);
        }

        [Test]
        public void Result_GetHashCode_EqualResultsHaveEqualHashCodes()
        {
            Assert.That(Result<int, string>.Success(1).GetHashCode(), Is.EqualTo(Result<int, string>.Success(1).GetHashCode()));
            Assert.That(Result<int, string>.Failure("e1").GetHashCode(), Is.EqualTo(Result<int, string>.Failure(new string(new[] { 'e', '1' })).GetHashCode()));
        }

        // ---- ToString ----------------------------------------------------------------------------

        [Test]
        public void Result_ToString_IsNotOverridden_ItPrintsTheTypeName()
        {
            var declaredBy = typeof(Result<int, string>).GetMethod("ToString", Type.EmptyTypes).DeclaringType;

            Assert.That(declaredBy, Is.EqualTo(typeof(ValueType)));

            // ValueType.ToString prints the type name in the runtime's own format:
            // Type.ToString() on CoreCLR, Type.FullName (assembly-qualified type arguments) on Mono and IL2CPP.
            var type = typeof(Result<int, string>);
            var success = Result<int, string>.Success(3).ToString();
            Assert.That(success, Is.EqualTo(type.ToString()).Or.EqualTo(type.FullName));
            Assert.That(Result<int, string>.Failure("e1").ToString(), Is.EqualTo(success));
        }

        // ---- Unit --------------------------------------------------------------------------------

        [Test]
        public void Unit_Value_IsTheDefault_AndItsOnlyField_NextToTheEqualityMembers()
        {
            var members = typeof(Unit).GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Select(m => m.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            var field = typeof(Unit).GetField("Value", BindingFlags.Public | BindingFlags.Static);

            // 1.6.0 had Value alone; #102 added Equals(object), GetHashCode and the two operators. IEquatable<Unit>.Equals
            // is implemented explicitly, so it is not a public member.
            Assert.That(members, Is.EqualTo(new[] { "Equals", "GetHashCode", "Value", "op_Equality", "op_Inequality" }));
            Assert.That(field.FieldType, Is.EqualTo(typeof(Unit)));
            Assert.That(field.IsInitOnly, Is.True, "static readonly");
            Assert.That(Unit.Value.Equals(default(Unit)), Is.True);
            Assert.That(Result<Unit, string>.Success(Unit.Value) == Result<Unit, string>.Success(default), Is.True);
        }

        [Test]
        public void Unit_IsAReadonlyEmptyStruct_WithIEquatableAndOperators_AndTheToStringOfValueType()
        {
            var type = typeof(Unit);

            Assert.That(type.IsValueType, Is.True);
            Assert.That(type.GetCustomAttributes(false).Select(a => a.GetType().Name).Contains("IsReadOnlyAttribute"), Is.True, "a readonly struct (#102)");
            Assert.That(type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance), Is.Empty, "no instance fields");
            Assert.That(typeof(IEquatable<Unit>).IsAssignableFrom(type), Is.True, "IEquatable<Unit> (#102)");
            Assert.That(type.GetInterfaces(), Is.EqualTo(new[] { typeof(IEquatable<Unit>) }), "no other interface");
            Assert.That(type.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name.StartsWith("op_", StringComparison.Ordinal)).Select(m => m.Name).OrderBy(name => name, StringComparer.Ordinal),
                Is.EqualTo(new[] { "op_Equality", "op_Inequality" }), "== and != (#102)");
            Assert.That(type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.Name == "Equals").Select(m => m.GetParameters().Single().ParameterType),
                Is.EqualTo(new[] { typeof(object) }), "no public Equals(Unit): IEquatable<Unit>.Equals is explicit (#102)");
            Assert.That(type.GetMethod("Equals", new[] { typeof(object) }).DeclaringType, Is.EqualTo(type), "Equals(object) is Unit's own (#102)");
            Assert.That(type.GetMethod("GetHashCode", Type.EmptyTypes).DeclaringType, Is.EqualTo(type), "GetHashCode is Unit's own (#102)");
            Assert.That(type.GetMethod("ToString", Type.EmptyTypes).DeclaringType, Is.EqualTo(typeof(ValueType)), "ToString is ValueType.ToString (#90)");
            Assert.That(Unit.Value.Equals((object)default(Unit)), Is.True, "two Units are equal");
            Assert.That(Unit.Value.Equals(null), Is.False);
        }

        [Test]
        public void Unit_EqualityMembers_EveryUnitIsEqual()
        {
            var made = new Unit();
            var left = Unit.Value;
            var right = default(Unit);
            object boxed = made;
            IEquatable<Unit> equatable = left;

            Assert.That(Unit.Value == default, Is.True, "Unit.Value == default");
            Assert.That(left == right, Is.True, "==");
            Assert.That(left != right, Is.False, "!=");
            Assert.That(equatable.Equals(made), Is.True, "IEquatable<Unit>.Equals");
            Assert.That(equatable.Equals(default), Is.True, "IEquatable<Unit>.Equals(default): the parameter is a Unit");
            Assert.That(left.Equals(boxed), Is.True, "Equals(object), a boxed Unit");
            Assert.That(left.Equals((object)null), Is.False, "Equals(object), null");
        }

        [Test]
        public void Unit_GetHashCode_IsZero_AndSoIsTheHashCodeOfAResultOrMaybeThatHoldsOne()
        {
            // 1.6.0 returned ValueType.GetHashCode(), a non-zero value per process; 0 needs no box (#102).
            object boxed = default(Unit);

            Assert.That(Unit.Value.GetHashCode(), Is.EqualTo(0), "Unit.Value");
            Assert.That(new Unit().GetHashCode(), Is.EqualTo(0), "new Unit()");
            Assert.That(boxed.GetHashCode(), Is.EqualTo(0), "a boxed Unit");
            Assert.That(EqualityComparer<Unit>.Default.GetHashCode(Unit.Value), Is.EqualTo(0), "EqualityComparer<Unit>.Default");
            Assert.That(Result<Unit, string>.Success(Unit.Value).GetHashCode(), Is.EqualTo(0), "Result<Unit, E>.Success(Unit.Value)");
            Assert.That(Maybe<Unit>.From(Unit.Value).GetHashCode(), Is.EqualTo(0), "Maybe<Unit>.From(Unit.Value)");
        }

        /// <summary>Generic code that needs IEquatable&lt;T&gt;, as MemoryExtensions.SequenceEqual does.</summary>
        private static bool EqualsByIEquatable<T>(T left, T right)
            where T : IEquatable<T>
        {
            return left.Equals(right);
        }

        private static bool EqualsByComparer<T>(T left, T right)
        {
            return EqualityComparer<T>.Default.Equals(left, right);
        }

        [Test]
        public void Unit_GenericCodeConstrainedToIEquatable_AcceptsUnit_AndAgreesWithTheComparerAndObjectEquals()
        {
            // Code constrained to IEquatable<T> did not compile with Unit before #102; where an overload without
            // the constraint took the call, the call may now bind to the constrained one, and they agree.
            Assert.That(EqualsByIEquatable(Unit.Value, default(Unit)), Is.True, "where T : IEquatable<T>");
            Assert.That(EqualsByComparer(Unit.Value, default(Unit)), Is.True, "EqualityComparer<T>.Default");
            Assert.That(((object)Unit.Value).Equals(default(Unit)), Is.True, "object.Equals");
            Assert.That(new[] { Unit.Value, default(Unit) }.Contains(new Unit()), Is.True, "Enumerable.Contains");
            Assert.That(Array.IndexOf(new[] { Unit.Value, default(Unit) }, new Unit()), Is.EqualTo(0), "Array.IndexOf");
        }

        // Unit's equality and hash code as callers see them (#102). These hold for the plain struct of 1.6.0 and
        // must hold for the readonly IEquatable<Unit> struct: every Unit equals every other, boxed or not, and
        // nothing else; one hash code for all of them.

        /// <summary>TypeAttributes.Serializable, the flag [Serializable] sets; .NET 8 marks the name obsolete (SYSLIB0050).</summary>
        private const int SerializableFlag = 0x2000;

        /// <summary>A struct without IEquatable, like Unit before #102: the control of the comparer probe.</summary>
        private struct NotEquatable
        {
        }

        [Test]
        public void Unit_Equals_EveryUnitEqualsEveryOther_BoxedOrNot()
        {
            var made = new Unit();
            object boxed = Unit.Value;
            object otherBox = default(Unit);
            Unit? some = Unit.Value;

            Assert.That(default(Unit).Equals(Unit.Value), Is.True, "default(Unit).Equals(Unit.Value)");
            Assert.That(Unit.Value.Equals(made), Is.True, "Unit.Value.Equals(new Unit())");
            Assert.That(made.Equals(default(Unit)), Is.True, "new Unit().Equals(default(Unit))");
            Assert.That(Unit.Value.Equals(boxed), Is.True, "a Unit equals a boxed Unit");
            Assert.That(boxed.Equals(otherBox), Is.True, "two boxed Units are equal");
            Assert.That(Equals(boxed, otherBox), Is.True, "object.Equals(boxed, boxed)");
            Assert.That(ReferenceEquals(boxed, otherBox), Is.False, "two boxes are two objects");
            Assert.That(Unit.Value.Equals(some), Is.True, "a Unit? with a value, boxed as a Unit");
            Assert.That(EqualityComparer<Unit>.Default.Equals(Unit.Value, made), Is.True, "EqualityComparer<Unit>.Default");
            Assert.That(boxed, Is.EqualTo(Unit.Value), "NUnit's equality");
        }

        [Test]
        public void Unit_Equals_IsFalseForNullAndForAnythingThatIsNotAUnit()
        {
            Unit? none = null;
            object boxedResult = Result<Unit, string>.Success(Unit.Value);

            Assert.That(Unit.Value.Equals(null), Is.False, "null");
            Assert.That(Unit.Value.Equals(none), Is.False, "a Unit? without a value");
            Assert.That(Unit.Value.Equals((object)0), Is.False, "a boxed int");
            Assert.That(Unit.Value.Equals(string.Empty), Is.False, "a string");
            Assert.That(Unit.Value.Equals((object)default(NotEquatable)), Is.False, "another empty struct");
            Assert.That(Unit.Value.Equals(boxedResult), Is.False, "a boxed Result<Unit, string>");
            Assert.That(((object)Unit.Value).Equals(null), Is.False, "a boxed Unit and null");
        }

        [Test]
        public void Unit_Equals_OfTheDefaultLiteral_IsFalse_BecauseTheLiteralBecomesANullObject()
        {
            // Equals(object) is the only Equals that takes one argument, so the literal default is a null object.
            // A public Equals(Unit) would bind this call to itself and return true, so #102 implements
            // IEquatable<Unit>.Equals explicitly instead, and the call keeps binding to Equals(object).
            Assert.That(Unit.Value.Equals(default), Is.False, "Unit.Value.Equals(default)");
            Assert.That(default(Unit).Equals(default), Is.False, "default(Unit).Equals(default)");
        }

        [Test]
        public void Unit_GetHashCode_IsOneValueForEveryUnit_BoxedOrNot_AndForEveryCall()
        {
            var hash = Unit.Value.GetHashCode();
            object boxed = default(Unit);

            Assert.That(Unit.Value.GetHashCode(), Is.EqualTo(hash), "a second call");
            Assert.That(default(Unit).GetHashCode(), Is.EqualTo(hash), "default(Unit)");
            Assert.That(new Unit().GetHashCode(), Is.EqualTo(hash), "new Unit()");
            Assert.That(boxed.GetHashCode(), Is.EqualTo(hash), "a boxed Unit");
            Assert.That(EqualityComparer<Unit>.Default.GetHashCode(default(Unit)), Is.EqualTo(hash), "EqualityComparer<Unit>.Default");
            Assert.That(new HashSet<Unit> { Unit.Value, default(Unit), new Unit() }.Count, Is.EqualTo(1), "a HashSet<Unit> holds one Unit");
            var byUnit = new Dictionary<Unit, string> { [Unit.Value] = "first" };
            byUnit[default(Unit)] = "second";
            Assert.That(byUnit.Count, Is.EqualTo(1), "a Dictionary<Unit, string> has one key");
            Assert.That(byUnit[new Unit()], Is.EqualTo("second"));
        }

        [Test]
        public void Unit_AsAPayload_ComparesAndHashesLikeAnyOtherPayload()
        {
            var ok = Result<Unit, string>.Success(Unit.Value);
            var okAgain = Result<Unit, string>.Success(default);
            var err = Result<Unit, string>.Failure("e1");

            Assert.That(ok == okAgain, Is.True, "Success == Success");
            Assert.That(ok != okAgain, Is.False, "Success != Success");
            Assert.That(ok.Equals(okAgain), Is.True, "Success.Equals(Success)");
            Assert.That(ok.Equals((object)okAgain), Is.True, "Success.Equals(boxed Success)");
            Assert.That(ok == err, Is.False, "Success == Failure");
            Assert.That(ok != err, Is.True, "Success != Failure");
            Assert.That(err == Result<Unit, string>.Failure("e1"), Is.True, "Failure == Failure, same error");
            Assert.That(err == Result<Unit, string>.Failure("e2"), Is.False, "Failure == Failure, another error");
            Assert.That(default(Result<Unit, string>) == Result<Unit, string>.Failure(null), Is.True, "default is Failure(default)");
            Assert.That(Result.Combine(ok, okAgain) == ok, Is.True, "Combine of two successes");
            Assert.That(EqualityComparer<Result<Unit, string>>.Default.Equals(ok, okAgain), Is.True, "the comparer of Result<Unit, string>");
            Assert.That(ok.GetHashCode(), Is.EqualTo(Unit.Value.GetHashCode()), "the hash code of a success is Unit's");
            Assert.That(ok.GetHashCode(), Is.EqualTo(okAgain.GetHashCode()), "equal results, equal hash codes");

            var some = Maybe<Unit>.From(Unit.Value);
            Assert.That(some == Maybe<Unit>.From(default), Is.True, "From(Unit) == From(Unit)");
            Assert.That(some == Maybe<Unit>.None, Is.False, "From(Unit) == None");
            Assert.That(some.Equals((object)Maybe<Unit>.From(default)), Is.True, "From(Unit).Equals(boxed From(Unit))");
            Assert.That(some.GetHashCode(), Is.EqualTo(Unit.Value.GetHashCode()), "the hash code of a value is Unit's");
        }

        [Test]
        public void Unit_ToString_PrintsTheFullNameOfTheType()
        {
            // ValueType.ToString; Unit is not generic, so CoreCLR, Mono and IL2CPP print the same name (#90 owns it).
            Assert.That(Unit.Value.ToString(), Is.EqualTo("NOPE.Runtime.Core.Unit"));
            Assert.That(((object)default(Unit)).ToString(), Is.EqualTo("NOPE.Runtime.Core.Unit"), "boxed");
            Assert.That(string.Format("{0}", Unit.Value), Is.EqualTo("NOPE.Runtime.Core.Unit"), "formatted");
        }

        [Test]
        public void Unit_Metadata_ASealedSequentialStructWithoutInstanceFields_NotSerializable()
        {
            // What a serializer sees: no instance field to write (JsonUtility writes {}), no [Serializable], and
            // the one static field Value. The layout is sequential, the C# default for a struct.
            var type = typeof(Unit);

            Assert.That(type.IsValueType, Is.True, "a struct");
            Assert.That(type.IsSealed, Is.True, "sealed, as every struct");
            Assert.That(type.IsLayoutSequential, Is.True, "sequential layout");
            Assert.That((int)type.Attributes & SerializableFlag, Is.EqualTo(0), "no [Serializable]");
            Assert.That(type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance), Is.Empty, "no instance fields");
            Assert.That(type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Select(f => f.Name), Is.EqualTo(new[] { "Value" }), "one static field");
        }

        [Test]
        public void Unit_DefaultEqualityComparer_IsTheGenericComparer_NotTheObjectComparerThatBoxes()
        {
            // The probe of docs/design/01-runtime-performance.md, P-7: the comparer every runtime picks for Unit.
            // The control is a struct without IEquatable, which gets ObjectEqualityComparer (it boxes) everywhere.
            // Before #102 Unit got that one too; with IEquatable<Unit> it gets the comparer of int. This test runs on
            // .NET (CoreCLR) and in every Unity job (Mono, IL2CPP).
            Assert.That(EqualityComparer<NotEquatable>.Default.GetType().Name, Is.EqualTo("ObjectEqualityComparer`1"), "the control");
            Assert.That(EqualityComparer<int>.Default.GetType().Name, Is.EqualTo("GenericEqualityComparer`1"), "an IEquatable<T> struct");
            Assert.That(EqualityComparer<Unit>.Default.GetType().Name, Is.EqualTo("GenericEqualityComparer`1"), "Unit (#102)");
            Assert.That(EqualityComparer<Unit>.Default.GetType().Name, Is.Not.EqualTo("ObjectEqualityComparer`1"), "Unit, not the comparer that boxes");
        }
    }
}
