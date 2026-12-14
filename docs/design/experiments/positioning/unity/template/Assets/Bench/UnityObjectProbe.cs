// A scene object for DestroyedObjectCheck (PlayerRunner.cs, #85): BuildScript saves it into the scene with Assigned
// pointing to a live child and Unassigned left empty, so the player reads both fields from serialised data.
// Its own file: Unity finds a MonoBehaviour's script by the file name.
using UnityEngine;

namespace PositioningBench
{
    public sealed class UnityObjectProbe : MonoBehaviour
    {
        /// <summary>The probe of the loaded scene (scene objects wake before PlayerRunner boots).</summary>
        public static UnityObjectProbe Instance { get; private set; }

        public GameObject Assigned;
        public GameObject Unassigned;

        private void Awake() => Instance = this;
    }
}
