using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fiap.Payments.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  [Authorize(Roles = "Administrador,Usuario")]
  public class AmbienteController : ControllerBase
  {
    readonly IConfiguration _configuration;

    public AmbienteController(IConfiguration configuration)
    {
      _configuration = configuration;
    }

    /// <summary>
    /// Verificar se as variáveis de ambiente (Azure Storage, MongoDB e JWT) estão sendo carregadas corretamente.
    /// Nenhum segredo é devolvido: só indicadores e nomes.
    /// </summary>
    /// <returns></returns>
    /// <response code="200"></response>
    [HttpGet("Variavel-Secret-V2")]
    [ProducesResponseType(typeof(string), 200)]
    [AllowAnonymous]
    public IActionResult Variavel()
    {
      var azureConnectionString = _configuration["AzureStorage:ConnectionString"];

      var variaveis = new
      {
        azureStorageConfigurado = !string.IsNullOrWhiteSpace(azureConnectionString),
        azureStorageConta = ObterNomeConta(azureConnectionString),
        mongoDbConfigurado = !string.IsNullOrWhiteSpace(_configuration["MongoDb:ConnectionString"]),
        mongoDbBanco = _configuration["MongoDb:Database"],
        jwtKeyConfigurada = !string.IsNullOrWhiteSpace(_configuration["Jwt:Key"]),
        jwtIssuer = _configuration["Jwt:Issuer"],
        ambiente = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
      };

      return Ok(variaveis);
    }

    // Nunca devolve a connection string (contém a chave da conta); só o nome da conta.
    private static string? ObterNomeConta(string? connectionString)
    {
      return connectionString?
        .Split(';', StringSplitOptions.RemoveEmptyEntries)
        .FirstOrDefault(p => p.StartsWith("AccountName=", StringComparison.OrdinalIgnoreCase))?
        .Substring("AccountName=".Length);
    }
  }
}
