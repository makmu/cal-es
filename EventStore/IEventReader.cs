namespace EventStore;

internal interface IEventReader
{
    public Task<List<Event>> ReadAsync();
}