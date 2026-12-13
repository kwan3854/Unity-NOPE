using UnityEngine;

namespace NOPE.Samples.Basics
{
    /// <summary>Add this component to a GameObject and enter Play Mode: each example logs one line.</summary>
    public sealed class BasicsSample : MonoBehaviour
    {
        private void Start()
        {
            foreach (var line in PurchaseExamples.Run())
                Debug.Log(line, this);
        }
    }
}
