using System.Collections.Generic;

namespace NOPE.Regression.Catalogue
{
    // The data the scenarios run over. Deliberately game-shaped: a reference-type entity, a small enum error, a string
    // error and a 48-byte struct payload. From docs/design/experiments/NopeAudit/src/Common/Domain.cs, unchanged in
    // substance, so that the numbers stay comparable with the audit.

    public enum ErrorCode
    {
        None = 0,
        NotFound = 1,
        OutOfRange = 2,
        Dead = 3,
        Blocked = 4,
    }

    /// <summary>The error of the second stage of the failure-heavy chain (F1).</summary>
    public enum Fault
    {
        None = 0,
        Missing = 1,
        Denied = 2,
        Unavailable = 3,
    }

    public sealed class Entity
    {
        public int Id;
        public int Hp;
        public int Team;
        public bool Alive;
    }

    /// <summary>48-byte value type: stands in for RaycastHit-like payloads.</summary>
    public struct HitInfo
    {
        public float X, Y, Z;
        public float NX, NY, NZ;
        public int EntityId;
        public int Layer;
        public long Tick;
        public float Distance;
        public int Flags;
    }

    public sealed class World
    {
        /// <summary>Entities per scenario call; every scenario but the exceptional one runs its pipeline this often.</summary>
        public const int Count = 1000;

        public readonly Entity[] Entities = new Entity[Count];
        public readonly Dictionary<int, Entity> ById = new Dictionary<int, Entity>();
        public int DamageBonus = 3;
        public int Applied;

        public World()
        {
            for (var i = 0; i < Count; i++)
            {
                var e = new Entity { Id = i, Hp = 50 + (i * 7919 % 100), Team = i & 3, Alive = i % 10 != 9 };
                Entities[i] = e;
                if (i % 20 != 19) ById[i] = e; // 5% of lookups miss
            }
        }
    }
}
