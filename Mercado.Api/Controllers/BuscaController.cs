using Mercado.Api.Contracts;
using Mercado.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Mercado.Api.Controllers;

[ApiController]
[Route("api/busca")]
public class BuscaController(IBuscaService busca, ILogger<BuscaController> logger) : ControllerBase
{
    /// <summary>Consulta o catálogo em linguagem natural usando a OpenAI.</summary>
    [HttpPost]
    [ProducesResponseType<BuscaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<BuscaResponse>> Buscar(BuscaRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await busca.BuscarAsync(request.Pergunta.Trim(), cancellationToken));
        }
        catch (BuscaException ex)
        {
            logger.LogWarning("Busca indisponível: {Motivo}", ex.Message);
            return Problem(statusCode: ex.StatusCode, detail: ex.Message);
        }
    }
}
