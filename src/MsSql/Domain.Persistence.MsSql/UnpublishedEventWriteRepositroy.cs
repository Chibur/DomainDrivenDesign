using Microsoft.Data.SqlClient;
using NotificationService.Infrastructure.SqlPersistance.Public;

namespace NotificationService.Infrastructure.SqlPersistance
{
    internal class UnpublishedEventWriteRepositroy
    {
        private readonly SqlConnection _connection;
        private SqlTransaction _transaction;

        public UnpublishedEventWriteRepositroy(SqlConnection connection)
        {
            _connection = connection;
        }

        public void SetTransaction(SqlTransaction transaction)
        {
            _transaction = transaction;
        }

        public async Task Insert(IEnumerable<UnpublishedEvent> unpublishedEvents)
        {
            const string query =
                @"
            INSERT INTO [dbo].[UnpublishedEventStore]
                ([AggregateId], [AggregateType], [Sequence], [EventType], [Payload], [Timestamp])
            VALUES
                (@AggregateId, @AggregateType, @Sequence, @EventType, @Payload, @Timestamp);";

            foreach (var unpublishedEvent in unpublishedEvents)
            {
                using (var command = new SqlCommand(query, _connection, _transaction))
                {
                    command.Parameters.AddWithValue("@AggregateId", unpublishedEvent.AggregateId);
                    command.Parameters.AddWithValue("@AggregateType", unpublishedEvent.AggregateType);
                    command.Parameters.AddWithValue("@Sequence", unpublishedEvent.Sequence);
                    command.Parameters.AddWithValue("@EventType", unpublishedEvent.EventType);
                    command.Parameters.AddWithValue("@Payload", unpublishedEvent.Payload);
                    command.Parameters.AddWithValue("@Timestamp", unpublishedEvent.Timestamp);

                    await command.ExecuteNonQueryAsync();
                }
            }
        }
    }
}
