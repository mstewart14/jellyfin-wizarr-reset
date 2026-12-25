using Jellyfin.Plugin.WizarrReset.Reset;
using Microsoft.Extensions.Time.Testing;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class ResetThrottleTests
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(15);
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void One_user_gets_one_email_per_cooldown()
    {
        var throttle = new ResetThrottle(_time);
        var bob = Guid.NewGuid();

        Assert.True(throttle.TryAcquire(bob, Cooldown, 20).IsAllowed);
        Assert.False(throttle.TryAcquire(bob, Cooldown, 20).IsAllowed);
        _time.Advance(Cooldown);
        Assert.True(throttle.TryAcquire(bob, Cooldown, 20).IsAllowed);
    }

    [Fact]
    public void A_refusal_names_the_cooldown_and_does_not_restart_it()
    {
        var throttle = new ResetThrottle(_time);
        var bob = Guid.NewGuid();
        throttle.TryAcquire(bob, Cooldown, 20);

        _time.Advance(TimeSpan.FromMinutes(11));
        var refused = throttle.TryAcquire(bob, Cooldown, 20);

        Assert.Equal(ThrottleLimit.UserCooldown, refused.Limit);
        Assert.Equal(TimeSpan.FromMinutes(4), refused.RetryAfter);
        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.True(throttle.TryAcquire(bob, Cooldown, 20).IsAllowed);
    }

    [Fact]
    public void A_shorter_cooldown_applies_at_once()
    {
        var throttle = new ResetThrottle(_time);
        var bob = Guid.NewGuid();
        throttle.TryAcquire(bob, Cooldown, 20);

        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.True(throttle.TryAcquire(bob, TimeSpan.FromMinutes(1), 20).IsAllowed);
    }

    [Fact]
    public void The_hourly_cap_covers_all_users_and_rolls()
    {
        var throttle = new ResetThrottle(_time);

        Assert.True(throttle.TryAcquire(Guid.NewGuid(), Cooldown, 2).IsAllowed);
        _time.Advance(TimeSpan.FromMinutes(10));
        Assert.True(throttle.TryAcquire(Guid.NewGuid(), Cooldown, 2).IsAllowed);
        var refused = throttle.TryAcquire(Guid.NewGuid(), Cooldown, 2);
        Assert.Equal(ThrottleLimit.HourlyCap, refused.Limit);
        Assert.Equal(TimeSpan.FromMinutes(50), refused.RetryAfter);
        _time.Advance(TimeSpan.FromMinutes(50));
        Assert.True(throttle.TryAcquire(Guid.NewGuid(), Cooldown, 2).IsAllowed);
    }
}
