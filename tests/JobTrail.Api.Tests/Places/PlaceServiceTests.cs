using JobTrail.Application.Places;
using JobTrail.Application.Sources;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;

namespace JobTrail.Api.Tests.Places;

/// <summary>Against the shipped GeoNames place list; place names are public data.</summary>
public class PlaceServiceTests
{
    private static readonly PlaceService Places = TestPlaces.Service;

    private static SearchProfile Profile(string? location, int? radius) =>
        new(new SearchProfileDetails(["Developer"], location, radius, [], [], null));

    [Theory]
    [InlineData("Lüdenscheid", "Lüdenscheid", "NRW")]
    [InlineData("  lüdenscheid ", "Lüdenscheid", "NRW")]
    [InlineData("44137 Dortmund", "Dortmund", "NRW")]
    [InlineData("Landsberg am Lech", "Landsberg am Lech", "BY")]
    [InlineData("Cologne", "Köln", "NRW")]
    [InlineData("Frankfurt am Main", "Frankfurt am Main", "HE")]
    public void Single_places_are_found(string location, string name, string state)
    {
        var place = Assert.Single(Places.Resolve(location));

        Assert.Equal(name, place.Name);
        Assert.Equal(state, place.State);
    }

    [Fact]
    public void The_largest_place_wins_for_a_shared_name()
    {
        var place = Assert.Single(Places.Resolve("Mülheim (Ruhr)"));

        Assert.Equal("NRW", place.State);
        Assert.InRange(place.Latitude, 51.4, 51.5);
    }

    [Fact]
    public void A_name_with_an_addition_falls_back_to_its_base_name()
    {
        Assert.Equal("BY", Assert.Single(Places.Resolve("Garching bei München")).State);
    }

    [Fact]
    public void Lists_of_places_are_split_and_more_places_ignored()
    {
        var places = Places.Resolve("Bonn, Garching bei München, Augsburg + 7 weitere");

        Assert.Equal(["NRW", "BY", "BY"], places.Select(p => p.State));
        Assert.Equal("NRW, BY", Places.States("Bonn, Garching bei München, Augsburg + 7 weitere"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bundesweit")]
    [InlineData("Example City")]
    public void Unknown_places_give_nothing(string? location)
    {
        Assert.Empty(Places.Resolve(location));
        Assert.Null(Places.States(location));
        Assert.Null(Places.DistanceKm("Dortmund", location));
        Assert.Null(Places.DistanceKm(location, "Dortmund"));
    }

    [Fact]
    public void Distance_is_measured_to_the_nearest_place()
    {
        Assert.InRange(Places.DistanceKm("Dortmund", "Lüdenscheid")!.Value, 30, 40);
        Assert.InRange(Places.DistanceKm("Dortmund", "München, Bochum")!.Value, 10, 25);
    }

    [Fact]
    public void A_posting_without_distance_gets_one()
    {
        var posting = new SourcePosting("1", "Developer", "Muster GmbH", Location: "Lüdenscheid");

        var located = Places.WithDistance(posting, Profile("Dortmund", 30));

        Assert.InRange(located.DistanceKm!.Value, 30, 40);
        Assert.Equal(FilterReason.OutsideRadius, PostingFilters.Check(located, Profile("Dortmund", 30))!.Reason);
    }

    [Theory]
    [InlineData(null, "Homeoffice möglich")]
    [InlineData("100% Remote", null)]
    [InlineData(null, "Mobiles Arbeiten an zwei Tagen")]
    public void Postings_that_mention_remote_work_keep_no_distance(string? remote, string? description)
    {
        var posting = new SourcePosting("1", "Developer", "Muster GmbH", Location: "Lüdenscheid", Remote: remote, Description: description);

        Assert.Null(Places.WithDistance(posting, Profile("Dortmund", 30)).DistanceKm);
    }

    [Fact]
    public void A_distance_from_the_source_and_a_profile_without_radius_are_kept()
    {
        var withDistance = new SourcePosting("1", "Developer", "Muster GmbH", Location: "Lüdenscheid", DistanceKm: 12);
        var withoutRadius = new SourcePosting("2", "Developer", "Muster GmbH", Location: "Lüdenscheid");

        Assert.Equal(12, Places.WithDistance(withDistance, Profile("Dortmund", 30)).DistanceKm);
        Assert.Null(Places.WithDistance(withoutRadius, Profile("Dortmund", null)).DistanceKm);
    }

    [Theory]
    [InlineData("Garching bei München", "Garching")]
    [InlineData("Halle (Saale)", "Halle")]
    [InlineData("Neustadt an der Weinstraße", "Neustadt")]
    [InlineData("Köln", null)]
    public void Base_names_drop_the_addition(string name, string? expected)
    {
        Assert.Equal(expected, PlaceService.BaseName(name));
    }
}
