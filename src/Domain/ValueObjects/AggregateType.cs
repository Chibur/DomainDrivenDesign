namespace NotificationService.Infrastructure.Domain.Public.ValueObjects
{
    public record AggregateType
    {
        public string Value { get; }

        public AggregateType(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Content cannot be empty.");
            }

            Value = value;
        }

        public override string ToString() => Value;

        public static implicit operator AggregateType(string value) => new(value);

        public static implicit operator string(AggregateType aggregateType) => aggregateType.Value;
    }
}
