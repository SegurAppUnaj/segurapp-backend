namespace SegurAppApi.Entities;

public class EmergencyContact
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }

    public User User { get; set; } = null!;
}
