namespace SegurAppApi.DTOs;

public record RegisterRequest(string Name, string Email, string Phone, string Password);
