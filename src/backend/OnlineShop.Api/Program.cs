using OnlineShop.Api.Platform;
using OnlineShop.BuildingBlocks.Infrastructure.Messaging;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var modules = ModuleCatalog.All;

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddPostgreSql();
builder.Services.AddPlatformSecurity();
builder.Services.AddModules(builder.Configuration, modules);
builder.Services.AddMessaging(modules);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UsePlatformSecurity();

app.MapPlatformHealthChecks();
app.MapModuleEndpoints();

await app.RunAsync();

/// <summary>Entry point; public so API tests can host it with WebApplicationFactory.</summary>
public partial class Program;
