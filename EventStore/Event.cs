using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace EventStore;

public class Event
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }
}