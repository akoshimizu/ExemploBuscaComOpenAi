using Mercado.Api.Contracts;
using Mercado.Api.Data;
using Mercado.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Mercado.Api.Controllers;

[ApiController]
[Route("api/produtos")]
public class ProdutosController(MercadoDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProdutoResponse>>> Listar(CancellationToken cancellationToken) =>
        await db.Produtos.AsNoTracking()
            .OrderBy(p => p.Id)
            .Select(p => new ProdutoResponse(p.Id, p.Nome, p.Preco, p.QuantidadeEstoque, p.CategoriaId))
            .ToListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProdutoResponse>> Buscar(int id, CancellationToken cancellationToken)
    {
        var produto = await db.Produtos.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProdutoResponse(p.Id, p.Nome, p.Preco, p.QuantidadeEstoque, p.CategoriaId))
            .SingleOrDefaultAsync(cancellationToken);
        return produto is null ? NotFound() : Ok(produto);
    }

    [HttpPost]
    public async Task<ActionResult<ProdutoResponse>> Criar(ProdutoRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Categorias.AnyAsync(c => c.Id == request.CategoriaId, cancellationToken))
            return CategoriaInexistente();

        var produto = new Produto
        {
            Nome = request.Nome.Trim(),
            Preco = request.Preco!.Value,
            QuantidadeEstoque = request.QuantidadeEstoque!.Value,
            CategoriaId = request.CategoriaId!.Value
        };
        db.Produtos.Add(produto);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            return CategoriaInexistente();
        }
        return CreatedAtAction(nameof(Buscar), new { id = produto.Id }, Resposta(produto));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, ProdutoRequest request, CancellationToken cancellationToken)
    {
        var produto = await db.Produtos.FindAsync([id], cancellationToken);
        if (produto is null) return NotFound();
        if (!await db.Categorias.AnyAsync(c => c.Id == request.CategoriaId, cancellationToken))
            return CategoriaInexistente();

        produto.Nome = request.Nome.Trim();
        produto.Preco = request.Preco!.Value;
        produto.QuantidadeEstoque = request.QuantidadeEstoque!.Value;
        produto.CategoriaId = request.CategoriaId!.Value;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            return CategoriaInexistente();
        }
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, CancellationToken cancellationToken)
    {
        var produto = await db.Produtos.FindAsync([id], cancellationToken);
        if (produto is null) return NotFound();
        db.Produtos.Remove(produto);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private ActionResult CategoriaInexistente()
    {
        ModelState.AddModelError(nameof(ProdutoRequest.CategoriaId), "A categoria informada não existe.");
        return ValidationProblem(ModelState);
    }

    private static ProdutoResponse Resposta(Produto produto) =>
        new(produto.Id, produto.Nome, produto.Preco, produto.QuantidadeEstoque, produto.CategoriaId);
}
