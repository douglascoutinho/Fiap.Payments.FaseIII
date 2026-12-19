using Fiap.Payments.Domain.Entity;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.IdGenerators;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Fiap.Payments.Infra.NoSql
{
  /// <summary>
  /// Contexto de acesso ao MongoDB
  /// </summary>
  public class MongoContext
  {
    private readonly MongoSettings _settings;
    private volatile bool _indicesCriados;

    static MongoContext()
    {
      // Mapeamento feito aqui para manter a entidade de domínio livre de atributos do MongoDB.
      if (!BsonClassMap.IsClassMapRegistered(typeof(EventoPagamento)))
      {
        BsonClassMap.RegisterClassMap<EventoPagamento>(map =>
        {
          map.AutoMap();
          map.SetIgnoreExtraElements(true);
          map.MapIdMember(x => x.Id)
             .SetIdGenerator(StringObjectIdGenerator.Instance)
             .SetSerializer(new StringSerializer(BsonType.ObjectId));
          map.MapMember(x => x.DataHora).SetSerializer(new DateTimeSerializer(DateTimeKind.Utc));
        });
      }
    }

    public MongoContext(MongoSettings settings)
    {
      _settings = settings;

      var clientSettings = MongoClientSettings.FromConnectionString(settings.ConnectionString);
      clientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(settings.ServerSelectionTimeoutSeconds);
      clientSettings.ConnectTimeout = TimeSpan.FromSeconds(settings.ServerSelectionTimeoutSeconds);

      Database = new MongoClient(clientSettings).GetDatabase(settings.Database);
    }

    public IMongoDatabase Database { get; }

    public IMongoCollection<EventoPagamento> EventosPagamento =>
      Database.GetCollection<EventoPagamento>(_settings.EventosCollection);

    /// <summary>
    /// Indices de consulta
    /// </summary>
    public async Task GarantirIndicesAsync()
    {
      if (_indicesCriados) return;

      var indices = Builders<EventoPagamento>.IndexKeys;

      await EventosPagamento.Indexes.CreateManyAsync(new[]
      {
        new CreateIndexModel<EventoPagamento>(indices.Descending(x => x.DataHora)),
        new CreateIndexModel<EventoPagamento>(indices.Ascending(x => x.JogoId).Descending(x => x.DataHora)),
        new CreateIndexModel<EventoPagamento>(indices.Ascending(x => x.UsuarioId).Descending(x => x.DataHora)),
        new CreateIndexModel<EventoPagamento>(indices.Ascending(x => x.Tipo).Descending(x => x.DataHora))
      });

      _indicesCriados = true;
    }
  }
}
