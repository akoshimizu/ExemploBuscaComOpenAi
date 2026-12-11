using Mercado.Api.Data;
using Mercado.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Mercado.Api.Tests;

public class MigrationsSqlServerTests
{
    [SqlServerFact]
    public async Task BancoNovoRecebeCargaUmaVez()
    {
        var connectionString = CriarConnectionString();
        try
        {
            using (var factory = new SqlServerFactory(connectionString))
            using (var client = factory.CreateClient())
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<MercadoDbContext>();
                Assert.Equal(5, await db.Categorias.CountAsync());
                Assert.Equal(20, await db.Produtos.CountAsync());
                var produto = await db.Produtos.OrderBy(p => p.Id).FirstAsync();
                produto.Nome = "Produto alterado";
                db.Produtos.Remove(await db.Produtos.OrderByDescending(p => p.Id).FirstAsync());
                await db.SaveChangesAsync();
            }

            using (var factory = new SqlServerFactory(connectionString))
            using (var client = factory.CreateClient())
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<MercadoDbContext>();
                Assert.Equal(5, await db.Categorias.CountAsync());
                Assert.Equal(19, await db.Produtos.CountAsync());
                Assert.Equal("Produto alterado", (await db.Produtos.OrderBy(p => p.Id).FirstAsync()).Nome);
            }
        }
        finally
        {
            await ExcluirBancoDeTeste(connectionString);
        }
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BancoComDadosNaoRecebeCarga(bool incluirProduto)
    {
        var connectionString = CriarConnectionString();
        try
        {
            await using (var db = CriarContexto(connectionString))
            {
                await db.GetService<IMigrator>().MigrateAsync("20261209212308_Inicial");
                var categoria = new Categoria { Nome = "Categoria existente" };
                db.Categorias.Add(categoria);
                if (incluirProduto) db.Produtos.Add(new Produto
                {
                    Nome = "Produto existente", Preco = 2.50m, QuantidadeEstoque = 7, Categoria = categoria
                });
                await db.SaveChangesAsync();
            }

            using var factory = new SqlServerFactory(connectionString);
            using var client = factory.CreateClient();
            using var scope = factory.Services.CreateScope();
            var contexto = scope.ServiceProvider.GetRequiredService<MercadoDbContext>();
            var categoriaExistente = Assert.Single(await contexto.Categorias.ToListAsync());
            Assert.Equal("Categoria existente", categoriaExistente.Nome);
            var produtos = await contexto.Produtos.ToListAsync();
            if (incluirProduto)
            {
                var produtoExistente = Assert.Single(produtos);
                Assert.Equal("Produto existente", produtoExistente.Nome);
                Assert.Equal(2.50m, produtoExistente.Preco);
                Assert.Equal(7, produtoExistente.QuantidadeEstoque);
            }
            else
            {
                Assert.Empty(produtos);
            }
        }
        finally
        {
            await ExcluirBancoDeTeste(connectionString);
        }
    }

    private static string CriarConnectionString() =>
        new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MERCADO_TEST_SQLSERVER"))
        {
            InitialCatalog = $"MercadoTeste_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;

    private static MercadoDbContext CriarContexto(string connectionString) =>
        new(new DbContextOptionsBuilder<MercadoDbContext>().UseSqlServer(connectionString).Options);

    private static async Task ExcluirBancoDeTeste(string connectionString)
    {
        await using var db = CriarContexto(connectionString);
        await db.Database.EnsureDeletedAsync();
    }

    private sealed class SqlServerFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:Mercado", connectionString);
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MERCADO_TEST_SQLSERVER")))
                Skip = "Configure MERCADO_TEST_SQLSERVER para executar testes de integração SQL Server.";
        }
    }

    private sealed class SqlServerTheoryAttribute : TheoryAttribute
    {
        public SqlServerTheoryAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MERCADO_TEST_SQLSERVER")))
                Skip = "Configure MERCADO_TEST_SQLSERVER para executar testes de integração SQL Server.";
        }
    }
}
