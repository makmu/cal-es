using AdministrationManagementAgent;
using AgentBase;
using ConsumerAgent;
using Deserialization;
using Events;
using EventStore;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);
BsonSerializer.RegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));


// Add EventStore service
builder.Services.AddSingleton<EventService>(_ =>
{
    var settings = builder.Configuration.GetSection("EventStore").Get<EventStoreSettings>();
    return new EventService(settings!);
});

// Add AdministrationManagementAgent settings
builder.Services.AddSingleton<AdministrationManagementAgentSettings>(_ =>
{
    var settings = builder.Configuration.GetSection("AdministrationManagementAgent")
        .Get<AdministrationManagementAgentSettings>();
    return settings!;
});

// Add ConsumerAgent settings
builder.Services.AddSingleton<ConsumerAgentSettings>(_ =>
{
    var settings = builder.Configuration.GetSection("ConsumerAgent")
        .Get<ConsumerAgentSettings>();
    return settings!;
});

// Add background event processor projectors
builder.Services.AddHostedService<AdministrationProjector>();
builder.Services.AddHostedService<ConsumerProjector>();

// Add agent services
builder.Services.AddSingleton<AdministrationManagementService>();
builder.Services.AddSingleton<ConsumerService>();

// Add services to the container.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Event API",
        Version = "v1",
        Description = "A simple API to store and retrieve events"
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Weather Forecast API v1");
        options.RoutePrefix = string.Empty; // Set Swagger UI at the app's root
    });
}

app.UseHttpsRedirection();

app.MapGet("/events/query", async ([FromServices] EventService es) =>
    {
        var context = await es.GetContextAsync(Builders<Event>.Filter.Empty);
        return Results.Ok(context.Events);
    })
    .WithName("GetEvents");

app.MapPost("/organizations/add", async ([FromBody] OrganizationDto orga, [FromServices] EventService es) =>
    {
        var context = await es.GetContextAsync(Builders<Event>.Filter.And(
            Builders<Event>.Filter.Eq(e => e.Name, nameof(OrganizationAdded)),
            Builders<Event>.Filter.Eq("Data.Name", orga.Name)));
        if (context.Events.Count > 0)
        {
            return Results.Conflict(new
            {
                error = "Organization with this name already added",
                name = orga.Name
            });
        }

        await context.AppendAsync(new OrganizationAdded(orga.Name), orga.Id);
        return Results.Ok();
    })
    .WithName("AddOrganization");

app.MapGet("/organizations/query",
    async ([FromServices] AdministrationManagementService service) =>
    Results.Ok((object?)await service.GetOrganizationsAsync()));

app.MapPost("/teams/add", async ([FromBody] TeamDto team, [FromServices] EventService es) =>
    {
        var context = await es.GetContextAsync(
            Builders<Event>.Filter.Or(
                Builders<Event>.Filter.And(
                    Builders<Event>.Filter.Eq(e => e.Name, nameof(OrganizationAdded)),
                    Builders<Event>.Filter.Eq(e => e.Id, team.OrganizationId)),
                Builders<Event>.Filter.And(
                    Builders<Event>.Filter.Eq(e => e.Name, nameof(TeamAdded)),
                    Builders<Event>.Filter.Eq("Data.OrganizationAddedId", team.OrganizationId),
                    Builders<Event>.Filter.Eq("Data.Name", team.Name))));

        if (!context.Events.Any(x => x.Id == team.OrganizationId && x.Name == "OrganizationAdded"))
        {
            return Results.NotFound(new
            {
                error = "Organization not found",
                id = team.OrganizationId
            });
        }

        if (context.Events.Any(x => x.Name == "TeamAdded"))
        {
            return Results.Conflict(new
            {
                error = "Team with this name already added",
                name = team.Name
            });
        }

        await context.AppendAsync(new TeamAdded(team.Name, team.OrganizationId), team.Id);
        return Results.Ok();
    })
    .WithName("AddTeam");

app.MapPost("/projects/add", async ([FromBody] ProjectDto project, [FromServices] EventService es) =>
{
    if (string.IsNullOrEmpty(project.ReferenceLanguage))
    {
        return Results.BadRequest(new
        {
            error = "Reference language is required",
        });
    }

    var context = await es.GetContextAsync(
        Builders<Event>.Filter.Or(
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(TeamAdded)),
                Builders<Event>.Filter.Eq(e => e.Id, project.TeamId)),
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(ProjectAdded)),
                Builders<Event>.Filter.Eq("Data.TeamAddedId", project.TeamId),
                Builders<Event>.Filter.Eq("Data.Name", project.Name))));

    if (!context.Events.Any(x => x.Id == project.TeamId && x.Name == "TeamAdded"))
    {
        return Results.NotFound(new
        {
            error = "Team not found",
            id = project.TeamId
        });
    }

    if (context.Events.Any(x => x.Name == "ProjectAdded"))
    {
        return Results.Conflict(new
        {
            error = "Project with this name already added to this team",
            name = project.Name
        });
    }

    await context.AppendAsync(new ProjectAdded(project.Name, project.TeamId), project.Id);
    return Results.Ok();
});

app.MapPost("/keys/add", async ([FromBody] KeyDto key, [FromServices] EventService es) =>
{
    var context = await es.GetContextAsync(
        Builders<Event>.Filter.Or(
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(ProjectAdded)),
                Builders<Event>.Filter.Eq(e => e.Id, key.ProjectId)),
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(KeyAdded)),
                Builders<Event>.Filter.Eq("Data.ProjectAddedId", key.ProjectId))));

    if (!context.Events.Any(x => x.Id == key.ProjectId && x.Name == "ProjectAdded"))
    {
        return Results.NotFound(new
        {
            error = "Project not found",
            id = key.ProjectId
        });
    }

    const int maxKeysPerProject = 3;
    var keyAddedEvents = context.Events.Where(x => x.Name == "KeyAdded").ToList();
    if (keyAddedEvents.Count >= maxKeysPerProject)
    {
        return Results.Conflict(new
            {
                error = "Max. number of keys reached",
                max = maxKeysPerProject
            }
        );
    }

    var deserialized = keyAddedEvents.Select(x => x.Deserialize<KeyAdded>()).ToList();
    if (deserialized.Any(x => x.Data.Key == key.Key))
    {
        return Results.Conflict(new
        {
            error = "Key with this name already added to this project",
            key = key.Key
        });
    }

    await context.AppendAsync(new KeyAdded(key.Key, key.ProjectId), key.Id);
    return Results.Ok();
});

app.MapPost("/language/add", async ([FromBody] ProjectLanguageDto language, [FromServices] EventService es) =>
{
    var context = await es.GetContextAsync(
        Builders<Event>.Filter.Or(
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(ProjectAdded)),
                Builders<Event>.Filter.Eq(e => e.Id, language.ProjectId)),
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(LanguageAddedToProject)),
                Builders<Event>.Filter.Eq("Data.ProjectAddedId", language.ProjectId),
                Builders<Event>.Filter.Eq("Data.Language", language.Language))));

    if (!context.Events.Any(x => x.Id == language.ProjectId && x.Name == nameof(ProjectAdded)))
    {
        return Results.NotFound(new
        {
            error = "Project not found",
            id = language.ProjectId
        });
    }

    if (context.Events.Any(x => x.Name == nameof(LanguageAddedToProject)))
    {
        return Results.Conflict(new
        {
            error = "Language already added to this project",
            key = language.Language
        });
    }

    await context.AppendAsync(new LanguageAddedToProject(language.Language, language.ProjectId));
    return Results.Ok();
});

app.MapPost("/translate", async ([FromBody] TranslationDto translation, [FromServices] EventService es) =>
{
    // Please note: an alternative to fetching the project id in a first query would be to have the API client provide the project id in the DTO
    var keyAddedEvents = await es.GetEventsAsync(Builders<Event>.Filter.And(
        Builders<Event>.Filter.Eq(e => e.Name, nameof(KeyAdded)),
        Builders<Event>.Filter.Eq(e => e.Id, translation.KeyId))
    );
    var projectId = keyAddedEvents.FirstOrDefault()?.Deserialize<KeyAdded>().Data.ProjectAddedId;
    if (projectId == null)
    {
        return Results.NotFound(new
        {
            error = "Project not found for key",
            keyId = translation.KeyId
        });
    }

    var context = await es.GetContextAsync(
        Builders<Event>.Filter.Or(
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(KeyAdded)),
                Builders<Event>.Filter.Eq(e => e.Id, translation.KeyId)),
            Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(e => e.Name, nameof(LanguageAddedToProject)),
                Builders<Event>.Filter.Eq("Data.ProjectAddedId", projectId),
                Builders<Event>.Filter.Eq("Data.Language", translation.Language))));

    if (context.Events.All(x => x.Name != nameof(LanguageAddedToProject)))
    {
        return Results.Conflict(new
        {
            error = "Language not found in project",
            key = translation.Language
        });
    }

    await context.AppendAsync(new KeyTranslated(translation.KeyId, translation.Language, translation.Text));
    return Results.Ok();
});

app.MapGet("/translations/{organizationName}/{teamName}/{projectName}/{languageName}",
    async ([FromRoute] string organizationName,
            [FromRoute] string teamName,
            [FromRoute] string projectName,
            [FromRoute] string languageName,
            [FromServices] ConsumerService service) =>
        Results.Ok((await service.GetTranslations(organizationName, teamName,  projectName, languageName)).ToJson()));

app.Run();

public record OrganizationDto(Guid Id, string Name);

public record TeamDto(Guid Id, Guid OrganizationId, string Name);

public record ProjectDto(Guid Id, Guid TeamId, string Name, string ReferenceLanguage);

public record ProjectLanguageDto(Guid ProjectId, string Language);

public record KeyDto(Guid Id, Guid ProjectId, string Key, string? ReferenceTranslation);

public record TranslationDto(Guid KeyId, string Language, string Text);