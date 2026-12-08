using System;
using System.Collections.Generic;
using System.Threading;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class ScriptedTests
    {
        private static readonly Exception Fault = new InvalidOperationException("boom");
        private static readonly OperationCanceledException Cancel = new OperationCanceledException(CancelTokens.Create("scripted token"));

        /// <summary>Records what a scripted input does to its source.</summary>
        private sealed class Recorder : IManualSource<int>, IManualVoidSource
        {
            public readonly List<string> Calls = new List<string>();

            public bool IsCompleted => Calls.Count > 0;

            public int AwaitCount => 3;

            public void SetResult(int value) => Calls.Add("SetResult(" + value + ")");

            public void SetResult() => Calls.Add("SetResult()");

            public void SetException(Exception exception) => Calls.Add("SetException(" + exception.Message + ")");

            public void SetCanceled(CancellationToken token) => Calls.Add("SetCanceled(" + Describe.Token(token) + ")");
        }

        private static Scripted<int> Input(AsyncMode mode) => new Scripted<int>("callback", mode, 5, Fault, Cancel);

        [Test]
        public void AsyncModes_ListTheStatesOfTasksAndCallbacks()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    AsyncMode.CompletedValue, AsyncMode.PendingValue, AsyncMode.CompletedFault, AsyncMode.PendingFault,
                    AsyncMode.CompletedCancel, AsyncMode.PendingCancel,
                },
                AsyncModes.ForTasks);
            CollectionAssert.AreEqual(
                new[]
                {
                    AsyncMode.CompletedValue, AsyncMode.PendingValue, AsyncMode.CompletedFault, AsyncMode.PendingFault,
                    AsyncMode.CompletedCancel, AsyncMode.PendingCancel, AsyncMode.SyncThrow, AsyncMode.SyncCancel,
                },
                AsyncModes.ForAsyncCallbacks);
            CollectionAssert.AreEqual(new[] { AsyncMode.CompletedValue, AsyncMode.SyncThrow, AsyncMode.SyncCancel }, AsyncModes.ForSyncCallbacks);
        }

        [TestCase(AsyncMode.CompletedValue, false, true, false, false)]
        [TestCase(AsyncMode.PendingValue, true, true, false, false)]
        [TestCase(AsyncMode.CompletedFault, false, false, false, false)]
        [TestCase(AsyncMode.PendingFault, true, false, false, false)]
        [TestCase(AsyncMode.CompletedCancel, false, false, true, false)]
        [TestCase(AsyncMode.PendingCancel, true, false, true, false)]
        [TestCase(AsyncMode.SyncThrow, false, false, false, true)]
        [TestCase(AsyncMode.SyncCancel, false, false, true, true)]
        public void AsyncModes_ClassifyEveryMode(AsyncMode mode, bool pending, bool value, bool cancel, bool throwsBeforeReturning)
        {
            Assert.AreEqual(pending, AsyncModes.IsPending(mode));
            Assert.AreEqual(value, AsyncModes.IsValue(mode));
            Assert.AreEqual(cancel, AsyncModes.IsCancel(mode));
            Assert.AreEqual(throwsBeforeReturning, AsyncModes.ThrowsBeforeReturning(mode));
        }

        [Test]
        public void AScriptedInput_KnowsWhatItIs()
        {
            var input = Input(AsyncMode.PendingFault);

            Assert.AreEqual("callback", input.Role);
            Assert.AreEqual(AsyncMode.PendingFault, input.Mode);
            Assert.AreEqual(5, input.Value);
            Assert.AreSame(Fault, input.Fault);
            Assert.AreSame(Cancel, input.Cancel);
        }

        [TestCase(AsyncMode.CompletedValue, "SetResult(5)")]
        [TestCase(AsyncMode.CompletedFault, "SetException(boom)")]
        [TestCase(AsyncMode.CompletedCancel, "SetCanceled(scripted token)")]
        public void ACompletedMode_CompletesTheSourceWhenItIsBound(AsyncMode mode, string call)
        {
            var input = Input(mode);
            var source = new Recorder();
            Assert.IsFalse(input.IsBound);
            Assert.IsFalse(input.IsPending);
            Assert.AreEqual(0, input.AwaitCount, "no task exists yet");

            input.Bind(source);

            Assert.IsTrue(input.IsBound);
            Assert.IsFalse(input.IsPending);
            Assert.AreEqual(3, input.AwaitCount, "the count of the source");
            CollectionAssert.AreEqual(new[] { call }, source.Calls);
        }

        [TestCase(AsyncMode.PendingValue, "SetResult(5)")]
        [TestCase(AsyncMode.PendingFault, "SetException(boom)")]
        [TestCase(AsyncMode.PendingCancel, "SetCanceled(scripted token)")]
        public void APendingMode_CompletesTheSourceWhenItIsReleased(AsyncMode mode, string call)
        {
            var input = Input(mode);
            var source = new Recorder();

            input.Bind(source);

            Assert.IsTrue(input.IsBound);
            Assert.IsTrue(input.IsPending);
            CollectionAssert.IsEmpty(source.Calls);

            input.Release();

            Assert.IsFalse(input.IsPending);
            CollectionAssert.AreEqual(new[] { call }, source.Calls);
        }

        [Test]
        public void Release_OfAnInputThatIsNotPending_Throws()
        {
            var unbound = Input(AsyncMode.PendingValue);
            var completed = Input(AsyncMode.CompletedValue);
            var released = Input(AsyncMode.PendingValue);
            completed.Bind(new Recorder());
            released.Bind(new Recorder());
            released.Release();

            var e = Assert.Throws<InvalidOperationException>(() => completed.Release());
            Assert.AreEqual("Not a pending input: callback (CompletedValue)", e.Message);
            Assert.Throws<InvalidOperationException>(() => unbound.Release());
            Assert.Throws<InvalidOperationException>(() => released.Release());
        }

        [Test]
        public void Bind_Twice_Throws()
        {
            var input = Input(AsyncMode.PendingValue);
            input.Bind(new Recorder());

            var e = Assert.Throws<InvalidOperationException>(() => input.Bind(new Recorder()));

            Assert.AreEqual("The task of callback was requested twice.", e.Message);
        }

        [Test]
        public void ThrowIfScripted_ThrowsForTheModesThatThrowBeforeATaskExists()
        {
            Assert.AreSame(Fault, Assert.Throws<InvalidOperationException>(() => Input(AsyncMode.SyncThrow).ThrowIfScripted()));
            Assert.AreSame(Cancel, Assert.Throws<OperationCanceledException>(() => Input(AsyncMode.SyncCancel).ThrowIfScripted()));
            foreach (var mode in AsyncModes.ForTasks)
            {
                Input(mode).ThrowIfScripted();
            }
        }

        [Test]
        public void AScriptedInputWithoutAResult_FollowsTheSameScript()
        {
            var completed = new ScriptedVoid("callback", AsyncMode.CompletedValue, Fault, Cancel);
            var pendingFault = new ScriptedVoid("callback", AsyncMode.PendingFault, Fault, Cancel);
            var completedSource = new Recorder();
            var pendingSource = new Recorder();

            completed.Bind(completedSource);
            pendingFault.Bind(pendingSource);

            CollectionAssert.AreEqual(new[] { "SetResult()" }, completedSource.Calls);
            CollectionAssert.IsEmpty(pendingSource.Calls);
            Assert.IsTrue(pendingFault.IsPending);
            pendingFault.Release();
            CollectionAssert.AreEqual(new[] { "SetException(boom)" }, pendingSource.Calls);
            Assert.Throws<InvalidOperationException>(() => completed.Bind(new Recorder()));
        }
    }
}
