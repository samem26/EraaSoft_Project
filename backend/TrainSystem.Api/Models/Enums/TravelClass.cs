namespace TrainSystem.Api.Models.Enums;

public enum TravelClass
{
    FirstAirConditioned,
    SecondAirConditioned,
    ThirdAirConditioned,
    ThirdVentilated,
    Vip,
    Talgo,
    Sleeper
}

internal static class TravelClassNames
{
    internal static bool TryParse(string? name, out TravelClass travelClass) =>
        Enum.TryParse(name, ignoreCase: true, out travelClass) &&
        string.Equals(name, Enum.GetName(travelClass), StringComparison.OrdinalIgnoreCase);
}
