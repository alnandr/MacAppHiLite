using System.Text.Json;

namespace AppHiLite;

public sealed record Settings
{
    public bool Enabled { get; init; } = true;
    public HighlightColor Color { get; init; } = HighlightColor.Red;
    /// <summary>Hold the glow steady even when Windows animations are on.</summary>
    public bool SteadyGlow { get; init; }

    public bool ReduceMotion(bool systemAnimationsEnabled) => SteadyGlow || !systemAnimationsEnabled;

    public string ToJson() => JsonSerializer.Serialize(
        new Stored { Enabled = Enabled, Color = Color.ToString(), SteadyGlow = SteadyGlow },
        new JsonSerializerOptions { WriteIndented = true });

    public static Settings FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Settings();
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(json);
            if (stored == null) return new Settings();
            var color = Enum.TryParse<HighlightColor>(stored.Color, true, out var parsed) && Enum.IsDefined(parsed)
                ? parsed : HighlightColor.Red;
            return new Settings { Enabled = stored.Enabled, Color = color, SteadyGlow = stored.SteadyGlow };
        }
        catch (JsonException)
        {
            return new Settings();
        }
    }

    private sealed class Stored
    {
        public bool Enabled { get; set; } = true;
        public string? Color { get; set; }
        public bool SteadyGlow { get; set; }
    }
}
