using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class CreateAlertRequest
{
    /// <summary>
    /// Palabra clave pronunciada o detectada; debe coincidir con una keyword configurada (sin distinguir mayusculas).
    /// </summary>
    /// <example>Emergencia</example>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public required string Word { get; init; }

    /// <summary>
    /// Latitud actual del usuario al momento de la alerta.
    /// </summary>
    /// <example>-34.6151</example>
    [Range(-90, 90)]
    public double UserLat { get; init; }

    /// <summary>
    /// Longitud actual del usuario al momento de la alerta.
    /// </summary>
    /// <example>-58.4333</example>
    [Range(-180, 180)]
    public double UserLng { get; init; }
}
