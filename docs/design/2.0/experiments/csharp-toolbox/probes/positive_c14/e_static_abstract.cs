// Probe E (C# 14 / Unity 7): C# 11 static abstract interface members.
// Enables generic error construction (e.g. Result.Try<T, E> catching Exception -> E.FromException(e))
// without passing a Func<Exception, E> delegate at every call site!
#nullable enable
using System;

namespace Probes
{
    public interface IError<TSelf> where TSelf : IError<TSelf>
    {
        static abstract TSelf FromException(Exception exception);
    }

    public readonly struct DomainError : IError<DomainError>
    {
        public readonly string Kind;
        public readonly string Message;
        public DomainError(string kind, string message) { Kind = kind; Message = message; }

        public static DomainError FromException(Exception exception) =>
            new DomainError(exception.GetType().Name, exception.Message);

        public override string ToString() => $"{Kind}({Message})";
    }

    public static class P_E_StaticAbstract
    {
        static Result<T, E> TryRun<T, E>(Func<T> f) where E : IError<E>
        {
            try
            {
                return Result<T, E>.Ok(f());
            }
            catch (Exception ex)
            {
                return Result<T, E>.Fail(E.FromException(ex));
            }
        }

        public static string Run()
        {
            var rOk = TryRun<int, DomainError>(() => 123);
            var rFail = TryRun<int, DomainError>(() => throw new FormatException("bad int"));
            return $"ok={rOk}; fail={rFail}";
        }
    }
}
