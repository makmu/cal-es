using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace EventStore;

public class Event
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;
    
    [BsonElement("GlobalPosition")]
    [BsonIgnoreIfDefault]
    public long GlobalPosition { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Timestamp { get; set; }

    public BsonDocument Data { get; set; } = null!;
}

public class Event<T> where T : class
{
    public Event(Event evt)
    {
        Id = evt.Id;
        Name = evt.Name;
        GlobalPosition = evt.GlobalPosition;
        Timestamp = evt.Timestamp;
        Data = BsonSerializer.Deserialize<T>(evt.Data);
    }
    public Guid Id { get; }

    public string Name { get; }
    
    public long GlobalPosition { get; }

    public DateTime Timestamp { get; }

    public T Data { get; }
}

public static class EventExtensions
{
    public static Event<T> Deserialize<T>(this Event evt) where T : class
    {
        return new Event<T>(evt);
    }
}