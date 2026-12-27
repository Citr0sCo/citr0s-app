using Citr0sApp.Api.Features.Images;
using Citr0sApp.Api.Core.Events;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Features.Activity;
using Citr0sApp.Api.Features.Sources;
using Citr0sApp.Api.Features.SteamApi;
using Citr0sApp.Api.Features.UptimeKuma;
using Citr0sApp.Api.Features.YearReview;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DatabaseContext>();

builder.Services.AddControllers()
    .AddJsonOptions(opts => opts.JsonSerializerOptions.PropertyNamingPolicy = null);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UptimeKumaService>();
builder.Services.AddSingleton<SteamApiService>();
builder.Services.AddSingleton<SourceSnapshots>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ActivityFeedCache>();
builder.Services.AddSingleton<IActivityProvider, SteamActivityProvider>();
builder.Services.AddSingleton<IActivityProvider, XboxActivityProvider>();
builder.Services.AddHttpClient(PsnAuthClient.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
builder.Services.AddSingleton<PsnAuthClient>();
builder.Services.AddSingleton<IActivityProvider, PsnActivityProvider>();
builder.Services.AddSingleton<NintendoAuthClient>();
builder.Services.AddSingleton<IActivityProvider, NintendoActivityProvider>();
builder.Services.AddSingleton<GenreLookup>();
builder.Services.AddSingleton<CommunityPlaytimeLookup>();
builder.Services.AddSingleton<IgdbClient>();
builder.Services.AddSingleton<IgdbLookup>();
builder.Services.AddSingleton(services => YearReviewSettings.FromEnvironment(services.GetRequiredService<ILoggerFactory>().CreateLogger<YearReviewSettings>()));
builder.Services.AddScoped<YearReviews>();
builder.Services.AddScoped<RecentGames>();
builder.Services.AddHttpClient(GameImageController.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<ActivityPoller>();
builder.Services.AddHostedService<SourcePoller>();

var app = builder.Build();

Console.WriteLine("Applying migrations...");
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<DatabaseContext>();    
    context.Database.Migrate();
}
Console.WriteLine("Done");

Console.WriteLine("Registering EventBus...");
Console.WriteLine("Done");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Lifetime.ApplicationStarted.Register(EventBus.OnStarted);
app.Lifetime.ApplicationStopping.Register(EventBus.OnStopping);
app.Lifetime.ApplicationStopped.Register(EventBus.OnStopped);

//app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
//app.MapStaticAssets();
app.UseAuthorization();
app.MapControllers();
app.UseWebSockets();

app.UseCors(setup => setup
    .SetIsOriginAllowed(_ => true)
    .AllowCredentials()
    .AllowAnyMethod()
    .AllowAnyHeader());

app.Run();