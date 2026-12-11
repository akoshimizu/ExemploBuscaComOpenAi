using System.ComponentModel.DataAnnotations;

namespace Mercado.Api.Contracts;

public class ProdutoRequest : IValidatableObject
{
    [Required, StringLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required, Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? Preco { get; set; }

    [Required, Range(0, int.MaxValue)]
    public int? QuantidadeEstoque { get; set; }

    [Required, Range(1, int.MaxValue)]
    public int? CategoriaId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Preco.HasValue && decimal.Round(Preco.Value, 2) != Preco.Value)
            yield return new ValidationResult("O preço deve ter no máximo duas casas decimais.", [nameof(Preco)]);
    }
}

public record ProdutoResponse(int Id, string Nome, decimal Preco, int QuantidadeEstoque, int CategoriaId);
