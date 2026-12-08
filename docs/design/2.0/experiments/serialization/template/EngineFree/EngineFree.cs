// Compiled in an assembly with "noEngineReferences": true. Nothing here may use UnityEngine.
using System;

namespace UnityEngine
{
    // Polyfill experiment: an attribute with the same full name as Unity's, declared in an assembly that does not
    // reference UnityEngine. Does Unity's serializer honour it (it matches by type identity or by name)?
    internal sealed class SerializeField : Attribute { }
}

namespace SerProbe.EngineFree
{
    // Option 1: [System.Serializable] and public fields. No engine reference needed.
    [Serializable]
    public struct EfOpt<T>
    {
        public bool hasValue;
        public T value;
        public EfOpt(T value) { hasValue = true; this.value = value; }
        public override string ToString() => (hasValue ? "Some(" : "None(") + (value == null ? "null" : value.ToString()) + ")";
    }

    // Option 2: private fields marked with the polyfill attribute above.
    [Serializable]
    public struct EfCondOpt<T>
    {
        [UnityEngine.SerializeField] private bool hasValue;
        [UnityEngine.SerializeField] private T value;
        public EfCondOpt(T value) { hasValue = true; this.value = value; }
        public override string ToString() => (hasValue ? "Some(" : "None(") + (value == null ? "null" : value.ToString()) + ")";
    }

    // No [Serializable]: Unity 7 can opt it in from another assembly with [assembly: MakeSerializable(typeof(...))].
    public class EfPlainClass { public int x; public override string ToString() => "EfPlain{x=" + x + "}"; }
    // Control: the same shape that nobody opts in.
    public class EfPlainClass2 { public int x; public override string ToString() => "EfPlain2{x=" + x + "}"; }
}
