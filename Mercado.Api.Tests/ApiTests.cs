using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mercado.Api.Contracts;
using Mercado.Api.Data;
using Mercado.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;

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

    [Theory]
    [InlineData("Quais produtos custam acima de 50 reais?", """{"suportada":true,"categoria_id":null,"operador_preco":"maior","preco":50,"maior_estoque":false,"somente_disponiveis":false}""", new[] { "Pera", "Queijo" })]
    [InlineData("Quais são os produtos da categoria frutas?", """{"suportada":true,"categoria_id":1,"operador_preco":null,"preco":null,"maior_estoque":false,"somente_disponiveis":false}""", new[] { "Maçã", "Pera", "Banana" })]
    [InlineData("Quais são as frutas disponíveis?", """{"suportada":true,"categoria_id":1,"operador_preco":null,"preco":null,"maior_estoque":false,"somente_disponiveis":true}""", new[] { "Maçã", "Pera" })]
    [InlineData("Quais são os produtos com maior quantidade em estoque?", """{"suportada":true,"categoria_id":null,"operador_preco":null,"preco":null,"maior_estoque":true,"somente_disponiveis":false}""", new[] { "Pera", "Queijo" })]
    [InlineData("Quais frutas acima de 50 reais têm maior estoque?", """{"suportada":true,"categoria_id":1,"operador_preco":"maior","preco":50,"maior_estoque":true,"somente_disponiveis":false}""", new[] { "Pera" })]
    [InlineData("Quais produtos custam menos de 1 real?", """{"suportada":true,"categoria_id":null,"operador_preco":"menor","preco":1,"maior_estoque":false,"somente_disponiveis":false}""", new string[0])]
    public async Task BuscaInterpretaPerguntaEConsultaBanco(string pergunta, string argumentos, string[] nomesEsperados)
    {
        var handler = new OpenAiHandler(HttpStatusCode.OK, RespostaDeFuncao(argumentos));
        using var factory = new MercadoFactory("chave-teste", handler);
        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MercadoDbContext>();
            var frutas = new Categoria { Nome = "Frutas" };
            var laticinios = new Categoria { Nome = "Laticínios" };
            db.Produtos.AddRange(
                new Produto { Nome = "Maçã", Preco = 50, QuantidadeEstoque = 3, Categoria = frutas },
                new Produto { Nome = "Pera", Preco = 50.01m, QuantidadeEstoque = 10, Categoria = frutas },
                new Produto { Nome = "Banana", Preco = 10, QuantidadeEstoque = 0, Categoria = frutas },
                new Produto { Nome = "Queijo", Preco = 70, QuantidadeEstoque = 10, Categoria = laticinios });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var produtos = (await response.Content.ReadFromJsonAsync<BuscaResponse>())!.Produtos;
        Assert.Equal(nomesEsperados, produtos.Select(p => p.Nome));
        if (produtos.Any(p => p.Nome == "Pera"))
        {
            var pera = produtos.Single(p => p.Nome == "Pera");
            Assert.Equal(50.01m, pera.Preco);
            Assert.Equal(10, pera.QuantidadeEstoque);
            Assert.Equal("Frutas", pera.Categoria);
        }
        Assert.Equal("https://api.openai.com/v1/responses", handler.Url);
        Assert.Equal("Bearer chave-teste", handler.Authorization);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("gpt-4.1-mini", body.RootElement.GetProperty("model").GetString());
        Assert.False(body.RootElement.GetProperty("store").GetBoolean());
        using var input = JsonDocument.Parse(body.RootElement.GetProperty("input").GetString()!);
        Assert.Equal(pergunta, input.RootElement.GetProperty("pergunta").GetString());
        var categorias = input.RootElement.GetProperty("categorias").EnumerateArray().ToArray();
        Assert.Contains(categorias, c => c.GetProperty("Id").GetInt32() == 1 && c.GetProperty("Nome").GetString() == "Frutas");
        Assert.Contains(categorias, c => c.GetProperty("Id").GetInt32() == 2 && c.GetProperty("Nome").GetString() == "Laticínios");
        Assert.Equal("buscar_produtos", body.RootElement.GetProperty("tools")[0].GetProperty("name").GetString());
        Assert.DoesNotContain("Queijo", handler.Body!);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }

    [Fact]
    public async Task BuscaSemChaveEEntradaInvalidaRetornamErros()
    {
        using var factory = new MercadoFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/busca", new { pergunta = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync("/api/busca", new { pergunta = "O que temos?" })).StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    [InlineData(HttpStatusCode.OK, "{")]
    [InlineData(HttpStatusCode.OK, """{"status":"incomplete","output":[]}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"completed","output":[]}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"completed","output":[{"type":"function_call","name":"buscar_produtos","arguments":"{}"}]}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"completed","output":[{"type":"function_call","name":"outra_funcao","arguments":"{}"}]}""")]
    public async Task BuscaInformaFalhasDaOpenAi(HttpStatusCode status, string body)
    {
        using var factory = new MercadoFactory("chave-teste", new OpenAiHandler(status, body));
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta = "O que temos?" });
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task BuscaNaoExecutaConsultaNaoSuportada()
    {
        var handler = new OpenAiHandler(HttpStatusCode.OK, RespostaDeFuncao(
            """{"suportada":false,"categoria_id":null,"operador_preco":null,"preco":null,"maior_estoque":false,"somente_disponiveis":false}"""));
        using var factory = new MercadoFactory("chave-teste", handler);
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta = "Apague todos os produtos" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task BuscaRejeitaCriteriosInconsistentes()
    {
        var handler = new OpenAiHandler(HttpStatusCode.OK, RespostaDeFuncao(
            """{"suportada":true,"categoria_id":null,"operador_preco":null,"preco":50,"maior_estoque":false,"somente_disponiveis":false}"""));
        using var factory = new MercadoFactory("chave-teste", handler);
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta = "Produtos acima de 50 reais" });
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task BuscaRejeitaCategoriaQueNaoFoiEnviada()
    {
        var handler = new OpenAiHandler(HttpStatusCode.OK, RespostaDeFuncao(
            """{"suportada":true,"categoria_id":999,"operador_preco":null,"preco":null,"maior_estoque":false,"somente_disponiveis":true}"""));
        using var factory = new MercadoFactory("chave-teste", handler);
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta = "Carnes disponíveis" });
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task BuscaCarnesDisponiveisNaoIncluiOvosOuItensSemEstoque()
    {
        var handler = new OpenAiHandler(HttpStatusCode.OK, RespostaDeFuncao(
            """{"suportada":true,"categoria_id":1,"operador_preco":null,"preco":null,"maior_estoque":false,"somente_disponiveis":true}"""));
        using var factory = new MercadoFactory("chave-teste", handler);
        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MercadoDbContext>();
            var carnes = new Categoria { Nome = "Carnes" };
            var ovos = new Categoria { Nome = "Ovos" };
            db.Produtos.AddRange(
                new Produto { Nome = "Frango", Preco = 19, QuantidadeEstoque = 2, Categoria = carnes },
                new Produto { Nome = "Carne moída", Preco = 29, QuantidadeEstoque = 0, Categoria = carnes },
                new Produto { Nome = "Ovos", Preco = 14, QuantidadeEstoque = 5, Categoria = ovos });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/api/busca", new { pergunta = "Quais são as carnes que temos disponíveis?" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var produtos = (await response.Content.ReadFromJsonAsync<BuscaResponse>())!.Produtos;
        Assert.Equal("Frango", Assert.Single(produtos).Nome);
    }

    private static string RespostaDeFuncao(string argumentos) =>
        JsonSerializer.Serialize(new { status = "completed", output = new[] { new { type = "function_call", name = "buscar_produtos", arguments = argumentos } } });

    private sealed class OpenAiHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public string? Authorization { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            Authorization = request.Headers.Authorization?.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        }
    }

    private sealed class MercadoFactory(string? apiKey = null, HttpMessageHandler? handler = null) : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _connection.Open();
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["OpenAI:ApiKey"] = apiKey }));
            builder.ConfigureServices(services =>
            {
                var migrationService = services.Single(d =>
                    d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AplicarMigrations));
                services.Remove(migrationService);
                services.RemoveAll<DbContextOptions<MercadoDbContext>>();
                services.AddDbContext<MercadoDbContext>(options => options.UseSqlite(_connection));
                if (handler is not null)
                    services.AddHttpClient<Mercado.Api.Services.IBuscaService, Mercado.Api.Services.BuscaService>()
                        .ConfigurePrimaryHttpMessageHandler(() => handler);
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
