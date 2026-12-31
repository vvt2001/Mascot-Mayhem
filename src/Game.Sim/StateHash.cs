namespace Game.Sim;

/// <summary>
/// FNV-1a style hash over 64-bit words, for desync detection. Not cryptographic.
/// Start with StateHash.Create() and feed fields in a fixed order (entities by id).
/// </summary>
public struct StateHash
{
    public ulong Value;
    public static StateHash Create() => new() { Value = 14695981039346656037UL };

    public void Add(long v)
    {
        unchecked
        {
            Value = (Value ^ (ulong)v) * 1099511628211UL;
            Value ^= Value >> 32;
        }
    }

    public void Add(Fix v) => Add(v.Raw);
    public void Add(FixVec2 v) { Add(v.X); Add(v.Y); }
}
