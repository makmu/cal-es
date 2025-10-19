using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ConsumerAgent;

public class TranslationDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; }
    public Guid TeamId { get; set; }
    public string TeamName { get; set; }
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; }
    public string Language { get; set; }

    public BsonDocument Translations { get; set; } = null!;
}