// Compile-only stand-ins for the Unity API that Assets/Tests/Suite/UnitySmoke uses beyond NOPE, UniTask and the
// Awaitable / UnityWebRequest doubles: enough for the smoke sources to compile with NOPE_UNITASK and NOPE_AWAITABLE
// both defined (#159). Nothing here models Unity's behavior, and nothing calls it: the project is never run.
using System;

namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object obj) => throw CompileOnly.Called();

        public static void DestroyImmediate(Object obj) => throw CompileOnly.Called();

        public static bool operator ==(Object x, Object y) => throw CompileOnly.Called();

        public static bool operator !=(Object x, Object y) => throw CompileOnly.Called();

        public static implicit operator bool(Object exists) => throw CompileOnly.Called();

        public override bool Equals(object other) => throw CompileOnly.Called();

        public override int GetHashCode() => throw CompileOnly.Called();
    }

    public class Component : Object
    {
        public Transform transform => throw CompileOnly.Called();
    }

    public class Transform : Component
    {
    }

    public class Behaviour : Component
    {
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public sealed class GameObject : Object
    {
        public GameObject(string name) => throw CompileOnly.Called();

        public Transform transform => throw CompileOnly.Called();

        public T AddComponent<T>() where T : Component => throw CompileOnly.Called();
    }

    public static class Application
    {
        public static string temporaryCachePath => throw CompileOnly.Called();
    }

    internal static class CompileOnly
    {
        public static NotSupportedException Called() =>
            new NotSupportedException("tests/NOPE.BothDefines is compile-only: Unity's API is not modelled.");
    }
}

namespace UnityEngine.TestTools
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class UnityTestAttribute : Attribute
    {
    }

    public static class LogAssert
    {
        public static bool ignoreFailingMessages
        {
            get => throw CompileOnly.Called();
            set => throw CompileOnly.Called();
        }
    }
}

namespace UnityEngine.Networking
{
    public static class UnityWebRequestAssetBundle
    {
        public static UnityWebRequest GetAssetBundle(string uri) => throw CompileOnly.Called();
    }
}
