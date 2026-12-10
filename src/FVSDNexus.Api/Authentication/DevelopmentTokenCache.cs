using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Distributed;

namespace FVSDNexus.Api.Authentication;

// Single-process development store only. Production needs a governed shared cache.
// Data Protection encrypts values outside the checkout; filenames contain only hashes.
internal sealed class DevelopmentTokenCache(string directory, IDataProtectionProvider protection, TimeProvider clock) : IDistributedCache
{
    private readonly object _gate = new();
    private readonly IDataProtector _protector = protection.CreateProtector("FVSDNexus.DevelopmentTokenCache.v1");
    private sealed record Entry(byte[] Value, DateTimeOffset AbsoluteExpiry, TimeSpan? Sliding, DateTimeOffset LastAccess);

    public byte[]? Get(string key)
    {
        lock (_gate)
        {
            var entry = Read(key);
            if (entry is null) return null;
            if (entry.Sliding.HasValue) Write(key, entry with { LastAccess = clock.GetUtcNow() });
            return entry.Value;
        }
    }

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(options);
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var expiry = options.AbsoluteExpiration ?? now.AddDays(7);
            if (options.AbsoluteExpirationRelativeToNow is { } relative)
                expiry = new[] { expiry, now + relative }.Min();
            if (expiry <= now) throw new ArgumentOutOfRangeException(nameof(options));
            Write(key, new(value, expiry, options.SlidingExpiration, now));
        }
    }

    public void Refresh(string key)
    {
        lock (_gate)
        {
            var entry = Read(key);
            if (entry?.Sliding is not null) Write(key, entry with { LastAccess = clock.GetUtcNow() });
        }
    }

    public void Remove(string key) { lock (_gate) File.Delete(PathFor(key)); }

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); return Task.FromResult(Get(key)); }
    public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); Set(key, value, options); return Task.CompletedTask; }
    public Task RefreshAsync(string key, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); Refresh(key); return Task.CompletedTask; }
    public Task RemoveAsync(string key, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); Remove(key); return Task.CompletedTask; }

    private Entry? Read(string key)
    {
        var path = PathFor(key);
        if (!File.Exists(path)) return null;
        Entry? entry;
        try
        {
            entry = JsonSerializer.Deserialize<Entry>(_protector.CreateProtector(key).Unprotect(File.ReadAllBytes(path)));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            // A damaged or undecryptable entry is a cache miss, never usable identity data.
            File.Delete(path);
            return null;
        }
        var now = clock.GetUtcNow();
        if (entry is null || entry.AbsoluteExpiry <= now || (entry.Sliding is { } sliding && entry.LastAccess + sliding <= now))
        { File.Delete(path); return null; }
        return entry;
    }

    private void Write(string key, Entry entry)
    {
        Directory.CreateDirectory(directory);
        var path = PathFor(key);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, _protector.CreateProtector(key).Protect(JsonSerializer.SerializeToUtf8Bytes(entry)));
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private string PathFor(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".protected");
    }
}
