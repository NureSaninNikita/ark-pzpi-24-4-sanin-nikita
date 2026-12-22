public static class BusinessRules
{
    // Межі включні; відхиленням вважається вихід за них.
    public static bool IsOutside(decimal value, decimal min, decimal max)
        => value < min || value > max;

    public static bool HasSpace(int occupied, int capacity) => occupied < capacity;

    public static (decimal? Min, decimal? Max, decimal? Average) Temperature(IReadOnlyList<decimal> values)
        => values.Count == 0 ? (null, null, null) : (values.Min(), values.Max(), decimal.Round(values.Average(), 2));

    public static decimal? OnTimePercent(int timely, int completed)
        => completed == 0 ? null : decimal.Round(100m * timely / completed, 2);
}
