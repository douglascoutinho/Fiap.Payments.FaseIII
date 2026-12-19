using Fiap.Payments.Domain.Entity;

namespace Fiap.Payments.Domain.Repositories
{
  public interface IEventoPagamentoRepository
  {
    void Registrar(EventoPagamento evento);
    Task<IReadOnlyList<EventoPagamento>> BuscarAsync(FiltroEventoPagamento filtro, int offSet, int limit, CancellationToken cancellationToken = default);
  }
}
