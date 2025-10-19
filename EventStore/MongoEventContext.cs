using MongoDB.Bson;
using MongoDB.Driver;

namespace EventStore;

public class MongoEventContext(
    FilterDefinition<Event> filterDefinition,
    List<Event> events,
    MongoClient client,
    IMongoCollection<Event> eventCollection,
    IMongoCollection<Counter> counterCollection)
    : IEventContext
{
    public List<Event> Events => events;

    public async Task AppendAsync<T>(T @event, Guid? id = null) where T : class
    {
        using var session = await client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            var contextGlobalPosition = Events.LastOrDefault()?.GlobalPosition ?? 0;

            var lastEvent = await eventCollection.Find(filterDefinition).SortByDescending(e => e.GlobalPosition)
                .FirstOrDefaultAsync();

            if (lastEvent?.GlobalPosition > contextGlobalPosition)
            {
                throw new InvalidOperationException("Event context changed");
            }

            // Context not changed and still valid, proceed with insert
            var bsonDocument = @event.ToBsonDocument();

            var evt = new Event
            {
                Id = id ?? Guid.NewGuid(),
                Name = @event.GetType().Name,
                Timestamp = DateTime.UtcNow,
                Data = bsonDocument,
                GlobalPosition = await GetNextGlobalPositionAsync(session)
            };

            await eventCollection.InsertOneAsync(session, evt);

            // Commit the transaction
            await session.CommitTransactionAsync();
        }
        catch
        {
            await session.AbortTransactionAsync();
            throw;
        }
    }

    private async Task<long> GetNextGlobalPositionAsync(IClientSessionHandle session)
    {
        var filter = Builders<Counter>.Filter.Eq(c => c.Id, "GlobalPosition");
        var update = Builders<Counter>.Update.Inc(c => c.Sequence, 1);
        var options = new FindOneAndUpdateOptions<Counter>
        {
            ReturnDocument = ReturnDocument.After,
            IsUpsert = true
        };

        var counter = await counterCollection.FindOneAndUpdateAsync(session, filter, update, options);
        return counter.Sequence;
    }
}