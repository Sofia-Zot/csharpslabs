namespace SkipMaster.Domain;

/// <summary>
/// Прогресс сессии без правил - клиенту для продолжения хватает дня и удовольствия.
/// </summary>
public sealed record SessionProgress(int CurrentDay, int TotalPleasure);
