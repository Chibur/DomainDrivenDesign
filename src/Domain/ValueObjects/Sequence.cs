namespace NotificationService.Infrastructure.Domain.Public.ValueObjects
{
    public record Sequence
    {
        public int Value { get; }

        public Sequence(int? value) => Value = value ?? throw new ArgumentException("Sequence cannot be null");

        public static implicit operator Sequence(int? value) => new(value);

        public static implicit operator int?(Sequence sequence) => sequence.Value;

        public static implicit operator int(Sequence sequence) => sequence.Value;
    }
}
