// What a third-party "CFE for Unity" package could look like: code in a UPM package that uses both
// CSharpFunctionalExtensions and UnityEngine. The CFE NuGet package itself may not reference UnityEngine.
using CSharpFunctionalExtensions;

namespace CfeUnityBridge
{
    public static class UnityMaybe
    {
        /// <summary>A destroyed UnityEngine.Object becomes None (Unity's overloaded == is used).</summary>
        public static Maybe<T> FromUnity<T>(T obj) where T : UnityEngine.Object
        {
            return obj == null ? Maybe<T>.None : Maybe<T>.From(obj);
        }
    }
}
