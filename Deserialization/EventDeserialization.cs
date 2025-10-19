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
                return new Event<OrganizationAdded>(evt);
            default:
                return null;
        }
    }
}