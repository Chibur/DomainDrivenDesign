using Domain.Persistence.Abstractions;
using Microsoft.Data.SqlClient;

namespace Domain.Persistence.MsSql
{
    internal class AggregateStoreReadRepository(string connectionString) : IAggregateStoreReadRepository
    {
        private readonly string _connectionString = connectionString;

        public async Task<AggregateStoreEntry?> Select(Guid aggregateId, string aggregateType)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var command = new SqlCommand("SELECT * FROM [dbo].[AggregateStore] WHERE [AggregateId] = @AggregateId AND [AggregateType] = @AggregateType", connection);
            command.Parameters.AddWithValue("@AggregateId", aggregateId);
            command.Parameters.AddWithValue("@AggregateType", aggregateType);

            using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync()
                ? new AggregateStoreEntry(
                    reader.GetGuid(reader.GetOrdinal("AggregateId")),
                    reader.GetString(reader.GetOrdinal("AggregateType")),
                    reader.GetString(reader.GetOrdinal("AggregateState")),
                    reader.GetDateTimeOffset(reader.GetOrdinal("LastModified")),
                    reader.GetInt32(reader.GetOrdinal("LastDomainEventSequence"))
                )
                : null;
        }
    }
}
