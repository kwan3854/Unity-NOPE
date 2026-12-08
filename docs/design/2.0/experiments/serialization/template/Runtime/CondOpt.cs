// Engine-free by conditional compilation: inside Unity the UNITY_* symbols are defined and the fields carry
// [SerializeField]; a plain .NET build (verify-engine-free.sh) sees neither the symbol nor UnityEngine.
using System;

namespace SerProbe
{
    [Serializable]
    public struct CondOpt<T>
    {
#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private bool hasValue;
#if UNITY_5_3_OR_NEWER
        [UnityEngine.SerializeField]
#endif
        private T value;
        public CondOpt(T value) { hasValue = true; this.value = value; }
        public bool HasValue => hasValue;
        public override string ToString() => (hasValue ? "Some(" : "None(") + (value == null ? "null" : value.ToString()) + ")";
    }
}
