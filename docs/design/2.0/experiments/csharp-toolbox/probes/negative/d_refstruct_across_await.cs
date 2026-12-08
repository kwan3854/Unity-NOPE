// Negative Probe D2 (C# 14): Even with `allows ref struct` (C# 13+), a ref struct CANNOT live across `await`
// (and cannot be wrapped in Task<T> / UniTask<T> because Task<T> does not declare `where T : allows ref struct`) -> CS9216 / CS4012
#nullable enable
using System;
using System.Threading.Tasks;

namespace Probes.Neg
{
    public readonly ref struct SpanBox<T> where T : allows ref struct
    {
        public readonly T Value;
        public SpanBox(T value) => Value = value;
    }

    public static class D_RefStructAcrossAwait
    {
        public static async Task<int> M(string s)
        {
            var box = new SpanBox<ReadOnlySpan<char>>(s.AsSpan());
            await Task.Yield();
            return box.Value.Length;
        }
    }
}
