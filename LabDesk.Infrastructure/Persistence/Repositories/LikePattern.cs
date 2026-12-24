namespace LabDesk.Infrastructure.Persistence.Repositories;

internal static class LikePattern
{
    public const string EscapeCharacter = @"\";

    public static string Escape(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    public static string Contains(string value) => $"%{Escape(value)}%";
}
