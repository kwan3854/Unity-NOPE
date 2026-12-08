// Package-style assembly that declares the IsExternalInit polyfill INTERNAL (compiled twice, as PolyAi and PolyBi).
namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }
namespace PolyPkg { public record R(int X); }
