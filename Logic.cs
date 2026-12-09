namespace MovieLibrary;

public record Movie(long Id, string Title, int Year, int Minutes, string Genres, int Rating = 0);
public record Filter(IReadOnlyCollection<string> Genres, int? FromYear, int? ToYear, int? FromMinutes, int? ToMinutes)
{
    public static Filter Empty => new(Array.Empty<string>(), null, null, null, null);
}
public static class Rules
{
    public static bool Matches(Movie m, Filter filter) => true;
}
