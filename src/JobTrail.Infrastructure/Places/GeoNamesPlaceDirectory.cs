using System.Globalization;
using System.Text.RegularExpressions;
using JobTrail.Application.Places;

namespace JobTrail.Infrastructure.Places;

/// <summary>
/// Places in Germany from GeoNames (https://www.geonames.org, CC BY 4.0), shipped as <c>places-de.tsv</c> and built by
/// <c>scripts/update-places.sh</c>. Loaded on first use and kept in memory (about 12,000 places).
/// </summary>
internal sealed partial class GeoNamesPlaceDirectory : IPlaceDirectory
{
    internal const string ResourceName = "JobTrail.Infrastructure.Places.places-de.tsv";

    private readonly Lazy<Dictionary<string, Place>> _index;

    public GeoNamesPlaceDirectory()
        : this(() => typeof(GeoNamesPlaceDirectory).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The place list {ResourceName} is missing."))
    {
    }

    internal GeoNamesPlaceDirectory(Func<Stream> open) =>
        _index = new Lazy<Dictionary<string, Place>>(() => Load(open), LazyThreadSafetyMode.ExecutionAndPublication);

    public Place? Find(string name) => _index.Value.GetValueOrDefault(Key(name));

    /// <summary>Lower case, single spaces; "Mülheim  (Ruhr)" and "mülheim (ruhr)" are the same key.</summary>
    internal static string Key(string name) => Spaces().Replace(name.Trim(), " ").ToLowerInvariant();

    private static Dictionary<string, Place> Load(Func<Stream> open)
    {
        // rank: 0 name, 1 other name, 2 base name; lower rank wins, then more inhabitants
        var best = new Dictionary<string, (Place Place, int Rank, long Population)>(StringComparer.Ordinal);

        void Offer(string name, Place place, int rank, long population)
        {
            var key = Key(name);
            if (key.Length == 0)
            {
                return;
            }

            if (!best.TryGetValue(key, out var current) || rank < current.Rank || (rank == current.Rank && population > current.Population))
            {
                best[key] = (place, rank, population);
            }
        }

        using var reader = new StreamReader(open());
        while (reader.ReadLine() is { } line)
        {
            var columns = line.Split('\t');
            if (columns.Length < 5 || GermanStates.ShortForm(columns[1]) is not { } state)
            {
                continue;
            }

            var place = new Place(
                columns[0],
                state,
                double.Parse(columns[2], CultureInfo.InvariantCulture),
                double.Parse(columns[3], CultureInfo.InvariantCulture));
            var population = long.Parse(columns[4], CultureInfo.InvariantCulture);
            Offer(place.Name, place, 0, population);
            if (PlaceService.BaseName(place.Name) is { } baseName)
            {
                Offer(baseName, place, 2, population);
            }

            if (columns.Length > 5)
            {
                foreach (var other in columns[5].Split('|', StringSplitOptions.RemoveEmptyEntries))
                {
                    Offer(other, place, 1, population);
                }
            }
        }

        return best.ToDictionary(e => e.Key, e => e.Value.Place, StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
