namespace SegurAppApi.Entities;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    public ICollection<EmergencyContact> EmergencyContacts { get; set; } = [];
    public ICollection<Keyword> Keywords { get; set; } = [];
    public ICollection<AlertHistory> AlertHistories { get; set; } = [];
    public ICollection<DeviceToken> DeviceTokens { get; set; } = [];
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = [];
    public ICollection<SafeZone> SafeZones { get; set; } = [];
}
