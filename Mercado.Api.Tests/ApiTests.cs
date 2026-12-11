using System.Net;
using System.Net.Http.Json;
using Mercado.Api.Contracts;
using Mercado.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Mercado.Api.Tests;

public class ApiTests
{
    [Fact]
    public async Task CrudEEstoqueRespeitamRelacionamento()
    {
        using var factory = new MercadoFactory();
        using var client = factory.CreateClient();

        var categoriaCriada = await client.PostAsJsonAsync("/api/categorias", new { nome = "Frutas" });
        Assert.Equal(HttpStatusCode.Created, categoriaCriada.StatusCode);
        var categoria = await categoriaCriada.Content.ReadFromJsonAsync<CategoriaResponse>();
        Assert.NotNull(categoria);
        Assert.Equal(categoria, await client.GetFromJsonAsync<CategoriaResponse>(categoriaCriada.Headers.Location));

        var produtoCriado = await client.PostAsJsonAsync("/api/produtos", new
        {
            nome = "Maçã", preco = 4.50m, quantidadeEstoque = 20, categoriaId = categoria.Id
        });
        Assert.Equal(HttpStatusCode.Created, produtoCriado.StatusCode);
        var produto = await produtoCriado.Content.ReadFromJsonAsync<ProdutoResponse>();
        Assert.NotNull(produto);
        Assert.Equal(produto, await client.GetFromJsonAsync<ProdutoResponse>(produtoCriado.Headers.Location));
        Assert.Single((await client.GetFromJsonAsync<List<ProdutoResponse>>("/api/produtos"))!);
        Assert.Single((await client.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias"))!);

        var categoriaAtualizada = await client.PutAsJsonAsync($"/api/categorias/{categoria.Id}", new { nome = "Hortifruti" });
        Assert.Equal(HttpStatusCode.NoContent, categoriaAtualizada.StatusCode);
        Assert.Equal("Hortifruti", (await client.GetFromJsonAsync<CategoriaResponse>($"/api/categorias/{categoria.Id}"))!.Nome);

        var produtoAtualizado = await client.PutAsJsonAsync($"/api/produtos/{produto.Id}", new
        {
            nome = "Maçã verde", preco = 5.25m, quantidadeEstoque = 3, categoriaId = categoria.Id
        });
        Assert.Equal(HttpStatusCode.NoContent, produtoAtualizado.StatusCode);
        var atualizado = await client.GetFromJsonAsync<ProdutoResponse>($"/api/produtos/{produto.Id}");
        Assert.Equal("Maçã verde", atualizado!.Nome);
        Assert.Equal(5.25m, atualizado.Preco);
        Assert.Equal(3, atualizado.QuantidadeEstoque);

        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/categorias/{categoria.Id}")).StatusCode);
        Assert.NotNull(await client.GetFromJsonAsync<ProdutoResponse>($"/api/produtos/{produto.Id}"));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/produtos/{produto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/produtos/{produto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categorias/{categoria.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/categorias/{categoria.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("""{"nome":" ","preco":1,"quantidadeEstoque":1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","quantidadeEstoque":1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","preco":-1,"quantidadeEstoque":1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","preco":1.001,"quantidadeEstoque":1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","preco":10000000000,"quantidadeEstoque":1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","preco":1,"quantidadeEstoque":-1,"categoriaId":1}""")]
    [InlineData("""{"nome":"Arroz","preco":1,"quantidadeEstoque":1,"categoriaId":999}""")]
    public async Task ProdutoInvalidoRetornaBadRequest(string json)
    {
        using var factory = new MercadoFactory();
        using var client = factory.CreateClient();
        using var conteudo = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/produtos", conteudo);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<ProdutoResponse>>("/api/produtos"))!);
    }

    [Fact]
    public async Task ValidacaoENaoEncontradosSaoInformados()
    {
        using var factory = new MercadoFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categorias", new { nome = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/categorias/123")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/categorias/123")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/produtos/123")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/produtos/123",
            new { nome = "Arroz", preco = 1, quantidadeEstoque = 0, categoriaId = 1 })).StatusCode);
    }

    private sealed class MercadoFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _connection.Open();
            builder.ConfigureServices(services =>
            {
                var migrationService = services.Single(d =>
                    d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AplicarMigrations));
                services.Remove(migrationService);
                services.RemoveAll<DbContextOptions<MercadoDbContext>>();
                services.AddDbContext<MercadoDbContext>(options => options.UseSqlite(_connection));
                using var provider = services.BuildServiceProvider();
                using var scope = provider.CreateScope();
                scope.ServiceProvider.GetRequiredService<MercadoDbContext>().Database.EnsureCreated();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }
}
