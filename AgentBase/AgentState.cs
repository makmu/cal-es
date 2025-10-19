using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AgentBase;

public class AgentState
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }
    
    public long GlobalPosition { get; set; }
}