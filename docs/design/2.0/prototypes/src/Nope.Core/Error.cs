// NOPE 2.0 synthesis prototype (#121): the ready-made error.
#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace NOPE
{
    /// <summary>Coarse category a central handler can map to "retry", "popup" or "back to title" (pain P20).</summary>
    public enum ErrorKind : byte
    {
        /// <summary><c>default(Error)</c>: nobody created this error. Seeing it is a bug in the caller.</summary>
        Uninitialized = 0,
        Unexpected,
        Invalid,
        NotFound,
        Unavailable,
        Timeout,
        Denied,
        Conflict,
        Corrupt,
        /// <summary>Only produced by the explicit opt-in conversion at an async boundary. Never by <c>Try</c>.</summary>
        Canceled,
    }

    /// <summary>
    /// A struct error: a stable code, a developer message, a coarse kind, and the place where it was created.
    /// The creation site comes from caller-info attributes, so it is a compile-time constant at the call site:
    /// it costs no allocation and survives IL2CPP and CoreCLR release players, which print no file or line
    /// (research A, A2.6). Context is added on the failure path only and allocates one node per call.
    /// </summary>
    public readonly struct Error : IEquatable<Error>
    {
        private readonly string? _code;
        private readonly string? _message;
        private readonly string? _file;
        private readonly object? _detail; // an Exception, an ErrorContext chain, or null
        private readonly int _line;
        private readonly ErrorKind _kind;

        private Error(ErrorKind kind, string? code, string? message, string? file, int line, object? detail)
        {
            _kind = kind;
            _code = code;
            _message = message;
            _file = file;
            _line = line;
            _detail = detail;
        }

        public ErrorKind Kind => _kind;
        public string Code => _code ?? (_kind == ErrorKind.Uninitialized ? "uninitialized" : "unknown");
        public string Message => _message ?? string.Empty;

        /// <summary>The source path the compiler saw. Print <see cref="FileName"/> in players.</summary>
        public string File => _file ?? string.Empty;
        public int Line => _line;

        public string FileName
        {
            get
            {
                if (string.IsNullOrEmpty(_file)) return string.Empty;
                int i = _file!.LastIndexOfAny(Separators);
                return i < 0 ? _file : _file.Substring(i + 1);
            }
        }

        private static readonly char[] Separators = { '/', '\\' };

        public Exception? Exception
        {
            get
            {
                object? d = _detail;
                while (d is ErrorContext c) d = c.Inner;
                return d as Exception;
            }
        }

        public static Error New(string code, string? message = null, ErrorKind kind = ErrorKind.Unexpected,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
            => new Error(kind, code, message, file, line, null);

        public static Error FromException(Exception exception,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
            => new Error(ErrorKind.Unexpected, "exception." + exception.GetType().Name, exception.Message, file, line, exception);

        /// <summary>Adds a breadcrumb. Failure path only: allocates one small node.</summary>
        public Error WithContext(string context)
            => new Error(_kind, _code, _message, _file, _line, new ErrorContext(context, _detail));

        /// <summary>State-passing form for Unity 6 (C# 9): formats only when called, which is only on the failure path.</summary>
        public Error WithContext<TState>(TState state, Func<TState, string> context)
            => new Error(_kind, _code, _message, _file, _line, new ErrorContext(context(state), _detail));

        public bool Is(string code) => string.Equals(_code, code, StringComparison.Ordinal);
        public bool IsCanceled => _kind == ErrorKind.Canceled;

        public static readonly Error Canceled =
            new Error(ErrorKind.Canceled, "canceled", "The operation was canceled.", null, 0, null);

        /// <summary>Identity is kind and code. Message, site and context describe one occurrence.</summary>
        public bool Equals(Error other) => _kind == other._kind && string.Equals(_code, other._code, StringComparison.Ordinal);
        public override bool Equals(object? obj) => obj is Error other && Equals(other);
        public override int GetHashCode() => (_code == null ? 0 : _code.GetHashCode()) * 31 + (int)_kind;
        public static bool operator ==(Error left, Error right) => left.Equals(right);
        public static bool operator !=(Error left, Error right) => !left.Equals(right);

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append(Code);
            if (!string.IsNullOrEmpty(_message)) sb.Append(": ").Append(_message);
            if (!string.IsNullOrEmpty(_file)) sb.Append(" (").Append(FileName).Append(':').Append(_line).Append(')');
            for (object? d = _detail; d is ErrorContext c; d = c.Inner) sb.Append(" <- ").Append(c.Text);
            return sb.ToString();
        }

        private sealed class ErrorContext
        {
            public readonly string Text;
            public readonly object? Inner;

            public ErrorContext(string text, object? inner)
            {
                Text = text;
                Inner = inner;
            }
        }
    }
}
