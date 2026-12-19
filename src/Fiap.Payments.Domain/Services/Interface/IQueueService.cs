namespace Fiap.Payments.Domain.Services.Interface
{
  public interface IQueueService
  {
    Task SendMessageAsync<T>(string targetQueue, T messageObject);
  }
}
