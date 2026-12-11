using Mercado.Api.Contracts;
using Mercado.Api.Data;
using Mercado.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Mercado.Api.Controllers;

[ApiController]
[Route("api/categorias")]
public class CategoriasController(MercadoDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CategoriaResponse>>> Listar(CancellationToken cancellationToken) =>
        await db.Categorias.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CategoriaResponse(c.Id, c.Nome))
            .ToListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategoriaResponse>> Buscar(int id, CancellationToken cancellationToken)
    {
        var categoria = await db.Categorias.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoriaResponse(c.Id, c.Nome))
            .SingleOrDefaultAsync(cancellationToken);
        return categoria is null ? NotFound() : Ok(categoria);
    }

    [HttpPost]
    public async Task<ActionResult<CategoriaResponse>> Criar(CategoriaRequest request, CancellationToken cancellationToken)
    {
        var categoria = new Categoria { Nome = request.Nome.Trim() };
        db.Categorias.Add(categoria);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Buscar), new { id = categoria.Id }, new CategoriaResponse(categoria.Id, categoria.Nome));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, CategoriaRequest request, CancellationToken cancellationToken)
    {
        var categoria = await db.Categorias.FindAsync([id], cancellationToken);
        if (categoria is null) return NotFound();

        categoria.Nome = request.Nome.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, CancellationToken cancellationToken)
    {
        var categoria = await db.Categorias.FindAsync([id], cancellationToken);
        if (categoria is null) return NotFound();
        if (await db.Produtos.AnyAsync(p => p.CategoriaId == id, cancellationToken))
            return Conflict(new ProblemDetails { Status = 409, Title = "A categoria possui produtos e não pode ser excluída." });

        db.Categorias.Remove(categoria);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "A categoria possui produtos e não pode ser excluída." });
        }
        return NoContent();
    }
}
