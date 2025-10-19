using AgentBase;
using Deserialization;
using Events;
using EventStore;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConsumerAgent;

public class ConsumerProjector : EventProjectorBase<ConsumerAgentSettings>
{
    private readonly IMongoCollection<TranslationDocument> _translations;

    public ConsumerProjector(ConsumerAgentSettings settings,
        ILogger<ConsumerProjector> logger, EventService eventService) : base(settings, logger, eventService)
    {
        _translations = Database.GetCollection<TranslationDocument>("TranslationDocuments");
    }

    protected override async Task ProcessEventAsync(Event @event, CancellationToken cancellationToken)
    {
        switch (@event.Name)
        {
            case nameof(LanguageAddedToProject):
                await Apply(new Event<LanguageAddedToProject>(@event));
                break;
            case nameof(KeyTranslated):
                await Apply(new Event<KeyTranslated>(@event));
                break;
            default:
                return;
        }
    }

    private async Task Apply(Event<LanguageAddedToProject> @event)
    {
        var keysAdded = await EventService.GetEventsAsync(Builders<Event>.Filter.And(
            Builders<Event>.Filter.Eq(x => x.Name, nameof(KeyAdded)),
            Builders<Event>.Filter.Eq("Data.ProjectAddedId", @event.Data.ProjectAddedId)));

        var project = await EventService.GetEventByIdAsync<ProjectAdded>(@event.Data.ProjectAddedId);
        var team = await EventService.GetEventByIdAsync<TeamAdded>(project.Data.TeamAddedId);
        var organization = await EventService.GetEventByIdAsync<OrganizationAdded>(team.Data.OrganizationAddedId);

        var translations = keysAdded.Select(x => x.Deserialize<KeyAdded>())
            .ToDictionary(x => x.Data.Key, _ => string.Empty);

        await _translations.InsertOneAsync(new TranslationDocument
        {
            OrganizationId = organization.Id,
            OrganizationName = organization.Data.Name,
            TeamId = team.Id,
            TeamName = team.Data.Name,
            ProjectId = @event.Data.ProjectAddedId,
            ProjectName = project.Data.Name,
            Language = @event.Data.Language,
            Translations = translations.ToBsonDocument()
        });
    }

    private async Task Apply(Event<KeyTranslated> @event)
    {
        var keysAdded = await EventService.GetEventsAsync(Builders<Event>.Filter.And(
            Builders<Event>.Filter.Eq(x => x.Name, nameof(KeyAdded)),
            Builders<Event>.Filter.Eq(x => x.Id, @event.Data.KeyAddedId)));

        var keyAdded = keysAdded.SingleOrDefault()?.Deserialize<KeyAdded>();
        if (keyAdded == null)
        {
            Logger.LogError("Could not update translation document: key with id {keyId} not found",
                @event.Data.KeyAddedId);
            return;
        }

        var filter = Builders<TranslationDocument>.Filter.And(
            Builders<TranslationDocument>.Filter.Eq(x => x.ProjectId, keyAdded.Data.ProjectAddedId),
            Builders<TranslationDocument>.Filter.Eq(x => x.Language, @event.Data.Language));

        // Build the aggregation pipeline
        var pipeline = PipelineDefinition<TranslationDocument, TranslationDocument>.Create(
            new BsonDocument("$set", new BsonDocument
            {
                {
                    "Translations", new BsonDocument
                    {
                        {
                            "$setField", new BsonDocument
                            {
                                { "field", keyAdded.Data.Key },
                                { "input", "$Translations" },
                                { "value", BsonValue.Create(@event.Data.Text) }
                            }
                        }
                    }
                }
            })
        );
        try
        {
            await _translations.UpdateOneAsync(filter, pipeline);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Could not update translation document");
        }
    }
}