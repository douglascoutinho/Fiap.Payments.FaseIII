using Fiap.Payments.Api.Services.AzureQueue;
using Fiap.Payments.Domain.Repositories;
using Fiap.Payments.Domain.Services.Interface;
using Fiap.Payments.Infra.NoSql;
using Fiap.Payments.Infra.Repositories;

namespace Fiap.Payments.Api.Services.IoC
{
  /// <summary>
  /// Classe de configuração de IoC
  /// </summary>
  public static class Configuration
  {
    /// <summary>
    /// Registrar as dependencias dentro do motor de IoC
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <returns></returns>
    public static IServiceCollection RegisterDependencies(this IServiceCollection services, IConfiguration configuration)
    {
      // Consumidor da fila de pedido realizado (Azure Storage Queue)
      services.AddHostedService<ConsumerOrderPlacedEventService>();

      // Interfaces
      services.AddSingleton<IQueueService, AzureQueueService>();

      // NoSQL (MongoDB): eventos/auditoria dos pagamentos
      var mongoPadrao = new MongoSettings();
      var mongoSettings = new MongoSettings
      {
        ConnectionString = ValorOuPadrao(configuration["MongoDb:ConnectionString"], mongoPadrao.ConnectionString),
        Database = ValorOuPadrao(configuration["MongoDb:Database"], mongoPadrao.Database),
        EventosCollection = ValorOuPadrao(configuration["MongoDb:EventosCollection"], mongoPadrao.EventosCollection)
      };

      services.AddSingleton(mongoSettings);
      services.AddSingleton<MongoContext>();
      services.AddScoped<IEventoPagamentoRepository, EventoPagamentoRepository>();

      // Domain Services			
      services.AddScoped<Domain.Services.PagamentoService>();
      services.AddScoped<Domain.Services.EventoPagamentoService>();

      return services;
    }

    private static string ValorOuPadrao(string? valor, string padrao) =>
      string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
  }
}
