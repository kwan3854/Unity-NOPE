using System;
using System.Collections.Generic;
using System.Threading;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class DescribeTests
    {
        [Test]
        public void Value_FormatsPlainValues()
        {
            Assert.AreEqual("null", Describe.Value(null));
            Assert.AreEqual("\"a\"", Describe.Value("a"));
            Assert.AreEqual("\"\"", Describe.Value(""));
            Assert.AreEqual("5", Describe.Value(5));
            Assert.AreEqual("-1.5", Describe.Value(-1.5));
            Assert.AreEqual("True", Describe.Value(true));
            Assert.AreEqual("Unit", Describe.Value(Unit.Value));
            Assert.AreEqual("PendingValue", Describe.Value(AsyncMode.PendingValue));
        }

        [Test]
        public void Value_FormatsTuplesAndSequences()
        {
            Assert.AreEqual("(1, \"a\")", Describe.Value((1, "a")));
            Assert.AreEqual("(1, 2, 3)", Describe.Value((1, 2, 3)));
            Assert.AreEqual("[]", Describe.Value(new int[0]));
            Assert.AreEqual("[1]", Describe.Value(new[] { 1 }));
            Assert.AreEqual("[1, 2]", Describe.Value(new List<int> { 1, 2 }));
            Assert.AreEqual("[[1], [2, 3]]", Describe.Value(new[] { new[] { 1 }, new[] { 2, 3 } }));
            Assert.AreEqual("[(1, null)]", Describe.Value(new[] { (1, (string)null) }));
        }

        [Test]
        public void Value_FormatsTheRegisteredResultAndMaybeTypes()
        {
            Assert.AreEqual("Success(3)", Describe.Value(Result<int, string>.Success(3)));
            Assert.AreEqual("Failure(\"e\")", Describe.Value(Result<int, string>.Failure("e")));
            Assert.AreEqual("Success(\"a\")", Describe.Value(Result<string, string>.Success("a")));
            Assert.AreEqual("Success(True)", Describe.Value(Result<bool, string>.Success(true)));
            Assert.AreEqual("Failure(7)", Describe.Value(Result<int, int>.Failure(7)));
            Assert.AreEqual("Success(Unit)", Describe.Value(Result<Unit, string>.Success(Unit.Value)));
            Assert.AreEqual("Success(null)", Describe.Value(Result<string, int>.Success(null)));
            Assert.AreEqual("Failure(7)", Describe.Value(Result<string, int>.Failure(7)));
            Assert.AreEqual("Some(3)", Describe.Value(Maybe<int>.From(3)));
            Assert.AreEqual("None", Describe.Value(Maybe<int>.None));
            Assert.AreEqual("Some(\"a\")", Describe.Value(Maybe<string>.From("a")));
            Assert.AreEqual("Some(False)", Describe.Value(Maybe<bool>.From(false)));
            Assert.AreEqual("[Success(1), Failure(\"e\")]", Describe.Value(new[] { Result<int, string>.Success(1), Result<int, string>.Failure("e") }));
        }

        [Test]
        public void Value_UsesToString_UntilAClosedTypeIsRegistered()
        {
            var result = Result<long, long>.Success(4);
            var maybe = Maybe<long>.From(4);
            Assert.AreEqual(result.ToString(), Describe.Value(result));
            Assert.AreEqual(maybe.ToString(), Describe.Value(maybe));

            Describe.RegisterResult<long, long>();
            Describe.RegisterMaybe<long>();

            Assert.AreEqual("Success(4)", Describe.Value(result));
            Assert.AreEqual("Failure(4)", Describe.Value(Result<long, long>.Failure(4)));
            Assert.AreEqual("Some(4)", Describe.Value(maybe));
            Assert.AreEqual("None", Describe.Value(Maybe<long>.None));
        }

        [Test]
        public void Result_AndMaybe_FormatAnyClosedType()
        {
            Assert.AreEqual("Success(1.5)", Describe.Result(Result<double, char>.Success(1.5)));
            Assert.AreEqual("Failure(x)", Describe.Result(Result<double, char>.Failure('x')));
            Assert.AreEqual("Some(1.5)", Describe.Maybe(Maybe<double>.From(1.5)));
            Assert.AreEqual("None", Describe.Maybe(Maybe<double>.None));
        }

        [Test]
        public void Exception_ShowsTypeAndMessage()
        {
            Assert.AreEqual("null", Describe.Exception(null));
            Assert.AreEqual("InvalidOperationException: boom", Describe.Exception(new InvalidOperationException("boom")));
        }

        [Test]
        public void Token_ShowsTheNameItWasCreatedWith()
        {
            var named = CancelTokens.Create("named token");
            var other = CancelTokens.Create("other named token");
            var unknown = new CancellationTokenSource().Token;

            Assert.AreEqual("no token", Describe.Token(CancellationToken.None));
            Assert.AreEqual("named token", Describe.Token(named));
            Assert.AreEqual("other named token", Describe.Token(other));
            Assert.AreEqual("unknown token", Describe.Token(unknown));
        }

        [Test]
        public void CancelTokens_AreCanceledAndDistinct()
        {
            var one = CancelTokens.Create("one");
            var two = CancelTokens.Create("two");

            Assert.IsTrue(one.IsCancellationRequested);
            Assert.AreNotEqual(one, two);
            Assert.AreEqual("one", CancelTokens.NameOf(one));
            Assert.AreEqual("two", CancelTokens.NameOf(two));
            Assert.IsNull(CancelTokens.NameOf(CancellationToken.None));
            Assert.IsNull(CancelTokens.NameOf(new CancellationTokenSource().Token));
        }
    }
}
