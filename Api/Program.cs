using EventStore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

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

app.MapGet("/events/query", async (EventService es) => Results.Ok(await es.ReadAsync()))
    .WithName("GetEvents");

app.MapPost("/events/add", async (Event @event, EventService es) =>
    {
        await es.WriteAsync(@event);
        return Results.Ok();
    })
    .WithName("AddEvent")
    .WithOpenApi();

app.Run();