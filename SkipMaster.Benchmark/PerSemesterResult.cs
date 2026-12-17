namespace SkipMaster.Benchmark;

/// <summary>
/// Результат одного семестра серии. Балл выжившего - 100 пирожков плюс прогулы;
/// вылет обнуляет балл, день вылета хранится отдельно.
/// </summary>
public sealed record PerSemesterResult(
    int SemesterIndex,
    long Seed,
    int Score,
    bool Exploded,
    int ExpelDay,
    int DaysCompleted)
{
    // число прогулов семестра; при вылете не определено - смотреть DaysCompleted/ExpelDay
    public int Skips => Exploded ? 0 : Score - BatchRunner.DaysInSemester;
}
