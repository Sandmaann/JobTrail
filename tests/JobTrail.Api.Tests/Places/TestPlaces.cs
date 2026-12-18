using JobTrail.Application.Places;
using JobTrail.Infrastructure.Places;

namespace JobTrail.Api.Tests.Places;

/// <summary>The shipped place list, loaded once for all tests.</summary>
public static class TestPlaces
{
    public static PlaceService Service { get; } = new(new GeoNamesPlaceDirectory());
}
