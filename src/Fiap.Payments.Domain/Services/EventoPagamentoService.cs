using Fiap.Payments.Domain.Entity;
using Fiap.Payments.Domain.Repositories;

namespace Fiap.Payments.Domain.Services
{
  public class EventoPagamentoService
  {
    IEventoPagamentoRepository _eventoPagamentoRepository;

    public EventoPagamentoService(IEventoPagamentoRepository eventoPagamentoRepository)
    {
      _eventoPagamentoRepository = eventoPagamentoRepository;
    }

    public Task<IReadOnlyList<EventoPagamento>> BuscarAsync(FiltroEventoPagamento filtro, int offSet, int limit, CancellationToken cancellationToken = default)
    {
      return _eventoPagamentoRepository.BuscarAsync(filtro, offSet, limit, cancellationToken);
    }
  }
}
