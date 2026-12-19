using Fiap.Payments.Domain.Entity;
using Fiap.Payments.Domain.Entity.Enum;
using Fiap.Payments.Domain.Repositories;
using Fiap.Payments.Domain.Services.Event;
using Fiap.Payments.Domain.Services.Interface;
using Fiap.Users.Domain.Entity.Enum;
using System.Globalization;

namespace Fiap.Payments.Domain.Services
{
  public class PagamentoService
  {
    /// <summary>Fila consumida pela própria API de pagamentos (publicada pelo catálogo).</summary>
    public const string FilaPedidoRealizado = "queue-order-placed";

    /// <summary>Resultado do pagamento para o catálogo (coloca o jogo na biblioteca).</summary>
    public const string FilaCatalogo = "catalogo-payment-processed-event";

    /// <summary>Resultado do pagamento para a Azure Function de notificações (e-mail).</summary>
    public const string FilaNotificacao = "notificacao-payment-processed-event";

    IQueueService _queue;
    IEventoPagamentoRepository _eventos;

    public PagamentoService(IQueueService queue, IEventoPagamentoRepository eventos)
    {
      _queue = queue;
      _eventos = eventos;
    }

    public async Task Processar(EventResult<ProcessarPagamentoEvent>? result)
    {
      // Sem dados não há o que processar. Antes, uma mensagem assim gerava um pagamento "zerado".
      if (result?.Data == null)
        throw new ArgumentException("Mensagem de pedido sem dados (Data).");

      var idUsuario = result.Data.IdUsuario;
      var idJogo = result.Data.IdJogo;

      _eventos.Registrar(new EventoPagamento
      (
        tipo: TipoEventoPagamentoEnum.PedidoRecebido.ToString(),
        jogoId: idJogo,
        usuarioId: idUsuario,
        detalhes: Detalhes(result.Key, result.Data.Preco, result.Data.Email)
      ));

      var status = SimuladorPagamento.Simular();

      var input = new EventResult<ProcessarPagamentoEvent>
      {
        Key = result.Key,
        Event = "PaymentProcessedEvent",
        Data = new ProcessarPagamentoEvent
        {
          IdUsuario = idUsuario,
          Nome = result.Data.Nome,
          Email = result.Data.Email ?? string.Empty,
          IdJogo = idJogo,
          Preco = result.Data.Preco,
          StatusPagamento = status
        }
      };

      // Antes: uma exchange "fanout" do RabbitMQ entregava a mesma mensagem ao catálogo e às notificações.
      // Agora: a mesma mensagem é publicada nas duas filas do Azure Storage Queue.
      await _queue.SendMessageAsync(FilaCatalogo, input);
      await _queue.SendMessageAsync(FilaNotificacao, input);

      _eventos.Registrar(new EventoPagamento
      (
        tipo: (status == StatusPagamentoEnum.Aprovado ? TipoEventoPagamentoEnum.PagamentoAprovado : TipoEventoPagamentoEnum.PagamentoReprovado).ToString(),
        jogoId: idJogo,
        usuarioId: idUsuario,
        detalhes: Detalhes(result.Key, result.Data.Preco, result.Data.Email)
      ));
    }

    static Dictionary<string, string> Detalhes(Guid key, decimal preco, string? email) => new()
    {
      ["chave"] = key.ToString(),
      ["preco"] = preco.ToString(CultureInfo.InvariantCulture),
      ["email"] = email ?? string.Empty
    };
  }
}
