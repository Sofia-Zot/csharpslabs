using System;
using System.Collections.Generic;
using SkipMaster.Domain;

namespace SkipMaster.HistoryService.History;

/// <summary>
/// Готовность дней для барьера студента. День d готов, когда получен его маркер И записаны
/// исходы по всем посещенным предметам из списка маркера (маркер может прийти раньше исходов -
/// порядок прибытия не важен, день дозревает при прибытии последнего недостающего исхода).
/// Пустой список посещенных (все пары прогулены) = готов сразу. Прямое сидирование через
/// POST /history помечает день готовным без маркера. Все операции идемпотентны.
/// Состояние в памяти процесса - перезапуск Сервиса Истории сбрасывает готовность
/// (контракт: прогон останавливается штатно, восстановление через Continue).
/// </summary>
public sealed class DayReadinessTracker
{
    private readonly object _sync = new();

    private readonly HashSet<int> _readyDays = new();
    private readonly HashSet<int> _markers = new();
    private readonly Dictionary<int, HashSet<Subject>> _awaitedSubjects = new();
    private readonly Dictionary<int, HashSet<Subject>> _recordedSubjects = new();

    // true - день стал (или уже был) готов
    public bool RegisterMarker(int day, IReadOnlyCollection<Subject> attendedSubjects)
    {
        lock (_sync)
        {
            PruneDaysBefore(day);

            if (_readyDays.Contains(day))
            {
                return true;
            }

            _markers.Add(day);

            var awaited = new HashSet<Subject>(attendedSubjects);
            _awaitedSubjects[day] = awaited;
            return TryCompleteLocked(day, awaited);
        }
    }

    // true - этот исход закрыл последний пробел дня (день дозрел)
    public bool RegisterOutcome(int day, Subject subject)
    {
        lock (_sync)
        {
            if (!_recordedSubjects.TryGetValue(day, out HashSet<Subject>? recorded))
            {
                recorded = new HashSet<Subject>();
                _recordedSubjects[day] = recorded;
            }

            recorded.Add(subject);
            return _markers.Contains(day)
                && _awaitedSubjects.TryGetValue(day, out HashSet<Subject>? awaited)
                && TryCompleteLocked(day, awaited);
        }
    }

    // день засидирован напрямую (Continue) - данные за него полны без маркера
    public void MarkSeeded(int day)
    {
        lock (_sync)
        {
            _readyDays.Add(day);
            _markers.Add(day);
            _awaitedSubjects.Remove(day);
            _recordedSubjects.Remove(day);
        }
    }

    public bool IsReady(int day)
    {
        lock (_sync)
        {
            return _readyDays.Contains(day);
        }
    }

    private bool TryCompleteLocked(int day, HashSet<Subject> awaited)
    {
        HashSet<Subject> recorded = _recordedSubjects.TryGetValue(day, out HashSet<Subject>? existing)
            ? existing
            : new HashSet<Subject>();

        if (awaited.Count > 0 && !awaited.IsSubsetOf(recorded))
        {
            return false;
        }

        _readyDays.Add(day);
        _awaitedSubjects.Remove(day);
        _recordedSubjects.Remove(day);
        return true;
    }

    // состояние по прошлым дням больше не нужно: ниже барьера дни уже прочитаны
    private void PruneDaysBefore(int day)
    {
        _readyDays.RemoveWhere(d => d < day);
        _markers.RemoveWhere(d => d < day);
        PruneDictionaryBefore(_awaitedSubjects, day);
        PruneDictionaryBefore(_recordedSubjects, day);
    }

    private static void PruneDictionaryBefore(IDictionary<int, HashSet<Subject>> dictionary, int day)
    {
        List<int> stale = new();
        foreach (int key in dictionary.Keys)
        {
            if (key < day)
            {
                stale.Add(key);
            }
        }

        foreach (int key in stale)
        {
            dictionary.Remove(key);
        }
    }
}
