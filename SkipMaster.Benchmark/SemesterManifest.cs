namespace SkipMaster.Benchmark;

/// <summary>
/// Манифест серии: мастер-сид и число семестров. Семестровые seed'и выводятся
/// детерминированно, поэтому один манифест задает один и тот же набор семестров
/// для любых стратегий (paired-режим).
/// </summary>
public sealed record SemesterManifest(long MasterSeed, int Count)
{
    public long SemesterSeed(int index)
    {
        if (index < 0 || index >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return SplitMix64.Derive(MasterSeed, index);
    }
}
