using Mercado.Api.Contracts;
using Mercado.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Mercado.Api.Data;

public sealed record CriteriosBusca(int? CategoriaId, string? OperadorPreco, decimal? Preco, bool MaiorEstoque, bool SomenteDisponiveis);

public interface IProdutoBuscaRepository
{
    Task<List<CategoriaResponse>> ListarCategoriasAsync(CancellationToken cancellationToken);
    Task<List<ProdutoBuscaResponse>> BuscarAsync(CriteriosBusca criterios, CancellationToken cancellationToken);
}

public sealed class ProdutoBuscaRepository(MercadoDbContext db) : IProdutoBuscaRepository
{
    public Task<List<CategoriaResponse>> ListarCategoriasAsync(CancellationToken cancellationToken) =>
        db.Categorias.AsNoTracking().OrderBy(c => c.Id)
            .Select(c => new CategoriaResponse(c.Id, c.Nome)).ToListAsync(cancellationToken);

    public async Task<List<ProdutoBuscaResponse>> BuscarAsync(CriteriosBusca criterios, CancellationToken cancellationToken)
    {
        IQueryable<Produto> consulta = db.Produtos.AsNoTracking();
        if (criterios.CategoriaId is int categoriaId)
            consulta = consulta.Where(p => p.CategoriaId == categoriaId);
        if (criterios.SomenteDisponiveis)
            consulta = consulta.Where(p => p.QuantidadeEstoque > 0);

        if (criterios.Preco is decimal preco)
        {
            if (criterios.OperadorPreco is not ("maior" or "maior_ou_igual" or "menor" or "menor_ou_igual" or "igual"))
                throw new InvalidOperationException("Operador de preço inválido.");

            // Preços são armazenados em centavos; ajuste os limites antes do SQL Server arredondar o parâmetro.
            if (preco < 0 || preco > 9999999999.99m)
            {
                var todos = preco < 0
                    ? criterios.OperadorPreco is "maior" or "maior_ou_igual"
                    : criterios.OperadorPreco is "menor" or "menor_ou_igual";
                if (!todos) consulta = consulta.Where(_ => false);
            }
            else
            {
                var inferior = decimal.Floor(preco * 100) / 100;
                var superior = decimal.Ceiling(preco * 100) / 100;
                consulta = criterios.OperadorPreco switch
                {
                    "maior" => consulta.Where(p => p.Preco > inferior),
                    "maior_ou_igual" => consulta.Where(p => p.Preco >= superior),
                    "menor" => consulta.Where(p => p.Preco < superior),
                    "menor_ou_igual" => consulta.Where(p => p.Preco <= inferior),
                    "igual" when inferior == superior => consulta.Where(p => p.Preco == inferior),
                    "igual" => consulta.Where(_ => false),
                    _ => throw new InvalidOperationException("Operador de preço inválido.")
                };
            }
        }

        if (criterios.MaiorEstoque == true)
        {
            var filtrados = consulta;
            consulta = consulta.Where(p => p.QuantidadeEstoque == filtrados.Max(x => x.QuantidadeEstoque));
        }

        return await consulta.OrderBy(p => p.Id)
            .Select(p => new ProdutoBuscaResponse(p.Id, p.Nome, p.Preco, p.QuantidadeEstoque, p.CategoriaId, p.Categoria.Nome))
            .ToListAsync(cancellationToken);
    }
}
