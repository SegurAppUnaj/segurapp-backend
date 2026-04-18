namespace SegurAppApi.DTOs;

public record CreateContactRequest(string Name, string Phone, double Lat, double Lng);
