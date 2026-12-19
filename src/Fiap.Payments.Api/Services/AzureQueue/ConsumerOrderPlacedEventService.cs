using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using Fiap.Payments.Domain.Services;
using Fiap.Payments.Domain.Services.Event;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fiap.Payments.Api.Services.AzureQueue
{
  /// <summary>
  /// Consome a fila "queue-order-placed" (Azure Storage Queue), simula o pagamento e publica o resultado
  /// nas filas do catálogo e das notificações. Substitui o antigo consumidor do RabbitMQ.
  /// </summary>
  public class ConsumerOrderPlacedEventService : BackgroundService
  {
    public const string QueueName = "queue-order-placed";
    private const string PoisonQueueName = QueueName + "-poison";

    // Depois dessa quantidade de tentativas a mensagem vai para a fila "-poison" (mesmo padrão da Azure Function de notificações).
    private const int MaxDequeueCount = 5;

    private static readonly TimeSpan IntervaloOcioso = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan IntervaloErro = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan TempoDeProcessamento = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
      PropertyNameCaseInsensitive = true,
      Converters = { new JsonStringEnumConverter() } // aceita "Aprovado" e também o número 1
    };

    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ConsumerOrderPlacedEventService> _logger;

    private QueueClient? _fila;
    private QueueClient? _filaPoison;

    public ConsumerOrderPlacedEventService(
      IConfiguration configuration,
      IServiceProvider serviceProvider,
      ILogger<ConsumerOrderPlacedEventService> logger)
    {
      _configuration = configuration;
      _serviceProvider = serviceProvider;
      _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
      _logger.LogInformation("Consumidor da fila '{Fila}' iniciado.", QueueName);

      while (!stoppingToken.IsCancellationRequested)
      {
        var espera = IntervaloOcioso;

        try
        {
          await InicializarAsync(stoppingToken);

          var mensagens = (await _fila!.ReceiveMessagesAsync(
            maxMessages: 10,
            visibilityTimeout: TempoDeProcessamento,
            cancellationToken: stoppingToken)).Value;

          foreach (var mensagem in mensagens)
            await ProcessarAsync(mensagem, stoppingToken);

          // Havia mensagens: busca de novo logo em seguida.
          if (mensagens.Length > 0) espera = TimeSpan.Zero;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
          break;
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Falha ao consultar a fila '{Fila}'. Nova tentativa em {Segundos}s.", QueueName, IntervaloErro.TotalSeconds);

          _fila = null;
          _filaPoison = null;
          espera = IntervaloErro;
        }

        if (espera > TimeSpan.Zero)
        {
          try { await Task.Delay(espera, stoppingToken); }
          catch (OperationCanceledException) { break; }
        }
      }
    }

    private async Task InicializarAsync(CancellationToken cancellationToken)
    {
      if (_fila is not null && _filaPoison is not null) return;

      var connectionString = AzureQueueService.ObterConnectionString(_configuration);

      var fila = new QueueClient(connectionString, QueueName);
      var filaPoison = new QueueClient(connectionString, PoisonQueueName);

      await fila.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
      await filaPoison.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

      _fila = fila;
      _filaPoison = filaPoison;
    }

    private async Task ProcessarAsync(QueueMessage mensagem, CancellationToken cancellationToken)
    {
      if (mensagem.DequeueCount > MaxDequeueCount)
      {
        _logger.LogError("Mensagem {Id} excedeu {Max} tentativas e foi enviada para '{Poison}'.", mensagem.MessageId, MaxDequeueCount, PoisonQueueName);
        await EnviarParaPoisonAsync(mensagem, cancellationToken);
        return;
      }

      EventResult<ProcessarPagamentoEvent>? evento;

      try
      {
        evento = LerEvento(mensagem.MessageText);
      }
      catch (Exception ex) when (ex is JsonException or FormatException)
      {
        _logger.LogError(ex, "Mensagem {Id} com formato inválido, enviada para '{Poison}'.", mensagem.MessageId, PoisonQueueName);
        await EnviarParaPoisonAsync(mensagem, cancellationToken);
        return;
      }

      if (evento?.Data == null)
      {
        _logger.LogError("Mensagem {Id} sem dados (Data), enviada para '{Poison}'.", mensagem.MessageId, PoisonQueueName);
        await EnviarParaPoisonAsync(mensagem, cancellationToken);
        return;
      }

      try
      {
        _logger.LogInformation("Pedido recebido: {Evento} - {Chave} - Usuário {Usuario} - Jogo {Jogo} - Preço {Preco}", evento?.Event, evento?.Key, evento?.Data?.IdUsuario, evento?.Data?.IdJogo, evento?.Data?.Preco);

        using var scope = _serviceProvider.CreateScope();
        var pagamentoService = scope.ServiceProvider.GetRequiredService<PagamentoService>();

        await pagamentoService.Processar(evento);

        await _fila!.DeleteMessageAsync(mensagem.MessageId, mensagem.PopReceipt, cancellationToken);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        // Sem apagar a mensagem: ela volta para a fila quando o tempo de processamento acabar.
        _logger.LogError(ex, "Falha ao processar a mensagem {Id} (tentativa {Tentativa}/{Max}). Ela voltará para a fila.", mensagem.MessageId, mensagem.DequeueCount, MaxDequeueCount);
      }
    }

    /// <summary>
    /// Lê o JSON da mensagem. Aceita texto puro (padrão) e, por segurança, Base64 (mensagem criada pelo portal com "Base64" marcado).
    /// </summary>
    private static EventResult<ProcessarPagamentoEvent>? LerEvento(string texto)
    {
      try
      {
        return JsonSerializer.Deserialize<EventResult<ProcessarPagamentoEvent>>(texto, JsonOptions);
      }
      catch (JsonException)
      {
        var decodificado = Encoding.UTF8.GetString(Convert.FromBase64String(texto));
        return JsonSerializer.Deserialize<EventResult<ProcessarPagamentoEvent>>(decodificado, JsonOptions);
      }
    }

    private async Task EnviarParaPoisonAsync(QueueMessage mensagem, CancellationToken cancellationToken)
    {
      try
      {
        await _filaPoison!.SendMessageAsync(mensagem.MessageText, cancellationToken: cancellationToken);
        await _fila!.DeleteMessageAsync(mensagem.MessageId, mensagem.PopReceipt, cancellationToken);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        _logger.LogError(ex, "Falha ao mover a mensagem {Id} para '{Poison}'.", mensagem.MessageId, PoisonQueueName);
      }
    }
  }
}
