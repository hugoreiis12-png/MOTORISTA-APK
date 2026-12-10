using System.Text.Json;

namespace MotoristaService.Infrastructure.Bubble.Return;

internal sealed record GeoPoint(double Latitude, double Longitude)
{
    private const double EarthRadiusKm = 6371;

    // Sem GPS devolve null; meia coordenada ou fora da faixa invalida o payload.
    public static GeoPoint? Read(PayloadReader payload)
    {
        var latitude = payload.Number("latitude");
        var longitude = payload.Number("longitude");
        payload.Require(latitude.HasValue == longitude.HasValue);
        payload.Require(latitude is null or (>= -90 and <= 90));
        payload.Require(longitude is null or (>= -180 and <= 180));
        return latitude is { } lat && longitude is { } lng ? new GeoPoint((double)lat, (double)lng) : null;
    }

    // Endereço do Bubble: { "address": "...", "lat": -22.4, "lng": -42.9 }.
    public static GeoPoint? FromAddress(JsonElement thing, string field) =>
        thing.TryGetProperty(field, out var address)
        && address.ValueKind == JsonValueKind.Object
        && address.TryGetProperty("lat", out var latitude) && latitude.ValueKind == JsonValueKind.Number
        && address.TryGetProperty("lng", out var longitude) && longitude.ValueKind == JsonValueKind.Number
            ? new GeoPoint(latitude.GetDouble(), longitude.GetDouble())
            : null;

    // Distância em linha reta (haversine).
    public double DistanceKmTo(GeoPoint other)
    {
        var latitudeDelta = double.DegreesToRadians(other.Latitude - Latitude);
        var longitudeDelta = double.DegreesToRadians(other.Longitude - Longitude);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2)
            + Math.Cos(double.DegreesToRadians(Latitude)) * Math.Cos(double.DegreesToRadians(other.Latitude))
            * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
