using System.ComponentModel.DataAnnotations;

namespace Mercado.Api.Contracts;

/// <summary>Consulta em linguagem natural sobre o catálogo.</summary>
public sealed record BuscaRequest
{
    [Required, StringLength(1000)]
    public required string Pergunta { get; init; }
}

/// <summary>Produtos encontrados no catálogo.</summary>
public sealed record BuscaResponse(IReadOnlyList<ProdutoBuscaResponse> Produtos);

/// <summary>Produto encontrado, com sua categoria e estoque atuais.</summary>
public sealed record ProdutoBuscaResponse(int Id, string Nome, decimal Preco, int QuantidadeEstoque, int CategoriaId, string Categoria);
