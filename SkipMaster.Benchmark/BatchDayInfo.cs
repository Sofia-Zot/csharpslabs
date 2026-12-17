namespace SkipMaster.Benchmark;

/// <summary>
/// Информация о прожитом дне для визуального прогресса серии.
/// </summary>
public readonly record struct BatchDayInfo(int SemesterIndex, int Day, int TotalPleasure, bool Exploded);
