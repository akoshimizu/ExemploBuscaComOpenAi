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
    public async Task BuscaFiltraPrecoCategoriaEMaiorEstoqueNoSqlServer()
    {
        var connectionString = CriarConnectionString();
        try
        {
            await using var db = CriarContexto(connectionString);
            await db.Database.EnsureCreatedAsync();
            var frutas = new Categoria { Nome = "Frutas" };
            var laticinios = new Categoria { Nome = "Laticínios" };
            db.Produtos.AddRange(
                new Produto { Nome = "Maçã", Preco = 50, QuantidadeEstoque = 2, Categoria = frutas },
                new Produto { Nome = "Pera", Preco = 50.01m, QuantidadeEstoque = 10, Categoria = frutas },
                new Produto { Nome = "Queijo", Preco = 70, QuantidadeEstoque = 10, Categoria = laticinios });
            await db.SaveChangesAsync();
            var repository = new ProdutoBuscaRepository(db);

            var acima = await repository.BuscarAsync(new(null, "maior", 50m, false, false), default);
            Assert.Equal(new[] { "Pera", "Queijo" }, acima.Select(p => p.Nome));
            var categoria = await repository.BuscarAsync(new(laticinios.Id, null, null, false, false), default);
            Assert.Equal("Queijo", Assert.Single(categoria).Nome);
            var maior = await repository.BuscarAsync(new(null, null, null, true, false), default);
            Assert.Equal(new[] { "Pera", "Queijo" }, maior.Select(p => p.Nome));
            var filtrado = await repository.BuscarAsync(new(frutas.Id, "maior", 50m, true, true), default);
            Assert.Equal("Pera", Assert.Single(filtrado).Nome);
            var semResultado = await repository.BuscarAsync(new(999, null, null, true, true), default);
            Assert.Empty(semResultado);
            var fracionario = await repository.BuscarAsync(new(null, "maior", 50.001m, false, false), default);
            Assert.Equal(new[] { "Pera", "Queijo" }, fracionario.Select(p => p.Nome));
            var menorFracionario = await repository.BuscarAsync(new(null, "menor", 50.001m, false, false), default);
            Assert.Equal("Maçã", Assert.Single(menorFracionario).Nome);
            var menorOuIgualFracionario = await repository.BuscarAsync(new(null, "menor_ou_igual", 50.001m, false, false), default);
            Assert.Equal("Maçã", Assert.Single(menorOuIgualFracionario).Nome);
            var maiorOuIgualFracionario = await repository.BuscarAsync(new(null, "maior_ou_igual", 50.001m, false, false), default);
            Assert.Equal(new[] { "Pera", "Queijo" }, maiorOuIgualFracionario.Select(p => p.Nome));
            Assert.Empty(await repository.BuscarAsync(new(null, "igual", 50.001m, false, false), default));
            Assert.Equal("Maçã", Assert.Single(await repository.BuscarAsync(new(null, "igual", 50m, false, false), default)).Nome);
            var acimaDoMaximo = await repository.BuscarAsync(new(null, "maior", 10000000000m, false, false), default);
            Assert.Empty(acimaDoMaximo);
            Assert.Equal(3, (await repository.BuscarAsync(new(null, "menor", 10000000000m, false, false), default)).Count);
            Assert.Equal(3, (await repository.BuscarAsync(new(null, "maior", -1m, false, false), default)).Count);
            Assert.Empty(await repository.BuscarAsync(new(null, "menor", -1m, false, false), default));
        }
        finally
        {
            await ExcluirBancoDeTeste(connectionString);
        }
    }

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
                Assert.Equal(7, await db.Categorias.CountAsync());
                Assert.Equal(20, await db.Produtos.CountAsync());
                Assert.Equal("Carnes", (await db.Produtos.Include(p => p.Categoria).SingleAsync(p => p.Nome == "Carne moída")).Categoria.Nome);
                Assert.Equal("Ovos", (await db.Produtos.Include(p => p.Categoria).SingleAsync(p => p.Nome == "Ovos")).Categoria.Nome);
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
                Assert.Equal(7, await db.Categorias.CountAsync());
                Assert.Equal(19, await db.Produtos.CountAsync());
                Assert.Equal("Produto alterado", (await db.Produtos.OrderBy(p => p.Id).FirstAsync()).Nome);
            }

        }
        finally
        {
            await ExcluirBancoDeTeste(connectionString);
        }
    }

    [SqlServerFact]
    public async Task SeparacaoPreservaProdutosAlteradosEAmbiguos()
    {
        var connectionString = CriarConnectionString();
        try
        {
            await using var db = CriarContexto(connectionString);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261209213112_PopularDadosIniciais");
            var carne = await db.Produtos.Include(p => p.Categoria).SingleAsync(p => p.Nome == "Carne moída");
            var categoriaOriginal = carne.CategoriaId;
            carne.QuantidadeEstoque = 1;
            db.Produtos.Add(new Produto { Nome = "Peito de frango", Preco = 19.90m, QuantidadeEstoque = 18, CategoriaId = categoriaOriginal });
            await db.SaveChangesAsync();

            await migrator.MigrateAsync();
            db.ChangeTracker.Clear();
            var carnes = await db.Produtos.Where(p => p.Nome == "Carne moída" || p.Nome == "Peito de frango").ToListAsync();
            Assert.Equal(3, carnes.Count);
            Assert.All(carnes, p => Assert.Equal(categoriaOriginal, p.CategoriaId));
            Assert.Equal(1, carnes.Single(p => p.Nome == "Carne moída").QuantidadeEstoque);
            var ovos = await db.Produtos.Include(p => p.Categoria).SingleAsync(p => p.Nome == "Ovos");
            Assert.Equal("Ovos", ovos.Categoria.Nome);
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
