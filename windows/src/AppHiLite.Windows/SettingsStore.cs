using System.IO;
using System.Text.Json;

namespace AppHiLite.Windows;

internal sealed class SettingsStore
{
    private readonly string path;

    public bool Enabled { get; set; } = true;
    public HighlightColor Color { get; set; } = HighlightColor.Red;

    public SettingsStore()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppHiLite");
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "settings.json");
        Load();
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(new Persist { Enabled = Enabled, Color = Color.ToString() });
        File.WriteAllText(path, json);
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(path)) return;
            var stored = JsonSerializer.Deserialize<Persist>(File.ReadAllText(path));
            if (stored == null) return;
            Enabled = stored.Enabled;
            if (Enum.TryParse<HighlightColor>(stored.Color, true, out var color))
                Color = color;
        }
        catch (IOException)
        {
        }
        catch (JsonException)
        {
        }
    }

    private sealed class Persist
    {
        public bool Enabled { get; set; } = true;
        public string Color { get; set; } = "Red";
    }
}
