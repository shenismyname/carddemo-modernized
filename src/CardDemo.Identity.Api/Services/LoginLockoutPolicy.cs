using CardDemo.Identity.Api.Entities;

namespace CardDemo.Identity.Api.Services;

public enum LoginLockoutOutcome
{
    None,
    TemporaryBackoff,
    PermanentLock
}

public static class LoginLockoutPolicy
{
    public const int MaxAttemptsBeforeBackoff = 3;

    public static readonly TimeSpan[] BackoffDurations =
    [
        TimeSpan.FromHours(1),
        TimeSpan.FromHours(3),
        TimeSpan.FromHours(6)
    ];

    public static LoginLockoutOutcome RecordFailedAttempt(
        User user,
        DateTimeOffset now,
        bool allowPermanentLock = true)
    {
        user.FailedLoginAttempts++;

        if (user.LockoutStage == 0 && user.FailedLoginAttempts <= MaxAttemptsBeforeBackoff)
        {
            return LoginLockoutOutcome.None;
        }

        if (user.LockoutStage < BackoffDurations.Length)
        {
            user.LockoutStage++;
            user.LockoutUntil = now.Add(BackoffDurations[user.LockoutStage - 1]);
            return LoginLockoutOutcome.TemporaryBackoff;
        }

        if (!allowPermanentLock)
        {
            user.LockoutUntil = now.Add(BackoffDurations[^1]);
            return LoginLockoutOutcome.TemporaryBackoff;
        }

        user.LockoutStage++;
        user.IsLocked = true;
        user.LockoutUntil = null;
        return LoginLockoutOutcome.PermanentLock;
    }

    public static void Reset(User user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutStage = 0;
        user.LockoutUntil = null;
        user.IsLocked = false;
    }
}
