using System.Text.RegularExpressions;

namespace WarehouseNav.Domain.ValueObjects;

public sealed partial class LocationCode : IEquatable<LocationCode>
{
    [GeneratedRegex(@"^(?<rack>[A-Z][A-Z0-9]{1,7})-B(?<bay>\d{2})-L(?<level>\d{1,2})$", RegexOptions.Compiled)]
    private static partial Regex Pattern();

    public string Value { get; }
    public string RackCode { get; }
    public int BayNumber { get; }
    public int LevelNumber { get; }

    private LocationCode(string value, string rackCode, int bayNumber, int levelNumber)
    {
        Value = value;
        RackCode = rackCode;
        BayNumber = bayNumber;
        LevelNumber = levelNumber;
    }

    public static LocationCode Create(string rackCode, int bayNumber, int levelNumber)
    {
        if (string.IsNullOrWhiteSpace(rackCode))
            throw new ArgumentException("RackCode tidak boleh kosong.", nameof(rackCode));
        if (bayNumber <= 0 || bayNumber > 99)
            throw new ArgumentOutOfRangeException(nameof(bayNumber), "BayNumber harus antara 1 dan 99.");
        if (levelNumber <= 0 || levelNumber > 99)
            throw new ArgumentOutOfRangeException(nameof(levelNumber), "LevelNumber harus antara 1 dan 99.");

        var normalizedRack = rackCode.Trim().ToUpperInvariant();
        var formatted = $"{normalizedRack}-B{bayNumber:D2}-L{levelNumber}";
        return Parse(formatted);
    }

    public static LocationCode Parse(string input)
    {
        if (!TryParse(input, out var result))
            throw new FormatException($"Format LocationCode tidak valid: '{input}'. Gunakan format seperti 'A02-B03-L3'.");

        return result!;
    }

    public static bool TryParse(string? input, out LocationCode? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var normalized = input.Trim().ToUpperInvariant();
        var match = Pattern().Match(normalized);
        if (!match.Success)
            return false;

        var rackCode = match.Groups["rack"].Value;
        var bay = int.Parse(match.Groups["bay"].Value);
        var level = int.Parse(match.Groups["level"].Value);

        if (bay <= 0 || level <= 0)
            return false;

        result = new LocationCode(normalized, rackCode, bay, level);
        return true;
    }

    public bool Equals(LocationCode? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is LocationCode other && Equals(other);
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
    public override string ToString() => Value;

    public static implicit operator string(LocationCode code) => code.Value;
}