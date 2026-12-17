namespace SkipMaster.Benchmark;

/// <summary>
/// Детерминированное deriving семестровых seed'ов из мастер-сидa (алгоритм SplitMix64).
/// Один и тот же мастер-сид всегда дает один и тот же набор семестров - основа paired-сравнений.
/// </summary>
public static class SplitMix64
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    private const ulong MixA = 0xBF58476D1CE4E5B9UL;

    private const ulong MixB = 0x94D049BB133111EBUL;

    // seed семестра с индексом index из мастер-сидa: хеш (master, index), без хранения состояния
    public static long Derive(long masterSeed, int index)
    {
        ulong z = (ulong)masterSeed + GoldenGamma * (ulong)(index + 1);
        z = (z ^ (z >> 30)) * MixA;
        z = (z ^ (z >> 27)) * MixB;
        return (long)(z ^ (z >> 31));
    }
}
