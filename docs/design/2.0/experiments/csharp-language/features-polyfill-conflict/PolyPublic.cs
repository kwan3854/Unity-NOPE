// Package-style assembly that declares the IsExternalInit polyfill PUBLIC (compiled twice, as PolyA and PolyB).
namespace System.Runtime.CompilerServices { public static class IsExternalInit { } }
namespace PolyPkg { public record R(int X); }
