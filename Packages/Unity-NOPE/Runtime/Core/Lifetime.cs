namespace NOPE.Runtime.Core
{
    /// <summary>
    /// THROWAWAY (#109, reverted by the next commit): a new public type whose name VContainer also uses. The
    /// coexistence jobs must fail: NopeSurface does not use it, and Unity's Lifetime.Singleton becomes ambiguous.
    /// </summary>
    public enum Lifetime
    {
        /// <summary>One instance.</summary>
        Singleton,
    }
}
