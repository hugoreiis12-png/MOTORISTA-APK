using MotoristaService.Api.Auth;
using MotoristaService.Api.Sync;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.InMemory;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMotoristaAuth(builder.Configuration);
builder.Services.AddSingleton<IOfflinePackageRepository, InMemoryOfflinePackageRepository>();
builder.Services.AddSingleton<ISyncEventLedger, InMemorySyncEventLedger>();
builder.Services.AddSingleton<IBubbleGateway, InMemoryBubbleGateway>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SyncService>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapSyncEndpoints();

app.Run();

public partial class Program
{
}