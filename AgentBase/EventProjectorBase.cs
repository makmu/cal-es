using EventStore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace AgentBase;

public abstract class EventProjectorBase<TSettings> : BackgroundService where TSettings : AgentSettingsBase
{
    private readonly ILogger<EventProjectorBase<TSettings>> _logger;
    private readonly EventService _eventService;
    private readonly IMongoCollection<AgentState> _state;
    protected readonly IMongoDatabase Database;

    protected EventProjectorBase(TSettings settings, ILogger<EventProjectorBase<TSettings>> logger,
        EventService eventService)
    {
        var client = new MongoClient(settings.ConnectionString);
        Database = client.GetDatabase(settings.DatabaseName);
        _state = Database.GetCollection<AgentState>("_AgentState");
        _logger = logger;
        _eventService = eventService;
    }

    private async Task<long> ResumeGlobalPositionAsync()
    {
        var state = await _state.Find(_ => true).FirstOrDefaultAsync();
        return state?.GlobalPosition ?? 0;
    }

    protected abstract Task ProcessEventAsync(Event @event, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Event Processor Worker starting...");

        var globalPosition = await ResumeGlobalPositionAsync();

        var context = await _eventService.GetContextAsync(Builders<Event>.Filter.Gt("GlobalPosition", globalPosition));
        foreach (var @event in context.Events)
        {
            await ProcessEventAsync(@event, stoppingToken);
        }

        try
        {
            await foreach (var @event in _eventService.WatchEventsAsync(stoppingToken))
            {
                _logger.LogInformation(
                    "Processing event: {EventName} (ID: {EventId}, GlobalPosition: {GlobalPosition})",
                    @event.Name,
                    @event.Id,
                    @event.GlobalPosition);

                await ProcessEventAsync(@event, stoppingToken);
                await UpdateAgentStateAsync(@event);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Event Processor Worker stopping due to cancellation...");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Event Processor Worker");
            throw;
        }
    }

    private async Task UpdateAgentStateAsync(Event @event)
    {
        var filter = Builders<AgentState>.Filter.Empty;
        var update = Builders<AgentState>.Update.Set(c => c.GlobalPosition, @event.GlobalPosition);
        var options = new FindOneAndUpdateOptions<AgentState>
        {
            IsUpsert = true
        };

        await _state.FindOneAndUpdateAsync(filter, update, options);
    }
}