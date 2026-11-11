namespace SegurAppApi.Entities;

public class AlertHistory
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int KeywordId { get; set; }
    public DateTime Timestamp { get; set; }
    public double UserLat { get; set; }
    public double UserLng { get; set; }
    public bool IsResolved { get; set; }
    public bool IsSilent { get; set; }
    public string? ClientAlertId { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public User User { get; set; } = null!;
    public Keyword Keyword { get; set; } = null!;
}
