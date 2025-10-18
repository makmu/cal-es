using EventStore;
using Microsoft.AspNetCore.Http.HttpResults;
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

app.MapGet("/events/query", async (EventService es) =>
    {
        var context = await es.GetContextAsync(Builders<Event>.Filter.Empty);
        return Results.Ok(context.Events);
    })
    .WithName("GetEvents");

app.MapPost("/organizations/add", async (OrganizationDto orga, EventService es) =>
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

app.MapPost("/teams/add", async (TeamDto team, EventService es) =>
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
        if(context.Events.Any(x => x.Name == "TeamAdded"))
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
app.Run();

public record OrganizationDto(Guid Id, string Name);

public record OrganizationAdded(string Name);

public record TeamDto(Guid Id, Guid OrganizationId, string Name);

public record TeamAdded(string Name, Guid OrganizationAddedId);