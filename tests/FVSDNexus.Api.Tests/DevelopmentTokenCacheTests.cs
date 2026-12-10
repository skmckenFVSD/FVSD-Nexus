using System.Text;
using FVSDNexus.Api.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Distributed;

namespace FVSDNexus.Api.Tests;

public sealed class DevelopmentTokenCacheTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nexus-token-cache-tests", Guid.NewGuid().ToString("N"));
    private readonly TestClock _clock = new();
    private DevelopmentTokenCache Cache() => new(Path.Combine(_root, "cache"),
        DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(_root, "keys"))), _clock);

    [Fact]
    public async Task Encrypted_tokens_survive_a_new_cache_and_protection_provider()
    {
        var value = Encoding.UTF8.GetBytes("synthetic-test-token-not-a-real-credential");
        await Cache().SetAsync("user-one", value, new());
        Assert.Equal(value, await Cache().GetAsync("user-one"));
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_root, "cache")));
        Assert.DoesNotContain("user-one", Path.GetFileName(file));
        Assert.DoesNotContain(Encoding.UTF8.GetString(value), Encoding.UTF8.GetString(File.ReadAllBytes(file)));
    }

    [Fact]
    public void Absolute_expiration_remains_enforced_after_restart()
    {
        Cache().Set("user", [1, 2], new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2) });
        _clock.Advance(TimeSpan.FromMinutes(3));
        Assert.Null(Cache().Get("user"));
    }

    [Fact]
    public void Sliding_reads_refresh_expiration_but_never_extend_absolute_limit()
    {
        Cache().Set("user", [1], new() { SlidingExpiration = TimeSpan.FromMinutes(2), AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) });
        for (var i = 0; i < 4; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            Assert.NotNull(Cache().Get("user"));
        }
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(Cache().Get("user"));
    }

    [Fact]
    public void Sliding_expiration_and_explicit_removal_are_honoured()
    {
        Cache().Set("first", [1], new() { SlidingExpiration = TimeSpan.FromMinutes(1) });
        Cache().Set("second", [2], new());
        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Null(Cache().Get("first"));
        Assert.Equal(new byte[] { 2 }, Cache().Get("second"));
        Cache().Remove("second");
        Assert.Null(Cache().Get("second"));
    }

    [Fact]
    public void Swapped_or_corrupt_ciphertext_is_a_cache_miss()
    {
        var cache = Cache();
        cache.Set("first", [1], new());
        var first = Assert.Single(Directory.GetFiles(Path.Combine(_root, "cache")));
        cache.Set("second", [2], new());
        var second = Directory.GetFiles(Path.Combine(_root, "cache")).Single(path => path != first);
        File.Copy(first, second, overwrite: true);
        Assert.Null(cache.Get("second"));
        Assert.Equal(new byte[] { 1 }, cache.Get("first"));
        File.WriteAllBytes(first, [0, 1, 2]);
        Assert.Null(cache.Get("first"));
    }

    [Fact]
    public async Task Cancelled_requests_do_not_write_tokens()
    {
        var cache = Cache();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cache.SetAsync("user", [1], new(), cancelled.Token));
        Assert.Null(cache.Get("user"));
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
