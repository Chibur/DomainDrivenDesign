using Microsoft.Data.SqlClient;
using NotificationService.Infrastructure.SqlPersistance.Public;

namespace NotificationService.Infrastructure.SqlPersistance
{
    internal class AggregateStoreWriteRepository
    {
        private readonly SqlConnection _connection;
        private SqlTransaction _transaction;

        public AggregateStoreWriteRepository(SqlConnection connection)
        {
            _connection = connection;
        }

        public void SetTransaction(SqlTransaction transaction)
        {
            _transaction = transaction;
        }

        public async Task Upsert(AggregateStoreEntry aggregateStoreEntry)
        {
            const string query = """
                MERGE [dbo].[AggregateStore] AS target
                USING (SELECT @AggregateId AS AggregateId, @AggregateType AS AggregateType) AS source
                ON target.[AggregateId] = source.AggregateId AND target.[AggregateType] = source.AggregateType
                WHEN MATCHED THEN
                    UPDATE SET
                        [AggregateState] = @AggregateState,
                        [LastModified] = @LastModified,
                        [LastDomainEventSequence] = @LastDomainEventSequence
                WHEN NOT MATCHED THEN
                    INSERT ([AggregateId], [AggregateType], [AggregateState], [LastModified], [LastDomainEventSequence])
                    VALUES (@AggregateId, @AggregateType, @AggregateState, @LastModified, @LastDomainEventSequence);
                """;

            using var command = new SqlCommand(query, _connection, _transaction);
            command.Parameters.AddWithValue("@AggregateId", aggregateStoreEntry.AggregateId);
            command.Parameters.AddWithValue("@AggregateType", aggregateStoreEntry.AggregateType);
            command.Parameters.AddWithValue("@AggregateState", aggregateStoreEntry.AggregateState);
            command.Parameters.AddWithValue("@LastModified", aggregateStoreEntry.LastModified);
            command.Parameters.AddWithValue("@LastDomainEventSequence", aggregateStoreEntry.LastDomainEventSequence);

            await command.ExecuteNonQueryAsync();
        }
    }
}
