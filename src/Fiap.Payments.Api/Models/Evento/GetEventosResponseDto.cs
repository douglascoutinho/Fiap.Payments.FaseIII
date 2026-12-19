namespace Fiap.Payments.Api.Models.Evento
{
  public class GetEventosResponseDto
  {
    /// <summary>
    /// Identificador do evento
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Tipo do evento: PedidoRecebido, PagamentoAprovado ou PagamentoReprovado
    /// </summary>
    public string Tipo { get; set; } = string.Empty;

    /// <summary>
    /// Identificador do jogo
    /// </summary>
    public int? JogoId { get; set; }

    /// <summary>
    /// Identificador do usuário
    /// </summary>
    public int? UsuarioId { get; set; }

    /// <summary>
    /// Data e hora do evento (UTC)
    /// </summary>
    public DateTime DataHora { get; set; }

    /// <summary>
    /// Detalhes do evento (chave do pedido, preço e e-mail)
    /// </summary>
    public Dictionary<string, string> Detalhes { get; set; } = new();
  }
}
