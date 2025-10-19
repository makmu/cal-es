using MongoDB.Bson.Serialization;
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

    public async Task<List<Event>> GetEventsAsync(FilterDefinition<Event> filter)
    {
        return await _events.Find(filter).SortBy(e => e.GlobalPosition).ToListAsync();
    }
    
    public async Task<Event<T>> GetEventByIdAsync<T>(Guid id) where T : class
    {
        return new Event<T>(await _events.Find(x => x.Id == id).SingleAsync());
    }
    
    public async IAsyncEnumerable<Event> WatchEventsAsync(CancellationToken cancellationToken = default)
    {
        var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<Event>>()
            .Match(change => change.OperationType == ChangeStreamOperationType.Insert);

        var options = new ChangeStreamOptions
        {
            FullDocument = ChangeStreamFullDocumentOption.Default
        };

        using var cursor = await _events.WatchAsync(pipeline, options, cancellationToken);

        while (await cursor.MoveNextAsync(cancellationToken))
        {
            foreach (var change in cursor.Current)
            {
                if (change.FullDocument != null)
                {
                    yield return change.FullDocument;
                }
            }
        }
    }
}