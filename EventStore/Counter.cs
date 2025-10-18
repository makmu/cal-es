using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace EventStore;

public class Counter
{
    [BsonId] public string Id { get; set; }

    public long Sequence { get; set; }
}