#if UNITY_5_3_OR_NEWER
namespace NOPE.Tests.Suite.Maybes
{
    public interface IMaybeAliveTestTarget
    {
        int Tag { get; }
    }

    /// <summary>
    /// Top-level MonoBehaviour test fixture for Unity liveness tests. Also overrides
    /// <see cref="Equals(object)"/> to return false for null so tests verify that liveness
    /// uses UnityEngine.Object's == operator rather than virtual Equals(null).
    /// </summary>
    public sealed class MaybeAliveTestBehaviour : UnityEngine.MonoBehaviour, IMaybeAliveTestTarget
    {
        public int Tag => 7;

        public override bool Equals(object other)
        {
            if (other is null)
                return false;

            return ReferenceEquals(this, other);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
    }
}
#endif
