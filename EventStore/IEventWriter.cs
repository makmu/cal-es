namespace EventStore;

public interface IEventWriter
{
    public Task WriteAsync(Event @event);
}