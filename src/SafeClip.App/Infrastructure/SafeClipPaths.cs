namespace SafeClip.Infrastructure;

public static class SafeClipPaths
{
    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SafeClip");

    public static string DatabasePath => Path.Combine(AppDataDirectory, "safeclip.db");

    public static void EnsureCreated() => Directory.CreateDirectory(AppDataDirectory);
}
