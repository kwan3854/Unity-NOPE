// Analyzer probe (#146): an assembly that does not reference NOPE.Runtime. Its ruleset raises the NOPE
// rules to warnings, and the code has the shape of every rule, but the analyzer must not reach it: no
// line of this folder may appear in a Unity log with a NOPE rule.
using System;
using System.Threading.Tasks;

namespace NOPE.AnalyzerProbe.Unrelated
{
    public readonly struct Result<T, E>
    {
        public T Value => default;

        public static Result<T, E> Failure(E error) => default;

        public Result<T, E> Tap(Action<T> action) => this;

        public Result<TNew, E> Map<TNew>(Func<T, TNew> selector) => default;

        public Result<TNew, E> Map<TNew, TState>(TState state, Func<T, TState, TNew> selector) => default;
    }

    public readonly struct Maybe<T>
    {
        public static Maybe<T> From(T value) => default;
    }

    public sealed class Unrelated
    {
        private static Result<int, string> Save() => default;

        public void Ignored()
        {
            Save();
        }

        public int Unchecked() => Save().Value;

        public Result<int, string> Captured(int bonus) => Save().Map(x => x + bonus);

        public Maybe<UnityEngine.Texture2D> Wrapped(UnityEngine.Texture2D icon) => Maybe<UnityEngine.Texture2D>.From(icon);

        public async Task Swallowed()
        {
            try
            {
                await Task.Yield();
            }
            catch (Exception)
            {
            }
        }

        public void AsyncCallback()
        {
            _ = Save().Tap(new Action<int>(async x => await Task.Delay(x)));
        }

        public Result<int, string> DefaultResult() => default(Result<int, string>);

        public Result<int, string> NullArgument() => Result<int, string>.Failure(null);
    }
}
