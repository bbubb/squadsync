using Serilog;
using SquadSync.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SquadSync.Infrastructure;
using SquadSync.Infrastructure.Persistence;
using SquadSync.Application.People;
using SquadSync.Application.Teams;
using SquadSync.Application.Memberships;
using SquadSync.Application.Rosters;
using SquadSync.Application.PlayerProfiles;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
var connectionString = builder.Configuration.GetConnectionString("SquadSync");
builder.Services.AddSquadSyncPersistence(connectionString);
builder.Services.AddHealthChecks()
    .AddCheck("postgres", new PostgresHealthCheck(connectionString));

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options => options.AddPolicy(DevelopmentCors.PolicyName, policy => policy
        .WithOrigins("http://127.0.0.1:3000")
        .WithMethods("GET", "POST")
        .WithHeaders("Accept", "Content-Type")));
    builder.Services.AddScoped<UpdatePlayerProfile>();
    builder.Services.AddScoped<CreatePlayerProfile>();
    builder.Services.AddScoped<GetPlayerProfile>();
    builder.Services.AddScoped<CreatePerson>();
    builder.Services.AddScoped<GetPerson>();
    builder.Services.AddScoped<GetPersonCandidates>();
    builder.Services.AddScoped<CreateTeam>();
    builder.Services.AddScoped<GetTeam>();
    builder.Services.AddScoped<GetTeams>();
    builder.Services.AddScoped<CreateMembership>();
    builder.Services.AddScoped<GetMembership>();
    builder.Services.AddScoped<GetTeamMemberships>();
    builder.Services.AddScoped<AddPlayer>();
    builder.Services.AddScoped<AddPlayerToRoster>();
    builder.Services.AddScoped<CreateRosterEntry>();
    builder.Services.AddScoped<GetRosterEntry>();
    builder.Services.AddScoped<GetTeamRoster>();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SchemaFilter<SquadSync.Api.Rosters.AddPlayerRequestSchemaFilter>();
        options.SchemaFilter<SquadSync.Api.Memberships.CreateMembershipRequestSchemaFilter>();
    });
}

var app = builder.Build();

if (app.Configuration.GetValue<bool>("seed-demo"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Demo seeding is allowed only in the Development environment.");
    }

    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DevelopmentDemoSeeder>().SeedAsync();
    app.Logger.LogInformation("Development demo seed completed. SquadSync Demo FC is ready for inspection.");
    await app.DisposeAsync();
    return;
}

app.UseSerilogRequestLogging();
// Use safe standard errors in Development too; never return the developer exception page.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseRouting();
    // No default policy: only explicitly attributed management controllers receive CORS headers.
    app.UseCors();
    app.UseSwagger();
    app.UseSwaggerUI();
    // All MVC controllers are management endpoints until an authenticated boundary is approved.
    app.MapControllers();
}

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready");

app.Run();

public partial class Program
{
}
