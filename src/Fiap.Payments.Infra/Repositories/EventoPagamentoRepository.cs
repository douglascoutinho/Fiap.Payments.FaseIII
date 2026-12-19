using Fiap.Payments.Domain.Entity;
using Fiap.Payments.Domain.Repositories;
using Fiap.Payments.Infra.NoSql;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Fiap.Payments.Infra.Repositories
{
  public class EventoPagamentoRepository : IEventoPagamentoRepository
  {
    private readonly MongoContext _context;
    private readonly ILogger<EventoPagamentoRepository> _logger;

    public EventoPagamentoRepository(MongoContext context, ILogger<EventoPagamentoRepository> logger)
    {
      _context = context;
      _logger = logger;
    }

    public void Registrar(EventoPagamento evento)
    {
      // Dispara sem esperar (fire-and-forget): o log não pode deixar a operação mais lenta.
      _ = GravarAsync(evento);
    }

    private async Task GravarAsync(EventoPagamento evento)
    {
      try
      {
        await _context.GarantirIndicesAsync();
        await _context.EventosPagamento.InsertOneAsync(evento);
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Falha ao gravar o evento {Tipo} no MongoDB.", evento.Tipo);
      }
    }

    public async Task<IReadOnlyList<EventoPagamento>> BuscarAsync(
      FiltroEventoPagamento filtro, int offSet, int limit, CancellationToken cancellationToken = default)
    {
      var builder = Builders<EventoPagamento>.Filter;
      var filtros = new List<FilterDefinition<EventoPagamento>>();

      if (!string.IsNullOrWhiteSpace(filtro.Tipo))
        filtros.Add(builder.Eq(x => x.Tipo, filtro.Tipo));

      if (filtro.JogoId.HasValue)
        filtros.Add(builder.Eq(x => x.JogoId, filtro.JogoId));

      if (filtro.UsuarioId.HasValue)
        filtros.Add(builder.Eq(x => x.UsuarioId, filtro.UsuarioId));

      if (filtro.De.HasValue)
        filtros.Add(builder.Gte(x => x.DataHora, ParaUtc(filtro.De.Value)));

      if (filtro.Ate.HasValue)
        filtros.Add(builder.Lte(x => x.DataHora, ParaUtc(filtro.Ate.Value)));

      var filtroFinal = filtros.Count == 0 ? builder.Empty : builder.And(filtros);

      return await _context.EventosPagamento
        .Find(filtroFinal)
        .SortByDescending(x => x.DataHora)
        .Skip(offSet)
        .Limit(limit)
        .ToListAsync(cancellationToken);
    }

    private static DateTime ParaUtc(DateTime data) =>
      data.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(data, DateTimeKind.Utc)
        : data.ToUniversalTime();
  }
}
