using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class UpdateSafeZoneRequest
{
    [Required(ErrorMessage = "El nombre de la zona segura es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "La dirección de la zona segura es obligatoria.")]
    [StringLength(250, ErrorMessage = "La dirección no puede superar los 250 caracteres.")]
    public string Address { get; set; } = string.Empty;

    [StringLength(20)]
    public string? StreetNumber { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(100)]
    public string? State { get; set; }

    [StringLength(250)]
    public string? AdditionalReference { get; set; }

    [Required(ErrorMessage = "La latitud es obligatoria.")]
    [Range(-90.0, 90.0, ErrorMessage = "La latitud debe estar entre -90 y 90.")]
    public double Latitude { get; set; }

    [Required(ErrorMessage = "La longitud es obligatoria.")]
    [Range(-180.0, 180.0, ErrorMessage = "La longitud debe estar entre -180 y 180.")]
    public double Longitude { get; set; }

    [Range(10, 10000, ErrorMessage = "El radio de cobertura debe ser de al menos 10 metros.")]
    public int RadiusMeters { get; set; } = 100;
}

