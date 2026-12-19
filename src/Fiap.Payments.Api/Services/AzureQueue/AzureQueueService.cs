using Azure.Storage.Queues;
using Fiap.Payments.Domain.Services.Interface;
using System.Text.Json;

namespace Fiap.Payments.Api.Services.AzureQueue
{
  /// <summary>
  /// Publica mensagens no Azure Storage Queue. Substitui o antigo PublishService (RabbitMQ).
  /// </summary>
  public class AzureQueueService : IQueueService
  {
    // Sem configuração, usa o emulador local (Azurite).
    private const string ConnectionStringPadrao = "UseDevelopmentStorage=true";

    private readonly IConfiguration _configuration;
    private QueueServiceClient? _client;

    public AzureQueueService(IConfiguration configuration)
    {
      _configuration = configuration;
    }

    /// <summary>
    /// Connection string da conta de armazenamento (ou do emulador, quando não configurada).
    /// </summary>
    public static string ObterConnectionString(IConfiguration configuration)
    {
      var connectionString = configuration["AzureStorage:ConnectionString"];

      return string.IsNullOrWhiteSpace(connectionString)
        ? ConnectionStringPadrao
        : connectionString.Trim();
    }

    /// <summary>
    /// Envia a mensagem (serializada em JSON, texto puro).
    /// Diferente das outras APIs, aqui o erro NÃO é engolido: se o envio falhar, o consumidor não apaga
    /// o pedido da fila e ele é processado de novo, em vez de o pagamento se perder.
    /// </summary>
    public async Task SendMessageAsync<T>(string targetQueue, T messageObject)
    {
      _client ??= new QueueServiceClient(ObterConnectionString(_configuration));

      var queue = _client.GetQueueClient(targetQueue);

      await queue.CreateIfNotExistsAsync();

      await queue.SendMessageAsync(JsonSerializer.Serialize(messageObject));
    }
  }
}
