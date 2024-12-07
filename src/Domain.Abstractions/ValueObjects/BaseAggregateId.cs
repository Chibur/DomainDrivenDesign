namespace NotificationService.Infrastructure.Domain.Public.ValueObjects
{
    public abstract record BaseAggregateId
    {
        public Guid Value { get; }

        public BaseAggregateId(Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("AggregateId cannot be empty.");
            }

            Value = value;
        }

        public override string ToString() => Value.ToString();

        public static implicit operator Guid(BaseAggregateId id) => id.Value;
    }
}
