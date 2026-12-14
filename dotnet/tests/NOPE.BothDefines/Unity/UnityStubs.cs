// Compile-only stand-ins for the Unity API that Assets/Tests/TestKit and Assets/Tests/Suite use beyond NOPE, UniTask
// and the Awaitable / UnityWebRequest / JsonUtility doubles: enough for the Unity-only test regions to compile with
// NOPE_UNITASK and NOPE_AWAITABLE both defined (#159, #168). Nothing here models Unity's behavior, and nothing calls
// it: the project is never run.
using System;
using System.Collections.Generic;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object obj) => throw CompileOnly.Called();

        public static void DestroyImmediate(Object obj) => throw CompileOnly.Called();

        public static T Instantiate<T>(T original) where T : Object => throw CompileOnly.Called();

        public static bool operator ==(Object x, Object y) => throw CompileOnly.Called();

        public static bool operator !=(Object x, Object y) => throw CompileOnly.Called();

        public static implicit operator bool(Object exists) => throw CompileOnly.Called();

        public override bool Equals(object other) => throw CompileOnly.Called();

        public override int GetHashCode() => throw CompileOnly.Called();
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => throw CompileOnly.Called();
    }

    public class Component : Object
    {
        public Transform transform => throw CompileOnly.Called();

        public GameObject gameObject => throw CompileOnly.Called();
    }

    public class Transform : Component
    {
        public void SetParent(Transform parent) => throw CompileOnly.Called();

        public Transform Find(string n) => throw CompileOnly.Called();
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

        public T GetComponent<T>() => throw CompileOnly.Called();
    }

    public enum RuntimePlatform
    {
        OSXEditor = 0,
    }

    public enum LogType
    {
        Error = 0,
        Assert = 1,
        Warning = 2,
        Log = 3,
        Exception = 4,
    }

    public static class Application
    {
        public static string temporaryCachePath => throw CompileOnly.Called();

        public static string unityVersion => throw CompileOnly.Called();

        public static bool isEditor => throw CompileOnly.Called();

        public static RuntimePlatform platform => throw CompileOnly.Called();
    }

    public static class Debug
    {
        public static bool isDebugBuild => throw CompileOnly.Called();

        public static void Log(object message) => throw CompileOnly.Called();
    }

    public static class SystemInfo
    {
        public static string operatingSystem => throw CompileOnly.Called();

        public static string processorType => throw CompileOnly.Called();
    }

    internal static class CompileOnly
    {
        public static NotSupportedException Called() =>
            new NotSupportedException("tests/NOPE.BothDefines is compile-only: Unity's API is not modelled.");
    }
}

namespace UnityEngine.Profiling
{
    public sealed class Recorder
    {
        public static Recorder Get(string samplerName) => throw CompileOnly.Called();

        public bool enabled
        {
            get => throw CompileOnly.Called();
            set => throw CompileOnly.Called();
        }

        public int sampleBlockCount => throw CompileOnly.Called();

        public void FilterToCurrentThread() => throw CompileOnly.Called();

        public void CollectFromAllThreads() => throw CompileOnly.Called();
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

        public static void Expect(LogType type, string message) => throw CompileOnly.Called();

        public static void NoUnexpectedReceived() => throw CompileOnly.Called();
    }
}

namespace UnityEngine.Networking
{
    public static class UnityWebRequestAssetBundle
    {
        public static UnityWebRequest GetAssetBundle(string uri) => throw CompileOnly.Called();
    }
}

namespace Unity.Collections
{
    public enum Allocator
    {
        Invalid = 0,
        None = 1,
        Temp = 2,
        TempJob = 3,
        Persistent = 4,
    }

    public struct NativeArray<T> : IDisposable where T : struct
    {
        public NativeArray(int length, Allocator allocator) => throw CompileOnly.Called();

        public T this[int index]
        {
            get => throw CompileOnly.Called();
            set => throw CompileOnly.Called();
        }

        public void Dispose() => throw CompileOnly.Called();
    }
}

namespace Unity.Collections.LowLevel.Unsafe
{
    public static class UnsafeUtility
    {
        public static int SizeOf<T>() => throw CompileOnly.Called();
    }
}

namespace Unity.Profiling
{
    public readonly struct ProfilerCategory
    {
        public static ProfilerCategory Memory => throw CompileOnly.Called();
    }

    [Flags]
    public enum ProfilerRecorderOptions
    {
        None = 0,
        CollectOnlyOnCurrentThread = 4,
    }

    public struct ProfilerRecorder : IDisposable
    {
        public ProfilerRecorder(
            ProfilerRecorderHandle statHandle,
            int capacity = 1,
            ProfilerRecorderOptions options = ProfilerRecorderOptions.None) => throw CompileOnly.Called();

        public static ProfilerRecorder StartNew(ProfilerCategory category, string statName) => throw CompileOnly.Called();

        public bool Valid => throw CompileOnly.Called();

        public long CurrentValue => throw CompileOnly.Called();

        public int Count => throw CompileOnly.Called();

        public void Start() => throw CompileOnly.Called();

        public void Stop() => throw CompileOnly.Called();

        public void Dispose() => throw CompileOnly.Called();
    }
}

namespace Unity.Profiling.LowLevel.Unsafe
{
    public readonly struct ProfilerRecorderDescription
    {
        public string Name => throw CompileOnly.Called();
    }

    public readonly struct ProfilerRecorderHandle
    {
        public bool Valid => throw CompileOnly.Called();

        public static void GetAvailable(List<ProfilerRecorderHandle> outRecorderHandleList) => throw CompileOnly.Called();

        public static ProfilerRecorderDescription GetDescription(ProfilerRecorderHandle handle) => throw CompileOnly.Called();
    }
}
