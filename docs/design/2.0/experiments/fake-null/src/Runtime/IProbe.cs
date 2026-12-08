// Interface implemented by ProbeBehaviour (a UnityEngine.Object) and by PlainProbe (a plain C# class).
namespace FakeNull
{
    public interface IProbe
    {
        string Name { get; }   // ProbeBehaviour: returns UnityEngine.Object.name (touches the native object)
        int Ping();            // pure managed code, never touches the native object
    }
}
