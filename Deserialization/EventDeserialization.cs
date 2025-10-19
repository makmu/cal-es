using Events;
using EventStore;
using MongoDB.Bson.Serialization;

namespace Deserialization;

public static class EventDeserialization
{
    public static object Deserialize(this Event evt)
    {
        switch (evt.Name)
        {
            case nameof(OrganizationAdded):
                return Deserialize<OrganizationAdded>(evt);
            default:
                return null;
        }
    }

    public static T Deserialize<T>(this Event evt)
    {
        return BsonSerializer.Deserialize<T>(evt.Data);
    }
}