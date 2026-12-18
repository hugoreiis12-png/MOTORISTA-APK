using MotoristaService.Api.Auth;
using MotoristaService.Api.Composition;
using Serilog;
using MotoristaService.Api.Files;
using MotoristaService.Api.Gps;
using MotoristaService.Api.Pull;
using MotoristaService.Api.Statement;
using MotoristaService.Api.Sync;
using MotoristaService.Api.Web;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Files;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Web;

var builder = WebApplication.CreateBuilder(args);

// Log do fluxo: a configuração (níveis e destino) fica em appsettings, seção "Serilog".
builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMotoristaAuth(builder.Configuration);
builder.Services.AddMotoristaAdapters(builder.Configuration);
builder.Services.AddLoginRateLimit();
builder.Services.AddSingleton<SyncService>();
builder.Services.AddSingleton<WebEventService>();
builder.Services.AddSingleton<PullService>();
builder.Services.AddSingleton<GpsService>();
builder.Services.AddSingleton<LoginService>();
builder.Services.AddSingleton<FileService>();

var app = builder.Build();

// Uma linha por requisição (método, caminho, status, tempo). Sem corpo, cabeçalhos nem IP.
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapLoginEndpoints();
app.MapPullEndpoints();
app.MapSyncEndpoints();
app.MapWebEventEndpoints();
app.MapGpsEndpoints();
app.MapFileEndpoints();
app.MapStatementEndpoints();

app.Run();

public partial class Program
{
}
