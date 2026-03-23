namespace Pocklings.GameLogic.Core;

public class DeterministicRng
{
    private ulong _state;
    public int Counter { get; private set; }

    public DeterministicRng(int seed, int counter)
    {
        // Simple PCG or XorShift initialization to ensure we don't start at 0 if seed is 0
        _state = (ulong)seed * 6364136223846793005UL + 1442695040888963407UL;
        
        // Fast forward the state to the current counter
        for (int i = 0; i < counter; i++)
        {
            NextValue();
        }
        
        // Reset counter to match what was passed in
        Counter = counter;
    }

    // XorShift64* core generator
    private ulong NextValue()
    {
        _state ^= _state >> 12;
        _state ^= _state << 25;
        _state ^= _state >> 27;
        Counter++;
        return _state * 2685821657736338717UL;
    }

    public int Next()
    {
        return NextInt(0, int.MaxValue - 1);
    }

    public int NextInt(int min, int maxInclusive)
    {
        if (min > maxInclusive)
        {
            (min, maxInclusive) = (maxInclusive, min);
        }
        
        // Exclusive max for standard uniform random
        long range = (long)maxInclusive - min + 1;
        if (range <= 0) return min;

        ulong randomValue = NextValue();
        return min + (int)(randomValue % (ulong)range);
    }
    
    // Drop-in replacement for System.Random.Next(maxExclusive)
    public int Next(int maxExclusive)
    {
        return NextInt(0, maxExclusive - 1);
    }

    // Drop-in replacement for System.Random.Next(min, maxExclusive)
    public int Next(int min, int maxExclusive)
    {
        return NextInt(min, maxExclusive - 1);
    }
    
    public double NextDouble()
    {
        return (NextValue() >> 11) * (1.0 / 9007199254740992.0); // 53 bits of precision
    }

    public float NextSingle()
    {
        return (float)NextDouble();
    }
    
    public FixedPoint NextFixed()
    {
        // 53 bits mapped to FixedPoint.Scale
        // we can just map next integer [0, Scale)
        ulong r = NextValue() % (ulong)FixedPoint.Scale;
        return FixedPoint.FromRaw((long)r);
    }
}
