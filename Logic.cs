namespace MovieLibrary;

public record Movie(long Id, string Title, int Year, int Minutes, string Genres, int Rating = 0)
{
    public string[] GenreNames => Genres.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public record Filter(IReadOnlyCollection<string> Genres, int? FromYear, int? ToYear, int? FromMinutes, int? ToMinutes)
{
    public static Filter Empty => new(Array.Empty<string>(), null, null, null, null);
}

public static class Rules
{
    public static bool Matches(Movie m, Filter filter) =>
        (!filter.Genres.Any() || filter.Genres.All(selected => m.GenreNames.Contains(selected, StringComparer.OrdinalIgnoreCase))) &&
        (!filter.FromYear.HasValue || m.Year >= filter.FromYear) &&
        (!filter.ToYear.HasValue || m.Year <= filter.ToYear) &&
        (!filter.FromMinutes.HasValue || m.Minutes >= filter.FromMinutes) &&
        (!filter.ToMinutes.HasValue || m.Minutes <= filter.ToMinutes);

    // Automatically constrain entered years to the years actually present in the catalog.
    public static int ClampYear(int year, IEnumerable<Movie> movies)
    {
        var years = movies.Select(m => m.Year).ToList();
        return years.Count == 0 ? year : Math.Clamp(year, years.Min(), years.Max());
    }

    public static void ValidateFilter(Filter f)
    {
        if (f.FromMinutes is < 1 or > 10000 || f.ToMinutes is < 1 or > 10000)
            throw new ArgumentException("Длительность должна быть от 1 до 10000 минут.");
        if (f.FromYear > f.ToYear || f.FromMinutes > f.ToMinutes)
            throw new ArgumentException("Нижняя граница не может превышать верхнюю.");
    }
}
