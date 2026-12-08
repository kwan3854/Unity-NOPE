namespace PositioningBench
{
    /// <summary>
    /// A static "current session", as most Unity games have (GameManager.Instance and friends).
    /// The "static" pipeline variants read state from here, so their lambdas capture nothing.
    /// </summary>
    public static class Session
    {
        public static World World = new World();
    }
}
