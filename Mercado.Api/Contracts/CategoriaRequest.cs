using System.ComponentModel.DataAnnotations;

namespace Mercado.Api.Contracts;

public class CategoriaRequest
{
    [Required, StringLength(100)]
    public string Nome { get; set; } = string.Empty;
}

public record CategoriaResponse(int Id, string Nome);
