namespace SegurAppApi.Entities;

public class SafeZone
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? StreetNumber { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? AdditionalReference { get; set; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int RadiusMeters { get; set; } = 100;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

