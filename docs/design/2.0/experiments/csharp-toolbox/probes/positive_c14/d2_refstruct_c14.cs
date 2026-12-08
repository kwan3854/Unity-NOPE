// Probe D2 (C# 14 / Unity 7): C# 11 `scoped` and C# 13 `allows ref struct` anti-constraint.
// Unlocks zero-alloc `RefResult<ReadOnlySpan<char>, Error>` and stack-only `Span<Error>` pipelines,
// while still forbidding ref structs across `await` (see negative/d_refstruct_across_await.cs).
#nullable enable
using System;

namespace Probes
{
    public readonly ref struct RefResult<T, E>
        where T : allows ref struct
        where E : allows ref struct
    {
        private readonly T _value;
        private readonly E _error;
        public readonly bool IsSuccess;

        private RefResult(bool ok, T value, E error)
        {
            IsSuccess = ok;
            _value = value;
            _error = error;
        }

        public static RefResult<T, E> Ok(T value) => new RefResult<T, E>(true, value, default!);
        public static RefResult<T, E> Fail(E error) => new RefResult<T, E>(false, default!, error);

        public bool TryGetValue(out T value, out E error)
        {
            value = _value;
            error = _error;
            return IsSuccess;
        }
    }

    public static class P_D2_RefStructC14
    {
        // `scoped` allows passing a stackalloc Span safely without escaping the caller's stack frame.
        static RefResult<ReadOnlySpan<char>, Code> ParseNonEmptyToken(scoped ReadOnlySpan<char> input, out int trimmedLen)
        {
            var trimmed = input.Trim();
            trimmedLen = trimmed.Length;
            if (trimmed.IsEmpty)
                return RefResult<ReadOnlySpan<char>, Code>.Fail(new Code(400));
            return RefResult<ReadOnlySpan<char>, Code>.Ok("non-empty".AsSpan());
        }

        // Lifetime-preserving slice: returning a sub-span of `input` (NOT `scoped` because it escapes in return)
        static RefResult<ReadOnlySpan<char>, Code> SliceFirstWord(ReadOnlySpan<char> input)
        {
            var trimmed = input.Trim();
            if (trimmed.IsEmpty)
                return RefResult<ReadOnlySpan<char>, Code>.Fail(new Code(400));
            int sp = trimmed.IndexOf(' ');
            var word = sp < 0 ? trimmed : trimmed.Slice(0, sp);
            return RefResult<ReadOnlySpan<char>, Code>.Ok(word);
        }

        // Generic helper using `where T : allows ref struct`
        static bool IsOkGeneric<T, E>(scoped RefResult<T, E> r)
            where T : allows ref struct
            where E : allows ref struct
            => r.IsSuccess;

        public static string Run()
        {
            ReadOnlySpan<char> raw = "  hello world  ".AsSpan();
            var r1 = SliceFirstWord(raw);
            var r2 = SliceFirstWord("   ".AsSpan());

            string s1 = r1.TryGetValue(out var word, out _) ? word.ToString() : "ERR";
            string s2 = r2.TryGetValue(out _, out var code) ? "OK" : code.ToString();

            // `scoped` call with stackalloc buffer
            Span<char> stackBuf = stackalloc char[] { ' ', 'A', 'B', ' ' };
            var r3 = ParseNonEmptyToken(stackBuf, out int tlen);
            bool gOk = IsOkGeneric(r1) && !IsOkGeneric(r2) && IsOkGeneric(r3);

            // Zero-alloc check on hot loop slicing ReadOnlySpan<char>
            for (int i = 0; i < 2000; i++) _ = SliceFirstWord("  hello world  ".AsSpan()).IsSuccess;
            var before = GC.GetAllocatedBytesForCurrentThread();
            int hits = 0;
            for (int i = 0; i < 20_000; i++)
            {
                if (SliceFirstWord("  hello world  ".AsSpan()).TryGetValue(out var w, out _))
                    hits += w.Length;
            }
            long alloc = (GC.GetAllocatedBytesForCurrentThread() - before) / 20_000;

            return $"sliceOk={s1}; sliceEmpty={s2}; scopedLen={tlen}; genericAllowsRefStruct={gOk}; allocB={alloc}(hits={hits})";
        }
    }
}
