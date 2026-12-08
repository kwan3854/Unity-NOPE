// Async rows A1..A6 on UniTask. A chain of depth n is n async UniTask methods: level k awaits level k - 1 and adds
// 1 (`return await Level(k - 1) + 1`); level 1 is the innermost one and decides what happens:
//   Ok               returns x + 1 without awaiting anything: every await above it sees a completed UniTask (A1)
//   Pending          awaits Gate.Wait(), which really suspends; the driver then completes the gate (A2, A4)
//   ThrowIfCanceled  ct.ThrowIfCancellationRequested() on a cancelled token, synchronously (A3)
//   Throw            throw new InvalidOperationException("x"), synchronously (A6, thrown)
// The result rows (A5, A6 as a value) return the struct R through the same chain and check it at every level.
//
// Suspension uses Gate, a reusable IUniTaskSource<int> built on UniTaskCompletionSourceCore (the pattern of
// UniTask's own pooled sources), instead of UniTask.Yield(): completing the gate runs the continuations inline,
// so one operation is "start the chain, suspend once at the bottom, resume every level" without waiting for a
// player-loop tick, and thousands of operations fit in a frame. Cancelling it (TrySetCanceled) is what UniTask's
// own sources do when their token fires while pending (e.g. UniTask.Yield(ct), UniTask.Delay(ct)).
//
// The driver (the "top") is a plain method: it starts the chain, completes the gate if the row suspends, reads
// the result with GetAwaiter().GetResult() inside one try/catch. The same driver runs every row, including the
// success rows, so a difference between rows is the difference between the chains.
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace ExceptionCost
{
    public sealed class Gate : IUniTaskSource<int>
    {
        private UniTaskCompletionSourceCore<int> _core;
        private bool _pending;

        public UniTask<int> Wait()
        {
            _core.Reset();
            _pending = true;
            return new UniTask<int>(this, _core.Version);
        }

        public void Release(int value)
        {
            if (!_pending) return;
            _pending = false;
            _core.TrySetResult(value);
        }

        public void Cancel(CancellationToken token)
        {
            if (!_pending) return;
            _pending = false;
            _core.TrySetCanceled(token);
        }

        public int GetResult(short token) => _core.GetResult(token);
        void IUniTaskSource.GetResult(short token) => _core.GetResult(token);
        public UniTaskStatus GetStatus(short token) => _core.GetStatus(token);
        public UniTaskStatus UnsafeGetStatus() => _core.UnsafeGetStatus();
        public void OnCompleted(Action<object> continuation, object state, short token) => _core.OnCompleted(continuation, state, token);
    }

    public enum Leaf { Ok, Pending, ThrowIfCanceled, Throw }
    public enum RLeaf { SuppressCompleted, SuppressPending, FailValue }
    public enum Completion { None, Release, Cancel }

    public static class UniTaskRows
    {
        public const int CancelMark = 200000;
        public const int CanceledCode = -1;
        public static readonly Gate Gate = new Gate();
        private static readonly CancellationTokenSource CanceledSource = NewCanceledSource();
        public static CancellationToken Canceled => CanceledSource.Token;

        private static CancellationTokenSource NewCanceledSource()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();
            return cts;
        }

        public static async UniTask<int> Level(int level, int x, Leaf leaf, CancellationToken ct)
        {
            if (level > 1) return await Level(level - 1, x, leaf, ct) + 1;
            switch (leaf)
            {
                case Leaf.Pending:
                    return await Gate.Wait() + 1;
                case Leaf.ThrowIfCanceled:
                    ct.ThrowIfCancellationRequested();
                    return x + 1;
                case Leaf.Throw:
                    throw new InvalidOperationException("x");
                default:
                    return x + 1;
            }
        }

        public static async UniTask<R> RLevel(int level, int x, RLeaf leaf, CancellationToken ct)
        {
            if (level > 1)
            {
                R r = await RLevel(level - 1, x, leaf, ct);
                if (!r.Ok) return r;
                return R.Success(r.Value + 1);
            }
            switch (leaf)
            {
                case RLeaf.SuppressCompleted:
                {
                    // An operation that is already cancelled, as UniTask's own factories return it for a cancelled
                    // token (UniTask.FromCanceled(token)); SuppressCancellationThrow turns it into a value.
                    var (canceled, value) = await UniTask.FromCanceled<int>(ct).SuppressCancellationThrow();
                    return canceled ? R.Fail(CanceledCode) : R.Success(value + 1);
                }
                case RLeaf.SuppressPending:
                {
                    var (canceled, value) = await Gate.Wait().SuppressCancellationThrow();
                    return canceled ? R.Fail(CanceledCode) : R.Success(value + 1);
                }
                default:
                    return R.Fail(x);
            }
        }

        public static long Run(int n, int levels, Leaf leaf, Completion completion)
        {
            CancellationToken ct = leaf == Leaf.ThrowIfCanceled ? Canceled : CancellationToken.None;
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try
                {
                    UniTask<int> t = Level(levels, x, leaf, ct);
                    if (completion == Completion.Release) Gate.Release(x);
                    else if (completion == Completion.Cancel) Gate.Cancel(Canceled);
                    s += t.GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    s += x + CancelMark;
                }
                catch (InvalidOperationException)
                {
                    s += x + SyncRows.FailMark;
                }
            }
            return s;
        }

        public static long RunR(int n, int levels, RLeaf leaf, Completion completion)
        {
            CancellationToken ct = Canceled;
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                int x = i & 1023;
                try
                {
                    UniTask<R> t = RLevel(levels, x, leaf, ct);
                    if (completion == Completion.Release) Gate.Release(x);
                    else if (completion == Completion.Cancel) Gate.Cancel(Canceled);
                    R r = t.GetAwaiter().GetResult();
                    s += r.Ok ? r.Value : r.Error == CanceledCode ? x + CancelMark : r.Error + SyncRows.FailMark;
                }
                catch (OperationCanceledException)
                {
                    s += x + CancelMark;
                }
                catch (InvalidOperationException)
                {
                    s += x + SyncRows.FailMark;
                }
            }
            return s;
        }
    }
}
