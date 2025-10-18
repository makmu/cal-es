using MongoDB.Bson;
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