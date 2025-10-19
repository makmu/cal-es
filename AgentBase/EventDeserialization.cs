using Events;
using EventStore;
using MongoDB.Bson.Serialization;

namespace AgentBase;

public static class EventDeserialization
{
    public static object Deserialize(this Event evt)
    {
        switch (evt.Name)
        {
            case nameof(OrganizationAdded):
                return BsonSerializer.Deserialize<OrganizationAdded>(evt.Data);
            default:
                return null;
        }
    }
}