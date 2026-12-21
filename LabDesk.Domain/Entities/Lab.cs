namespace LabDesk.Domain.Entities;

public sealed class Lab
{
    private Lab() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Location { get; private set; } = string.Empty;

    public static Lab Create(string name, string? location)
    {
        var normalizedName = NormalizeName(name);
        var normalizedLocation = NormalizeLocation(location);

        return new Lab
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Location = normalizedLocation
        };
    }

    public void Rename(string name, string? location)
    {
        Name = NormalizeName(name);
        Location = NormalizeLocation(location);
    }

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalizedName = name.Trim();
        if (normalizedName.Length > 100)
        {
            throw new ArgumentException("Tên phòng máy tối đa 100 ký tự.", nameof(name));
        }

        return normalizedName;
    }

    private static string NormalizeLocation(string? location)
    {
        var normalizedLocation = location?.Trim() ?? string.Empty;
        if (normalizedLocation.Length > 200)
        {
            throw new ArgumentException("Vị trí tối đa 200 ký tự.", nameof(location));
        }

        return normalizedLocation;
    }
}
