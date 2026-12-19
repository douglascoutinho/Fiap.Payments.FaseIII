namespace Fiap.Payments.Domain.Entity
{
  public class EventoPagamento
  {
    protected EventoPagamento() { }

    public EventoPagamento(string tipo, int? jogoId = null, int? usuarioId = null, Dictionary<string, string>? detalhes = null)
    {
      Tipo = tipo;
      JogoId = jogoId;
      UsuarioId = usuarioId;
      DataHora = DateTime.UtcNow;
      Detalhes = detalhes ?? new Dictionary<string, string>();
    }

    public string? Id { get; private set; }
    public string Tipo { get; private set; } = string.Empty;
    public int? JogoId { get; private set; }
    public int? UsuarioId { get; private set; }
    public DateTime DataHora { get; private set; } = DateTime.UtcNow;
    public Dictionary<string, string> Detalhes { get; private set; } = new();
  }
}
