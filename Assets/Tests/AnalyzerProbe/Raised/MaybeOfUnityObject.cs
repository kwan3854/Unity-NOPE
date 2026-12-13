// Analyzer probe (#84): NOPE005. Raised.ruleset turns it on as a warning. The markers are explained in
// IgnoredResults.cs. In Unity 6 it sees NUnit and UnityEngine.TestRunner, like every Editor assembly; it is analyzed.
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using UnityEngine;

namespace NOPE.AnalyzerProbe.Raised
{
    public sealed class MaybeOfUnityObject : MonoBehaviour
    {
        public Texture2D icon;

        public Maybe<Texture2D> Reported() => Maybe<Texture2D>.From(icon); // expect NOPE005

        public Maybe<Transform> ReportedConversion() => transform; // expect NOPE005

        public UniTask<Maybe<GameObject>> ReportedAsync() => UniTask.FromResult<Maybe<GameObject>>(gameObject); // expect NOPE005

        public Maybe<Texture2D> NotReported() => Maybe<Texture2D>.FromAlive(icon);
    }
}
