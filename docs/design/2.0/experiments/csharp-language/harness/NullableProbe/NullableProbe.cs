// #nullable enable against UnityEngine: warnings here show whether UnityEngine's API carries nullable annotations.
// LANGPROBE-NULLABLE-PROBE marker: grep the Editor log for NullableProbe.cs warnings.
#nullable enable
using UnityEngine;

namespace LangProbe.Nullable
{
    public static class NullableProbe
    {
        public static string Check(GameObject go)
        {
            Camera rb = go.GetComponent<Camera>();            // CS8600 if GetComponent<T>() returns T?
            GameObject found = GameObject.Find("nothing");   // CS8600 if Find returns GameObject?
            string? maybe = go.name.Length > 100 ? null : go.name;
            return rb.name + found.name + maybe.Length;       // CS8602 on 'maybe' always (control: nullable analysis is on)
        }
    }
}
