using System;

namespace Game.Sim;

/// <summary>SplitMix64. Lives in the sim state; include State in the state hash and in snapshots.</summary>
public struct SimRng
{
    public ulong State;
    public SimRng(ulong seed) => State = seed;

    public ulong NextU64()
    {
        unchecked
        {
            ulong z = State += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Returns 0 to max - 1. The modulo bias is negligible for gameplay ranges.</summary>
    public int Next(int max)
    {
        if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max));
        return (int)(NextU64() % (ulong)max);
    }
}
