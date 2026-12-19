namespace Fiap.Payments.Infra.NoSql
{
  public class MongoSettings
  {
    public string ConnectionString { get; set; } = "mongodb://localhost:27017";
    public string Database { get; set; } = "fiap_payments";
    public string EventosCollection { get; set; } = "eventos_pagamento";

    /// <summary>
    /// Tempo máximo para achar o servidor. O padrão do driver é 30s, o que travaria as requisições
    /// quando o MongoDB estivesse fora do ar.
    /// </summary>
    public int ServerSelectionTimeoutSeconds { get; set; } = 3;
  }
}
