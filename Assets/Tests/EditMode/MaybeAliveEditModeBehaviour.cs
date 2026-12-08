using UnityEngine;

namespace NOPE.Tests.EditMode
{
    public interface IMaybeAliveEditModeTarget
    {
        int Tag { get; }
    }

    public sealed class MaybeAliveEditModeBehaviour : MonoBehaviour, IMaybeAliveEditModeTarget
    {
        public int Tag => 13;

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
