namespace Domain.Messaging.Abstractions
{
    public interface IMessageHandler<TMessage>
    {
        Task Handle(Envelope<TMessage> envelope);
    }
}
