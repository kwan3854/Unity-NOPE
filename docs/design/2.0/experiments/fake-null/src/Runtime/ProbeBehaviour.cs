using UnityEngine;

namespace FakeNull
{
    // The user MonoBehaviour used for destroyed, missing and serialized-reference rows.
    public class ProbeBehaviour : MonoBehaviour, IProbe
    {
        public string Name => name;
        public int Ping() => 42;
    }
}
