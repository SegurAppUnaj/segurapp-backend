using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class CreateKeywordRequest
{
    /// <summary>
    /// Palabra clave para activar una alerta.
    /// </summary>
    /// <example>auxilio</example>
    [Required]
    public required string Word { get; init; }

    /// <summary>
    /// Identificador del contacto asociado a la keyword.
    /// </summary>
    /// <example>12</example>
    [Range(1, int.MaxValue)]
    public int ContactId { get; init; }
}
