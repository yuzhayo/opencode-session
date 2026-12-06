namespace opencodesessionlauncher;

internal static class SnapshotMutex
{
    public const string Name = @"Local\opencode-session-launcher-snapshot";

    public static bool TryAcquire(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }
}
