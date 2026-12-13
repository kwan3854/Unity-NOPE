using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// UnityEngine.Object and a few of its classes, as Unity's UnityEngine.CoreModule declares them, for NOPE005.
    /// Only what the analyzed code needs to compile: the analyzer looks at types, never runs them. The real
    /// assembly is not in the build, and the UnityEngine stubs (Awaitable only) feed the public API gate, so this
    /// one is compiled here.
    /// </summary>
    internal static class UnityObjects
    {
        public const string Source = @"
namespace UnityEngine
{
    public class Object
    {
        public static bool operator ==(Object x, Object y) => throw null;
        public static bool operator !=(Object x, Object y) => throw null;
        public static implicit operator bool(Object exists) => throw null;
        public override bool Equals(object other) => throw null;
        public override int GetHashCode() => throw null;
        public string name { get; set; }
    }

    public sealed class GameObject : Object
    {
        public GameObject() { }
        public T GetComponent<T>() => throw null;
        public Transform transform => throw null;
    }

    public class Component : Object
    {
        public GameObject gameObject => throw null;
        public Transform transform => throw null;
        public T GetComponent<T>() => throw null;
    }

    public class Transform : Component { }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public class ScriptableObject : Object { }
    public class Texture : Object { }
    public sealed class Texture2D : Texture { }
}
";

        /// <summary>The assembly, named as Unity's.</summary>
        public static readonly MetadataReference Reference = Probe.Image(AnalyzerCase.Empty().Named("UnityEngine.CoreModule").Referencing(new[] { References.NetStandard }).File("UnityObjects.cs", Source));

        /// <summary>An assembly that uses NOPE with UniTask on Unity 6, and its UnityEngine.Object.</summary>
        public static readonly ImmutableArray<MetadataReference> All = References.All.Add(Reference);

        /// <summary>The same with NOPE.Runtime's Awaitable overloads.</summary>
        public static readonly ImmutableArray<MetadataReference> AllWithAwaitable = References.AllWithAwaitable.Add(Reference);
    }
}
