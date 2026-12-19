using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Services;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

public class ConcurrencyTests
{
    private static readonly TimeSpan _cooldown = TimeSpan.FromSeconds(3);

    [Fact]
    public void History_keeps_the_last_five_in_order_and_moves_repeats_to_the_end()
    {
        var history = new SuggestionHistory();
        var user = Guid.NewGuid();
        var ids = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();

        history.Remember(user, ids);
        Assert.Equal(ids[2..], history.GetRecent(user));

        history.Remember(user, [ids[2]]);
        Assert.Equal([ids[3], ids[4], ids[5], ids[6], ids[2]], history.GetRecent(user));
    }

    [Fact]
    public void History_is_separate_for_each_user()
    {
        var history = new SuggestionHistory();
        history.Remember(Guid.NewGuid(), [Guid.NewGuid()]);

        Assert.Empty(history.GetRecent(Guid.NewGuid()));
    }

    [Fact]
    public void History_survives_concurrent_writes()
    {
        var history = new SuggestionHistory();
        var users = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();

        Parallel.For(0, 20_000, i =>
        {
            var user = users[i % users.Length];
            history.Remember(user, [Guid.NewGuid()]);
            Assert.InRange(history.GetRecent(user).Count, 1, SuggestionHistory.Capacity);
        });

        Assert.All(users, user => Assert.Equal(SuggestionHistory.Capacity, history.GetRecent(user).Distinct().Count()));
    }

    [Fact]
    public void Concurrent_writes_are_not_lost()
    {
        var user = Guid.NewGuid();
        for (var round = 0; round < 500; round++)
        {
            var history = new SuggestionHistory();
            var ids = Enumerable.Range(0, SuggestionHistory.Capacity).Select(_ => Guid.NewGuid()).ToArray();

            Parallel.ForEach(ids, id => history.Remember(user, [id]));

            Assert.Equal(ids.Order(), history.GetRecent(user).Order());
        }
    }

    [Fact]
    public void Cooldown_blocks_until_it_expires_and_only_for_the_same_key()
    {
        var clock = new FakeTimeProvider();
        var tracker = new CooldownTracker(clock);

        Assert.True(tracker.TryEnter("tv", _cooldown));
        Assert.True(tracker.TryEnter("tablet", _cooldown));

        clock.Advance(_cooldown - TimeSpan.FromMilliseconds(1));
        Assert.False(tracker.TryEnter("tv", _cooldown));

        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(tracker.TryEnter("tv", _cooldown));
    }

    [Fact]
    public void Cooldown_lets_a_single_concurrent_caller_through_even_after_expiry()
    {
        var clock = new FakeTimeProvider();
        var tracker = new CooldownTracker(clock);

        for (var round = 0; round < 200; round++)
        {
            var entered = 0;
            Parallel.For(0, 16, _ =>
            {
                if (tracker.TryEnter("tv", _cooldown))
                {
                    Interlocked.Increment(ref entered);
                }
            });

            Assert.Equal(1, entered);
            clock.Advance(_cooldown);
        }
    }

    [Fact]
    public void Throttle_limits_each_user_separately()
    {
        using var throttle = new RequestThrottle();
        var user = Guid.NewGuid();

        Assert.All(Enumerable.Range(0, RequestThrottle.PermitsPerMinute), _ => Assert.True(throttle.TryAcquire(user)));
        Assert.False(throttle.TryAcquire(user));
        Assert.True(throttle.TryAcquire(Guid.NewGuid()));
    }
}
