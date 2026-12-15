namespace Contest.F2a;

/// <summary>
/// 6 пар в день, порядок важен (по нему лежат массивы планов и преподов).
/// </summary>
public enum Subject
{
    Calculus,
    LinearAlgebra,
    DiscreteMath,
    Programming,
    Physics,
    English,
}

/// <summary>
/// Что студент успел увидеть - только чтение. Единственный источник информации для стратегии.
/// </summary>
public interface IReadOnlyStudentHistory
{
    bool Attended(int day, Subject subject);

    bool? WasAsked(int day, Subject subject);
}

/// <summary>
/// Стратегия прогулов студента.
/// </summary>
public interface ISkipStrategy
{
    string Name { get; }

    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}

/// <summary>
/// F2a: Bayesian terminal, λ=0,5 - конкурсная стратегия прогулов.
/// Ядро - фильтрация скрытых гипотез о правиле каждого преподавателя:
/// Random (prior 1/3), шесть After(A) (по 1/18) и пятнадцать неупорядоченных Xor(A,B)
/// (по 1/45). Решение - набор из k* самых безопасных прогулов по максимуму
/// Sₖ × (V + k), где V = 100 + прогулы + 0,5 × (осталось дней) × Σ safeMass.
/// Детерминирована (без RNG), видит только IReadOnlyStudentHistory.
/// </summary>
public sealed class BayesTerminalStrategy : ISkipStrategy
{
    public const double Lambda = 0.5;

    public const int SemesterDays = 100;

    private const int SubjectCount = 6;

    private const int HypothesisCount = 21;

    private const double RandomPrior = 1.0 / 3.0;

    private const double AfterPrior = 1.0 / 18.0;

    private const double XorPrior = 1.0 / 45.0;

    // неупорядоченные пары (a, b), a < b - индексы 6..20 гипотез
    private static readonly (int A, int B)[] XorPairs = CreateXorPairs();

    // alive[h] - жива ли гипотеза h для данного предмета; false - исключена наблюдениями
    private readonly bool[][] _alive;

    private ulong _yesterday;

    private int _skips;

    private int _processedDays;

    private int _nextDay = 1;

    public BayesTerminalStrategy()
    {
        _alive = new bool[SubjectCount][];
        for (int i = 0; i < SubjectCount; i++)
        {
            _alive[i] = new bool[HypothesisCount];
        }

        ResetState();
    }

    public string Name => "F2a-BayesTerminal";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (day < 1 || day > SemesterDays)
        {
            throw new ArgumentOutOfRangeException(nameof(day));
        }

        if (day == 1)
        {
            ResetState();
        }
        else if (day == _nextDay)
        {
            // штатное продвижение: учитываем исходы одного нового дня
            ProcessDay(history, day - 1);
        }
        else
        {
            // непоследовательный вызов - полная переоценка состояния с первого дня
            ResetState();
            for (int d = 1; d < day; d++)
            {
                ProcessDay(history, d);
            }
        }

        double[] risk = new double[SubjectCount];
        double[] safeMass = new double[SubjectCount];
        Predict(risk, safeMass);
        bool[] plan = Choose(day, risk, safeMass);

        _nextDay = day + 1;
        return plan;
    }

    private void ResetState()
    {
        foreach (bool[] alive in _alive)
        {
            Array.Fill(alive, true);
        }

        _yesterday = 0;
        _skips = 0;
        _processedDays = 0;
    }

    // учет исходов дня d: отсечение гипотез, банк прогулов, обновление «вчера»
    private void ProcessDay(IReadOnlyStudentHistory history, int day)
    {
        ulong observed = 0;
        for (int i = 0; i < SubjectCount; i++)
        {
            var subject = (Subject)i;
            if (!history.Attended(day, subject))
            {
                // выживший прогул доказывает отсутствие опроса
                _skips++;
                continue;
            }

            bool asked = history.WasAsked(day, subject)
                ?? throw new InvalidOperationException($"Исход посещённой пары не записан: день {day}, предмет {subject}");
            if (asked)
            {
                observed |= 1UL << i;
            }

            for (int h = 0; h < HypothesisCount; h++)
            {
                // гипотеза жива, пока её предсказание совпадает с наблюдением
                _alive[i][h] &= Predicts(h, _yesterday) == asked;
            }
        }

        _yesterday = observed;
        _processedDays++;
    }

    // прогноз риска и безопасной массы на завтра по текущему «вчера» и живым гипотезам
    private void Predict(double[] risk, double[] safeMass)
    {
        double randomWeight = RandomPrior * Math.Pow(0.5, _processedDays);

        for (int i = 0; i < SubjectCount; i++)
        {
            double deterministic = 0.0;
            double askedWeight = 0.0;
            double safeWeight = 0.0;

            for (int h = 0; h < HypothesisCount; h++)
            {
                if (!_alive[i][h])
                {
                    continue;
                }

                double weight = h < 6 ? AfterPrior : XorPrior;
                deterministic += weight;
                if (Predicts(h, _yesterday))
                {
                    askedWeight += weight;
                }
                else
                {
                    safeWeight += weight;
                }
            }

            double z = randomWeight + deterministic;
            risk[i] = (0.5 * randomWeight + askedWeight) / z;
            safeMass[i] = safeWeight / z;
        }
    }

    // выбор набора прогулов: сортировка по растущему риску, максимум Sₖ × (V + k)
    private bool[] Choose(int day, double[] risk, double[] safeMass)
    {
        int[] order = Enumerable.Range(0, SubjectCount)
            .OrderBy(i => risk[i])
            .ThenBy(i => i)
            .ToArray();

        double totalSafeMass = safeMass.Sum();
        double value = SemesterDays + _skips + Lambda * (SemesterDays - day) * totalSafeMass;

        double survival = 1.0;
        int bestK = 0;
        double bestUtility = value;
        for (int k = 1; k <= SubjectCount; k++)
        {
            survival *= 1.0 - risk[order[k - 1]];
            double utility = survival * (value + k);
            if (utility > bestUtility)
            {
                bestUtility = utility;
                bestK = k;
            }
        }

        var plan = new bool[SubjectCount];
        for (int i = 0; i < SubjectCount; i++)
        {
            plan[i] = true;
        }

        for (int k = 0; k < bestK; k++)
        {
            plan[order[k]] = false;
        }

        return plan;
    }

    // предсказание гипотезы h при маске «вчера»: After(h) для h < 6, Xor пары для h >= 6
    private static bool Predicts(int hypothesis, ulong yesterday)
    {
        if (hypothesis < 6)
        {
            return (yesterday & (1UL << hypothesis)) != 0;
        }

        (int a, int b) = XorPairs[hypothesis - 6];
        bool askedA = (yesterday & (1UL << a)) != 0;
        bool askedB = (yesterday & (1UL << b)) != 0;
        return askedA != askedB;
    }

    private static (int A, int B)[] CreateXorPairs()
    {
        var pairs = new List<(int A, int B)>();
        for (int a = 0; a < SubjectCount; a++)
        {
            for (int b = a + 1; b < SubjectCount; b++)
            {
                pairs.Add((a, b));
            }
        }

        return pairs.ToArray();
    }
}
