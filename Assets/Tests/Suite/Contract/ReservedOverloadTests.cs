#if NOPE_UNITASK || NOPE_AWAITABLE
using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Contract
{
    /// <summary>
    /// The overloads reserved for #105 (behavior-contract.md, section 10). A state overload of #81 whose callback
    /// returns a type parameter or void would also take a callback that returns a task: Map would carry the task as
    /// its value, Tap would drop it. For those 10 operators each backend has an overload with the callback type that
    /// #105 will use, obsolete as an error, hidden from IntelliSense, and with a body that only throws, so such a call
    /// does not compile (CS0619) and #105 can replace these methods without changing the binding of any call that
    /// compiles. Only an obsolete member can call them; the tests below are obsolete for that reason, and each call is
    /// wrapped in a delegate of the reserved overload's return type, so it pins the binding as well.
    /// </summary>
    public sealed class ReservedOverloadTests
    {
        private const string Message = "Reserved for #105: ";

        private const string State = "state";

        private static readonly Result<int, string> Ok = Result<int, string>.Success(1);

        private static readonly Maybe<int> Some = Maybe<int>.From(1);

        /// <summary>The operators that have a reserved overload, as declaring type and name.</summary>
        private static readonly string[] Operators =
        {
            "MaybeExtensions.Map", "MaybeExtensions.Match", "MaybeExtensions.Tap", "MaybeExtensions.ToResultWith",
            "ResultExtensions.Finally", "ResultExtensions.Map", "ResultExtensions.MapError", "ResultExtensions.Match",
            "ResultExtensions.Tap", "ResultExtensions.TapError",
        };

        private static void AssertReserved<T>(Func<T> call)
        {
            var exception = Assert.Throws<NotSupportedException>(() => call());
            Assert.That(exception.Message, Does.StartWith(Message));
        }

        /// <summary>
        /// The public static methods of the runtime that are obsolete as errors and return a task of the given backend:
        /// each is hidden from IntelliSense, gives the #105 message, and takes a TState right after its receiver.
        /// </summary>
        private static void AssertTheReservedOverloads(Func<Type, bool> isBackendTask)
        {
            var reserved = typeof(Result<int, string>).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(method => method.GetCustomAttribute<ObsoleteAttribute>() != null)
                .ToList();

            Assert.That(reserved.All(method => method.GetCustomAttribute<ObsoleteAttribute>().IsError), Is.True, "every obsolete member is an error");
            var ofBackend = reserved.Where(method => isBackendTask(method.ReturnType)).ToList();
            Assert.That(ofBackend.Select(method => method.DeclaringType.Name + "." + method.Name).OrderBy(name => name, StringComparer.Ordinal), Is.EqualTo(Operators));
            foreach (var method in ofBackend)
            {
                var name = method.DeclaringType.Name + "." + method.Name;
                Assert.That(method.GetCustomAttribute<ObsoleteAttribute>().Message, Does.StartWith(Message), name);
                Assert.That(method.GetCustomAttribute<EditorBrowsableAttribute>()?.State, Is.EqualTo(EditorBrowsableState.Never), name);
                var parameters = method.GetParameters();
                Assert.That(parameters[1].ParameterType.IsGenericParameter && parameters[1].ParameterType.Name == "TState", Is.True, name + ": the state follows the receiver");
                // Every callback is a Func whose last type argument, its return type, is a task of the backend.
                Assert.That(parameters.Skip(2).All(parameter => parameter.ParameterType.Name.StartsWith("Func`", StringComparison.Ordinal)
                    && isBackendTask(parameter.ParameterType.GetGenericArguments().Last())), Is.True, name + ": every callback returns a task");
            }
        }

#if NOPE_UNITASK
        private static bool IsUniTask(Type type) => type == typeof(UniTask) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(UniTask<>));

        [Test]
        public void ReservedForIssue105_UniTask_AreTheTenOperators_ObsoleteAsErrors_AndHidden()
        {
            AssertTheReservedOverloads(IsUniTask);
        }

        [Test]
        [Obsolete("Calls the overloads reserved for #105 on purpose; only an obsolete member can.")]
        public void ReservedForIssue105_UniTask_ACallbackThatReturnsATask_BindsTheReservedOverload_WhichThrows()
        {
            AssertReserved<UniTask<Result<int, string>>>(() => Ok.Map(State, static (x, s) => UniTask.FromResult(x + 1)));
            AssertReserved<UniTask<Result<int, string>>>(() => Ok.Tap(State, static (x, s) => UniTask.CompletedTask));
            AssertReserved<UniTask<int>>(() => Ok.Match(State, static (x, s) => UniTask.FromResult(x), static (e, s) => UniTask.FromResult(0)));
            AssertReserved<UniTask<Result<int, int>>>(() => Ok.MapError(State, static (e, s) => UniTask.FromResult(e.Length)));
            AssertReserved<UniTask<int>>(() => Ok.Finally(State, static (r, s) => UniTask.FromResult(1)));
            AssertReserved<UniTask<Result<int, string>>>(() => Ok.TapError(State, static (e, s) => UniTask.CompletedTask));
            AssertReserved<UniTask<Maybe<int>>>(() => Some.Map(State, static (x, s) => UniTask.FromResult(x + 1)));
            AssertReserved<UniTask<Maybe<int>>>(() => Some.Tap(State, static (x, s) => UniTask.CompletedTask));
            AssertReserved<UniTask<int>>(() => Some.Match(State, static (x, s) => UniTask.FromResult(x), static s => UniTask.FromResult(0)));
            AssertReserved<UniTask<Result<int, string>>>(() => Some.ToResultWith(State, static s => UniTask.FromResult(s)));
        }
#endif

#if NOPE_AWAITABLE
        private static bool IsAwaitable(Type type) => type == typeof(Awaitable) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Awaitable<>));

        [Test]
        public void ReservedForIssue105_Awaitable_AreTheTenOperators_ObsoleteAsErrors_AndHidden()
        {
            AssertTheReservedOverloads(IsAwaitable);
        }

        [Test]
        [Obsolete("Calls the overloads reserved for #105 on purpose; only an obsolete member can.")]
        public void ReservedForIssue105_Awaitable_ACallbackThatReturnsATask_BindsTheReservedOverload_WhichThrows()
        {
            // The callbacks never run: the reserved overloads throw before they could.
            AssertReserved<Awaitable<Result<int, string>>>(() => Ok.Map(State, static (x, s) => (Awaitable<int>)null));
            AssertReserved<Awaitable<Result<int, string>>>(() => Ok.Tap(State, static (x, s) => (Awaitable)null));
            AssertReserved<Awaitable<int>>(() => Ok.Match(State, static (x, s) => (Awaitable<int>)null, static (e, s) => (Awaitable<int>)null));
            AssertReserved<Awaitable<Result<int, int>>>(() => Ok.MapError(State, static (e, s) => (Awaitable<int>)null));
            AssertReserved<Awaitable<int>>(() => Ok.Finally(State, static (r, s) => (Awaitable<int>)null));
            AssertReserved<Awaitable<Result<int, string>>>(() => Ok.TapError(State, static (e, s) => (Awaitable)null));
            AssertReserved<Awaitable<Maybe<int>>>(() => Some.Map(State, static (x, s) => (Awaitable<int>)null));
            AssertReserved<Awaitable<Maybe<int>>>(() => Some.Tap(State, static (x, s) => (Awaitable)null));
            AssertReserved<Awaitable<int>>(() => Some.Match(State, static (x, s) => (Awaitable<int>)null, static s => (Awaitable<int>)null));
            AssertReserved<Awaitable<Result<int, string>>>(() => Some.ToResultWith(State, static s => (Awaitable<string>)null));
        }
#endif
    }
}
#endif
