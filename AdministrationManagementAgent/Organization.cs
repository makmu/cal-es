using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AdministrationProjector;

public class Organization
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;
}