namespace SegurAppApi.Entities;

public class Keyword
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Word { get; set; } = string.Empty;
    public int ContactId { get; set; }

    public User User { get; set; } = null!;
    public EmergencyContact Contact { get; set; } = null!;
}
