using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mercado.Api.Contracts;
using Mercado.Api.Data;

namespace Mercado.Api.Services;

public interface IBuscaService
{
    Task<BuscaResponse> BuscarAsync(string pergunta, CancellationToken cancellationToken);
}

public sealed class BuscaException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class BuscaService(IProdutoBuscaRepository repository, HttpClient httpClient, IConfiguration configuration) : IBuscaService
{
    public async Task<BuscaResponse> BuscarAsync(string pergunta, CancellationToken cancellationToken)
    {
        var chave = configuration["OpenAI:ApiKey"];
        var modelo = configuration["OpenAI:Model"];
        if (string.IsNullOrWhiteSpace(chave))
            throw new BuscaException(503, "Configure a chave OpenAI:ApiKey para utilizar a busca.");
        if (string.IsNullOrWhiteSpace(modelo) ||
            !Uri.TryCreate(configuration["OpenAI:BaseUrl"], UriKind.Absolute, out var baseUrl) ||
            baseUrl.Scheme != Uri.UriSchemeHttps || !baseUrl.AbsolutePath.EndsWith('/'))
            throw new BuscaException(503, "A configuração de modelo ou URL da OpenAI é inválida.");

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUrl, "responses"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", chave);
        request.Content = JsonContent.Create(new
        {
            model = modelo,
            store = false,
            instructions = "Interprete a pergunta como busca de produtos e chame buscar_produtos uma única vez. " +
                "Não invente filtros. Marque suportada como false quando a pergunta for ambígua, solicitar " +
                "alterações, contagens, ordenação, limites ou outros critérios que a função não consiga representar. " +
                "Use maior_estoque para retornar todos os produtos empatados na maior quantidade, após os demais filtros.",
            input = pergunta,
            parallel_tool_calls = false,
            tool_choice = "required",
            tools = new[]
            {
                new
                {
                    type = "function",
                    name = "buscar_produtos",
                    description = "Busca produtos por categoria exata, comparação de preço e/ou maior estoque.",
                    strict = true,
                    parameters = new
                    {
                        type = "object",
                        properties = new
                        {
                            suportada = new { type = "boolean", description = "False se a pergunta não puder ser representada exatamente." },
                            categoria = new { type = new[] { "string", "null" }, description = "Nome exato da categoria, ou null." },
                            operador_preco = new { type = new[] { "string", "null" }, @enum = new string?[] { "maior", "maior_ou_igual", "menor", "menor_ou_igual", "igual", null } },
                            preco = new { type = new[] { "number", "null" }, description = "Valor a comparar, ou null." },
                            maior_estoque = new { type = "boolean", description = "True somente para produtos com a maior quantidade de estoque." }
                        },
                        required = new[] { "suportada", "categoria", "operador_preco", "preco", "maior_estoque" },
                        additionalProperties = false
                    }
                }
            }
        });

        CriteriosBusca criterios;
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new BuscaException(502, $"A OpenAI rejeitou a solicitação (HTTP {(int)response.StatusCode}). Verifique a chave, os créditos e o modelo configurado.");

            var resultado = await response.Content.ReadFromJsonAsync<OpenAiResponse>(cancellationToken: cancellationToken);
            var chamadas = resultado?.Output?.Where(item => item.Type == "function_call").ToArray();
            if (resultado?.Status != "completed" || chamadas?.Length != 1 ||
                chamadas[0].Name != "buscar_produtos")
                throw new BuscaException(502, "A OpenAI não retornou uma busca válida e completa.");
            var argumentosJson = chamadas[0].Arguments;
            if (string.IsNullOrWhiteSpace(argumentosJson))
                throw new BuscaException(502, "A OpenAI não retornou uma busca válida e completa.");

            var argumentos = JsonSerializer.Deserialize<ArgumentosBusca>(argumentosJson,
                new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow });
            if (argumentos is null || argumentos.Suportada is null || argumentos.MaiorEstoque is null ||
                (argumentos.OperadorPreco is null) != (argumentos.Preco is null) ||
                (argumentos.OperadorPreco is not null && argumentos.OperadorPreco is not ("maior" or "maior_ou_igual" or "menor" or "menor_ou_igual" or "igual")) ||
                (argumentos.Categoria is not null && (string.IsNullOrWhiteSpace(argumentos.Categoria) || argumentos.Categoria.Length > 100)))
                throw new BuscaException(502, "A OpenAI retornou critérios de busca inválidos.");
            if (argumentos.Suportada == false)
                throw new BuscaException(422, "Não foi possível representar essa pergunta como uma busca de produtos suportada. Reformule a pergunta.");

            criterios = new(argumentos.Suportada, argumentos.Categoria, argumentos.OperadorPreco, argumentos.Preco, argumentos.MaiorEstoque);
        }
        catch (HttpRequestException)
        {
            throw new BuscaException(502, "Não foi possível conectar à OpenAI.");
        }
        catch (JsonException)
        {
            throw new BuscaException(502, "A OpenAI retornou uma resposta inválida.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BuscaException(504, "A solicitação à OpenAI excedeu o tempo limite.");
        }

        return new BuscaResponse(await repository.BuscarAsync(criterios, cancellationToken));
    }

    private sealed record OpenAiResponse(string? Status, OpenAiItem[]? Output);
    private sealed record OpenAiItem(string? Type, string? Name, string? Arguments);
    private sealed record ArgumentosBusca(
        [property: JsonRequired, JsonPropertyName("suportada")] bool? Suportada,
        [property: JsonRequired, JsonPropertyName("categoria")] string? Categoria,
        [property: JsonRequired, JsonPropertyName("operador_preco")] string? OperadorPreco,
        [property: JsonRequired, JsonPropertyName("preco")] decimal? Preco,
        [property: JsonRequired, JsonPropertyName("maior_estoque")] bool? MaiorEstoque);
}
