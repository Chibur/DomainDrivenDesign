using System.Reflection;
using Domain.Abstractions;
using Domain.Abstractions.ValueObjects;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Domain
{
    internal class AggregateReader<TAggregate, TAggregateId>(IAggregateStoreReadRepository aggregateStoreReadRepository) : IAggregateReader<TAggregate, TAggregateId>
        where TAggregateId : BaseAggregateId
    {
        private readonly IAggregateStoreReadRepository _aggregateStoreReadRepository = aggregateStoreReadRepository;

        public async Task<TAggregate?> Select(TAggregateId aggregateId)
        {
            ArgumentNullException.ThrowIfNull(aggregateId);

            var aggregateStoreEntry = await _aggregateStoreReadRepository.Select(aggregateId, typeof(TAggregate).Name);
            if (aggregateStoreEntry == null)
            {
                return default;
            }

            var settings = new JsonSerializerSettings { ContractResolver = new PrivateSetterContractResolver() };

            var aggregate = JsonConvert.DeserializeObject<TAggregate>(aggregateStoreEntry.AggregateState, settings);
            return aggregate;
        }
    }

    public class PrivateSetterContractResolver : DefaultContractResolver
    {
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            var prop = base.CreateProperty(member, memberSerialization);

            if (!prop.Writable)
            {
                var property = member as PropertyInfo;
                if (property != null)
                {
                    var hasPrivateSetter = property.GetSetMethod(true) != null;
                    prop.Writable = hasPrivateSetter;
                }
            }

            return prop;
        }
    }
}
