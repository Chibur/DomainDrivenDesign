using Microsoft.Data.SqlClient;
using NotificationService.Infrastructure.SqlPersistance.Public;

namespace NotificationService.Infrastructure.SqlPersistance
{
    internal class AggregateUnitOfWork : IAggregateUnitOfWork
    {
        private readonly SqlConnection _connection;
        private SqlTransaction _transaction;

        private readonly AggregateStoreWriteRepository _aggregateStoreRepository;
        public UnpublishedEventWriteRepositroy _unpublishedEventStoreRepository;

        public AggregateUnitOfWork(string connectionString)
        {
            _connection = new SqlConnection(connectionString);
            _aggregateStoreRepository = new AggregateStoreWriteRepository(_connection);
            _unpublishedEventStoreRepository = new UnpublishedEventWriteRepositroy(_connection);
        }

        public async Task BeginTransaction()
        {
            await _connection.OpenAsync();
            _transaction = _connection.BeginTransaction();
            _aggregateStoreRepository.SetTransaction(_transaction);
            _unpublishedEventStoreRepository.SetTransaction(_transaction);
        }

        public async Task DoWork(AggregateStoreEntry aggregateStoreEntry, IEnumerable<UnpublishedEvent> unpublishedEvents)
        {
            try
            {
                await BeginTransaction();
                await _aggregateStoreRepository.Upsert(aggregateStoreEntry);
                await _unpublishedEventStoreRepository.Insert(unpublishedEvents);
                await CommitTransaction();
            }
            catch (Exception)
            {
                await Rollback();
                throw;
            }
            finally
            {
                Dispose();
            }
        }

        public async Task CommitTransaction()
        {
            await _transaction.CommitAsync();
            await _connection.CloseAsync();
        }

        public async Task Rollback()
        {
            await _transaction.RollbackAsync();
            await _connection.CloseAsync();
        }

        public void Dispose()
        {
            _transaction?.Dispose();
            _connection?.Dispose();
        }
    }
}
