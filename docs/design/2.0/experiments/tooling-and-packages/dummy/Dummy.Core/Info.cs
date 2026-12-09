namespace Dummy.Core
{
    public static class Info
    {
        public static string Describe() => "Dummy.Core origin=" + Origin.Value + " asm=" + typeof(Info).Assembly.GetName().Name;
    }
}
