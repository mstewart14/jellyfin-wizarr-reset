namespace Jellyfin.Plugin.WizarrReset.Reset;

/// <summary>Which limit, if any, stopped a request.</summary>
internal enum ThrottleLimit
{
    None,
    UserCooldown,
    HourlyCap,
}

/// <summary>The throttle's answer: allowed, or which limit applies and how long until it lifts.</summary>
internal readonly record struct ThrottleDecision(ThrottleLimit Limit, TimeSpan RetryAfter)
{
    public static readonly ThrottleDecision Allowed = new(ThrottleLimit.None, TimeSpan.Zero);

    public bool IsAllowed => Limit == ThrottleLimit.None;
}

/// <summary>
/// Stops "Forgot password" from being used to flood someone's inbox or the SMTP account:
/// one e-mail per user per cooldown, and a cap per rolling hour across everyone.
/// A refused request does not restart any clock.
/// </summary>
internal sealed class ResetThrottle(TimeProvider time)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, DateTimeOffset> _lastByUser = [];
    private readonly Queue<DateTimeOffset> _recent = new();

    /// <summary>Takes a slot for this user, or says which limit is reached and when it lifts.</summary>
    public ThrottleDecision TryAcquire(Guid userId, TimeSpan userCooldown, int maxPerHour)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            while (_recent.Count > 0 && now - _recent.Peek() >= Window)
            {
                _recent.Dequeue();
            }

            // Forget users whose cooldown is over, so the map stays as small as the active set.
            foreach (var expired in _lastByUser.Where(kv => now - kv.Value >= userCooldown).Select(kv => kv.Key).ToList())
            {
                _lastByUser.Remove(expired);
            }

            if (_lastByUser.TryGetValue(userId, out var last))
            {
                return new ThrottleDecision(ThrottleLimit.UserCooldown, last + userCooldown - now);
            }

            if (_recent.Count >= maxPerHour)
            {
                return new ThrottleDecision(ThrottleLimit.HourlyCap, _recent.Peek() + Window - now);
            }

            _lastByUser[userId] = now;
            _recent.Enqueue(now);
            return ThrottleDecision.Allowed;
        }
    }
}
