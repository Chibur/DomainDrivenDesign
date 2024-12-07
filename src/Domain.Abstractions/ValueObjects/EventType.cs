namespace NotificationService.Infrastructure.Domain.Public.ValueObjects
{
    public record EventType
    {
        public string Value { get; }

        public EventType(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Content cannot be empty.", nameof(value));
            }

            Value = value;
        }

        public override string ToString() => Value;

        public static implicit operator EventType(string value) => new(value);

        public static implicit operator string(EventType eventType) => eventType.Value;
    }
}
