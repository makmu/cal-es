using MongoDB.Driver;

namespace EventStore;

public class EventService: IEventWriter, IEventReader
{
    public EventService(EventStoreSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        _events = database.GetCollection<Event>(settings.CollectionName);

    }
    private readonly IMongoCollection<Event> _events;
    
    public Task WriteAsync(Event @event)
    {
        return _events.InsertOneAsync(@event);
    }

    public Task<List<Event>> ReadAsync()
    {
        return _events.Find(_ => true).ToListAsync();
    }
}