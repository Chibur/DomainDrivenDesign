namespace NotificationService.Infrastructure.Messaging.Public
{
    public interface IMessageHandler<TMessage>
    {
        Task Handle(Envelope<TMessage> envelope);
    }
}
