namespace SmartFix.Domain.Services;

/// <summary>Geographic helpers shared by the tracking feature.</summary>
public static class GeoMath
{
    private const double EarthRadiusKm = 6371.0088;

    public static bool IsValidLatitude(double lat) => lat is >= -90 and <= 90 && !double.IsNaN(lat);
    public static bool IsValidLongitude(double lng) => lng is >= -180 and <= 180 && !double.IsNaN(lng);

    /// <summary>Great-circle distance in kilometres using the Haversine formula.</summary>
    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        static double ToRad(double deg) => deg * Math.PI / 180.0;
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>Estimated travel time in minutes given an average speed. Returns null when speed is not positive.</summary>
    public static double? EtaMinutes(double distanceKm, double averageSpeedKmh) =>
        averageSpeedKmh <= 0 ? null : Math.Round(distanceKm / averageSpeedKmh * 60.0, 1);
}
