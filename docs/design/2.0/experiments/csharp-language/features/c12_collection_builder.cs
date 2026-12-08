// lang=12 | collection expressions for a custom type with [CollectionBuilder] (attribute polyfilled on netstandard2.1)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
namespace LangProbe.c12_collection_builder
{
    [CollectionBuilder(typeof(Bag), nameof(Bag.Create))]
    public sealed class Bag<T> : IEnumerable<T>
    {
        internal readonly T[] Items;
        internal Bag(T[] items) { Items = items; }
        public int Count => Items.Length;
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    public static class Bag { public static Bag<T> Create<T>(ReadOnlySpan<T> items) => new Bag<T>(items.ToArray()); }
    public static class Probe
    {
        public static string Run() { Bag<int> b = [1, 2, 3]; Bag<string> e = []; return b.Count == 3 && e.Count == 0 ? "ok" : "FAIL"; }
    }
}
