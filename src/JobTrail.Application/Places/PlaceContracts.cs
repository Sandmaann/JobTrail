namespace JobTrail.Application.Places;

/// <summary>A place in Germany with its state as short form ("NRW") and its coordinates.</summary>
public sealed record Place(string Name, string State, double Latitude, double Longitude);

/// <summary>The list of places in Germany. Names are compared ignoring case and repeated spaces.</summary>
public interface IPlaceDirectory
{
    /// <summary>
    /// The best place for a single name: an exact name before an alternate name ("Cologne") before a name without its
    /// addition ("Garching" for "Garching bei München"); among equals the place with the most inhabitants. Null if unknown.
    /// </summary>
    Place? Find(string name);
}

/// <summary>Short forms of the German states by their GeoNames code (admin1 01–16).</summary>
public static class GermanStates
{
    private static readonly Dictionary<string, string> ShortForms = new(StringComparer.Ordinal)
    {
        ["01"] = "BW",
        ["02"] = "BY",
        ["03"] = "HB",
        ["04"] = "HH",
        ["05"] = "HE",
        ["06"] = "NI",
        ["07"] = "NRW",
        ["08"] = "RP",
        ["09"] = "SL",
        ["10"] = "SH",
        ["11"] = "BB",
        ["12"] = "MV",
        ["13"] = "SN",
        ["14"] = "ST",
        ["15"] = "TH",
        ["16"] = "BE",
    };

    /// <summary>"NRW" for "07"; null for an unknown code.</summary>
    public static string? ShortForm(string code) => ShortForms.GetValueOrDefault(code);
}
