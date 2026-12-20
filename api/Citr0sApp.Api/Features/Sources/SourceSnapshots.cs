using System.Collections.Concurrent;
using System.Text.Json;
using Citr0sApp.Api.Data;
using Citr0sApp.Api.Data.Records;
using Microsoft.EntityFrameworkCore;

namespace Citr0sApp.Api.Features.Sources;

/// <summary>
/// The last good reply from each outside source, written by the poller and read by the
/// controllers, so serving a page never calls out. Kept in memory and in the database, so a
/// restart serves the saved copy until the next poll.
/// </summary>
public sealed class SourceSnapshots
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = null };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ConcurrentDictionary<string, string> _memory = new();

    public SourceSnapshots(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task Save<T>(string key, T value, DateTime retrievedAt, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        _memory[key] = json;

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var record = await context.SourceSnapshots.FindAsync(new object[] { key }, cancellationToken).ConfigureAwait(false);
        if (record == null)
        {
            record = new SourceSnapshotRecord { Key = key };
            context.SourceSnapshots.Add(record);
        }

        record.Json = json;
        record.RetrievedAt = retrievedAt;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The saved reply, or null before the first good poll.</summary>
    public async Task<T?> Get<T>(string key, CancellationToken cancellationToken) where T : class
    {
        if (!_memory.TryGetValue(key, out var json))
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            json = await context.SourceSnapshots.AsNoTracking()
                .Where(record => record.Key == key)
                .Select(record => record.Json)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (json == null)
                return null;
            _memory.TryAdd(key, json);
        }

        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }
}
