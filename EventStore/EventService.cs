using MongoDB.Bson;
using MongoDB.Driver;

namespace EventStore;

public interface IEventContext
{
    public List<Event> Events { get; }

    public Task AppendAsync<T>(T @event, Guid? id = null) where T : class;
}

public interface IEventService
{
    public Task<IEventContext> GetContextAsync(FilterDefinition<Event> filter);
}

public class EventService : IEventService
{
    private readonly MongoClient _client;
    private readonly IMongoCollection<Event> _events;
    private readonly IMongoCollection<Counter> _counters;

    public EventService(EventStoreSettings settings)
    {
        _client = new MongoClient(settings.ConnectionString);
        var database = _client.GetDatabase(settings.DatabaseName);
        _events = database.GetCollection<Event>(settings.CollectionName);
        _counters = database.GetCollection<Counter>("Counters");
    }

    public async Task<IEventContext> GetContextAsync(FilterDefinition<Event> filter)
    {
        var events = await _events.Find(filter).SortBy(e => e.GlobalPosition).ToListAsync();
        return new MongoEventContext(filter, events, _client, _events, _counters);
    }
}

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