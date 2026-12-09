using System;
using UnityEngine;

namespace SerProbe.Pkg
{
    [Serializable]
    public struct PkgOpt<T>
    {
        [SerializeField] private bool hasValue;
        [SerializeField] private T value;
        public PkgOpt(T value) { hasValue = true; this.value = value; }
        public override string ToString() => (hasValue ? "Some(" : "None(") + value + ")";
    }

    [Serializable]
    public struct PkgOpt2<T>
    {
        [SerializeField] private bool hasValue;
        [SerializeField] private T value;
        public override string ToString() => (hasValue ? "Some(" : "None(") + value + ")";
    }
}
