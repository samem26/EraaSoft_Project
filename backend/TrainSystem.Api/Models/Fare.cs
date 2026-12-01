namespace TrainSystem.Api.Models;

public class Fare
{
    public int Id { get; set; }
    // Keep historical database labels readable without assigning them a current class.
    public string TravelClass { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? PriceMax { get; set; }

    public int TrainTypeId { get; set; }
    public TrainType TrainType { get; set; } = null!;

    public int OriginStationId { get; set; }
    public Station OriginStation { get; set; } = null!;

    public int DestinationStationId { get; set; }
    public Station DestinationStation { get; set; } = null!;
}
