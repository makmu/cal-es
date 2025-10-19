using AgentBase;
using Deserialization;
using Events;
using EventStore;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace AdministrationManagementAgent;

public class AdministrationProjector : EventProjectorBase<AdministrationManagementAgentSettings>
{
    private readonly IMongoCollection<Organization> _organizations;

    public AdministrationProjector(AdministrationManagementAgentSettings settings,
        ILogger<AdministrationProjector> logger, EventService eventService) : base(settings, logger, eventService)
    {
        _organizations = Database.GetCollection<Organization>("Organizations");
    }

    protected override async Task ProcessEventAsync(Event @event, CancellationToken cancellationToken)
    {
        var evt = @event.Deserialize();

        switch (evt)
        {
            case OrganizationAdded added:
                await _organizations.InsertOneAsync(new Organization
                {
                    Id = @event.Id,
                    Name = added.Name
                });
                break;
            default:
                return;
        }
    }
}