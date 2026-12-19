using Fiap.Payments.Api.Models.Evento;
using Fiap.Payments.Domain.Entity;
using Fiap.Payments.Domain.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fiap.Payments.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  [Authorize(Roles = "Administrador")]
  public class EventoController : ControllerBase
  {
    readonly EventoPagamentoService _eventoPagamentoService;

    public EventoController(EventoPagamentoService eventoPagamentoService)
    {
      _eventoPagamentoService = eventoPagamentoService;
    }

    /// <summary>
    /// Consulta os eventos de pagamento gravados no MongoDB (pedido recebido, pagamento aprovado e reprovado).
    /// </summary>
    /// <param name="tipo">PedidoRecebido, PagamentoAprovado ou PagamentoReprovado</param>
    /// <param name="idJogo">Identificador do jogo</param>
    /// <param name="idUsuario">Identificador do usuário</param>
    /// <param name="de">Data inicial (UTC)</param>
    /// <param name="ate">Data final (UTC)</param>
    /// <param name="offSet">Quantidade de registros a pular</param>
    /// <param name="limit">Quantidade máxima de registros (1 a 200)</param>
    /// <response code="200">Eventos encontrados, do mais recente para o mais antigo</response>
    [HttpGet("")]
    [ProducesResponseType(typeof(GetEventosResponseDto[]), 200)]
    public async Task<IActionResult> Get(
      [FromQuery] string? tipo,
      [FromQuery] int? idJogo,
      [FromQuery] int? idUsuario,
      [FromQuery] DateTime? de,
      [FromQuery] DateTime? ate,
      [FromQuery] int offSet = 0,
      [FromQuery] int limit = 50,
      CancellationToken cancellationToken = default)
    {
      var filtro = new FiltroEventoPagamento
      {
        Tipo = tipo,
        JogoId = idJogo,
        UsuarioId = idUsuario,
        De = de,
        Ate = ate
      };

      var eventos = await _eventoPagamentoService.BuscarAsync(filtro, Math.Max(offSet, 0), Math.Clamp(limit, 1, 200), cancellationToken);

      var dto = eventos.Select(x => new GetEventosResponseDto
      {
        Id = x.Id,
        Tipo = x.Tipo,
        JogoId = x.JogoId,
        UsuarioId = x.UsuarioId,
        DataHora = x.DataHora,
        Detalhes = x.Detalhes
      }).ToArray();

      return Ok(dto);
    }
  }
}
