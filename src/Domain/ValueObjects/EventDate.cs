namespace NotificationService.Infrastructure.Domain.Public.ValueObjects
{
    public record EventDate
    {
        public DateTimeOffset Value { get; init; }

        public EventDate(DateTimeOffset value)
        {
            if (value == DateTimeOffset.MinValue)
            {
                throw new ArgumentException("Event date cannot be the minimum value.");
            }

            if (value > DateTimeOffset.Now)
            {
                throw new ArgumentException("Event date must be in the past.");
            }

            Value = value;
        }

        public override string ToString() => Value.ToString("o");

        public static implicit operator EventDate(DateTimeOffset value) => new(value);

        public static implicit operator DateTimeOffset(EventDate eventDate) => eventDate.Value;
    }
}
