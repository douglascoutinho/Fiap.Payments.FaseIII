namespace Fiap.Payments.Domain.Entity
{
  public class FiltroEventoPagamento
  {
    public string? Tipo { get; set; }
    public int? JogoId { get; set; }
    public int? UsuarioId { get; set; }
    public DateTime? De { get; set; }
    public DateTime? Ate { get; set; }
  }
}
