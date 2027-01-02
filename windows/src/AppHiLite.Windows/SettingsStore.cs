using System.Diagnostics;
using System.IO;

namespace AppHiLite.Windows;

internal static class Clock
{
    private static readonly long Origin = Stopwatch.GetTimestamp();
    public static double Now => Stopwatch.GetElapsedTime(Origin).TotalSeconds;
}

internal static class SettingsStore
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppHiLite");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    public static bool Exists => File.Exists(FilePath);

    public static Settings Load()
    {
        try { return Settings.FromJson(File.Exists(FilePath) ? File.ReadAllText(FilePath) : null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("Load settings", e);
            return new Settings();
        }
    }

    public static void Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, settings.ToJson());
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error("Save settings", e); }
    }
}

/// <summary>Small local error log. Nothing is written while things work.</summary>
internal static class Log
{
    private static readonly object Gate = new();
    private static string? last;
    public static string FilePath => Path.Combine(SettingsStore.Folder, "errors.log");

    public static void Error(string context, Exception error)
    {
        var key = context + error.GetType().Name + error.Message;
        lock (Gate)
        {
            if (key == last) return;
            last = key;
            try
            {
                Directory.CreateDirectory(SettingsStore.Folder);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > 256 * 1024) file.Delete();
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {context}: {error}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
