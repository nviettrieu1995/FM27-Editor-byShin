using System.Collections.Concurrent;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop.Theme;

public enum CrestPattern
{
    VerticalStripes,
    DiagonalSash,
    Chevron,
    CenterStripe,
    Quarters,
    Halves,
}

public sealed record ClubKitPalette(Color Primary, Color Secondary, Color Trim, CrestPattern Pattern);

/// <summary>
/// Clean-room local media resolver for optional user-supplied FM27/FM26/FM24 facepacks and logopacks,
/// plus deterministic club color palettes for illustrated fallback portraits and crests.
/// </summary>
public static class MediaAssetResolver
{
    static readonly ConcurrentDictionary<int, Bitmap?> FaceCache = new();
    static readonly ConcurrentDictionary<int, Bitmap?> LogoCache = new();
    static string? _customDirectory;

    static readonly ClubKitPalette[] FallbackPalettes =
    [
        new(Color.Parse("#DC2626"), Color.Parse("#0F172A"), Color.Parse("#F59E0B"), CrestPattern.VerticalStripes),
        new(Color.Parse("#1D4ED8"), Color.Parse("#F8FAFC"), Color.Parse("#38BDF8"), CrestPattern.DiagonalSash),
        new(Color.Parse("#059669"), Color.Parse("#ECFDF5"), Color.Parse("#FBBF24"), CrestPattern.CenterStripe),
        new(Color.Parse("#7C3AED"), Color.Parse("#F8FAFC"), Color.Parse("#C4B5FD"), CrestPattern.Chevron),
        new(Color.Parse("#0284C7"), Color.Parse("#0F172A"), Color.Parse("#F8FAFC"), CrestPattern.Halves),
        new(Color.Parse("#B91C1C"), Color.Parse("#FACC15"), Color.Parse("#F8FAFC"), CrestPattern.Quarters),
    ];

    public static string? CustomDirectory => _customDirectory;

    public static void SetCustomDirectory(string? directory)
    {
        string? normalized = string.IsNullOrWhiteSpace(directory) ? null : directory.Trim();
        if (string.Equals(_customDirectory, normalized, StringComparison.OrdinalIgnoreCase))
            return;
        _customDirectory = normalized;
        ClearCache();
    }

    public static void ClearCache()
    {
        FaceCache.Clear();
        LogoCache.Clear();
    }

    public static IReadOnlyList<string> SearchRoots()
    {
        var roots = new List<string>();
        if (!string.IsNullOrWhiteSpace(_customDirectory) && Directory.Exists(_customDirectory))
            roots.Add(_customDirectory);

        string localGraphics = OriginPaths.Directory("graphics");
        if (Directory.Exists(localGraphics))
            roots.Add(localGraphics);

        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrWhiteSpace(docs))
        {
            foreach (string fmVer in new[] { "Football Manager 2027", "Football Manager 2026", "Football Manager 2024" })
            {
                string candidate = Path.Combine(docs, "Sports Interactive", fmVer, "graphics");
                if (Directory.Exists(candidate))
                    roots.Add(candidate);
            }
        }
        return roots;
    }

    public static Bitmap? TryLoadFace(int playerId)
    {
        if (playerId <= 0) return null;
        return FaceCache.GetOrAdd(playerId, id =>
        {
            string s = id.ToString();
            foreach (string root in SearchRoots())
            {
                foreach (string rel in new[]
                {
                    Path.Combine("faces", $"{s}.png"),
                    Path.Combine("faces", $"{s}.jpg"),
                    Path.Combine("faces", $"{s}.jpeg"),
                    Path.Combine("pictures", "players", $"{s}.png"),
                    Path.Combine("pictures", "players", "normal", $"{s}.png"),
                    $"{s}.png",
                })
                {
                    string full = Path.Combine(root, rel);
                    if (TryOpenBitmap(full) is { } bmp) return bmp;
                }
            }
            return null;
        });
    }

    public static Bitmap? TryLoadClubLogo(int clubId)
    {
        if (clubId <= 0) return null;
        return LogoCache.GetOrAdd(clubId, id =>
        {
            string s = id.ToString();
            foreach (string root in SearchRoots())
            {
                foreach (string rel in new[]
                {
                    Path.Combine("logos", $"{s}.png"),
                    Path.Combine("logos", "normal", $"{s}.png"),
                    Path.Combine("logos", "clubs", "normal", $"{s}.png"),
                    Path.Combine("logos", "clubs", $"{s}.png"),
                    Path.Combine("pictures", "logos", $"{s}.png"),
                    $"{s}.png",
                })
                {
                    string full = Path.Combine(root, rel);
                    if (TryOpenBitmap(full) is { } bmp) return bmp;
                }
            }
            return null;
        });
    }

    static Bitmap? TryOpenBitmap(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var fs = File.OpenRead(path);
            return new Bitmap(fs);
        }
        catch
        {
            return null;
        }
    }

    public static ClubKitPalette GetClubPalette(string? clubName)
    {
        string n = clubName ?? "";
        if (n.Contains("Milan", StringComparison.OrdinalIgnoreCase) && !n.Contains("Inter", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#DC2626"), Color.Parse("#111827"), Color.Parse("#F8FAFC"), CrestPattern.VerticalStripes);
        if (n.Contains("Inter", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#1D4ED8"), Color.Parse("#0F172A"), Color.Parse("#F59E0B"), CrestPattern.VerticalStripes);
        if (n.Contains("Real Madrid", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#F8FAFC"), Color.Parse("#D97706"), Color.Parse("#6366F1"), CrestPattern.DiagonalSash);
        if (n.Contains("Barcelona", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#1D4ED8"), Color.Parse("#991B1B"), Color.Parse("#FACC15"), CrestPattern.VerticalStripes);
        if (n.Contains("Arsenal", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#DC2626"), Color.Parse("#F8FAFC"), Color.Parse("#F59E0B"), CrestPattern.Chevron);
        if (n.Contains("Man City", StringComparison.OrdinalIgnoreCase) || n.Contains("Manchester City", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#38BDF8"), Color.Parse("#1E3A8A"), Color.Parse("#F8FAFC"), CrestPattern.DiagonalSash);
        if (n.Contains("Man Utd", StringComparison.OrdinalIgnoreCase) || n.Contains("Manchester United", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#B91C1C"), Color.Parse("#111827"), Color.Parse("#F59E0B"), CrestPattern.CenterStripe);
        if (n.Contains("Liverpool", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#B91C1C"), Color.Parse("#14B8A6"), Color.Parse("#F8FAFC"), CrestPattern.Chevron);
        if (n.Contains("Juventus", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#F8FAFC"), Color.Parse("#0F172A"), Color.Parse("#F59E0B"), CrestPattern.VerticalStripes);
        if (n.Contains("Napoli", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#0EA5E9"), Color.Parse("#F8FAFC"), Color.Parse("#1E3A8A"), CrestPattern.CenterStripe);
        if (n.Contains("Bayern", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#DC2626"), Color.Parse("#F8FAFC"), Color.Parse("#1D4ED8"), CrestPattern.Quarters);
        if (n.Contains("PSG", StringComparison.OrdinalIgnoreCase) || n.Contains("Paris", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#1E3A8A"), Color.Parse("#DC2626"), Color.Parse("#F8FAFC"), CrestPattern.CenterStripe);
        if (n.Contains("Dortmund", StringComparison.OrdinalIgnoreCase) || n.Contains("BVB", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#FACC15"), Color.Parse("#111827"), Color.Parse("#F8FAFC"), CrestPattern.Halves);
        if (n.Contains("Chelsea", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#1D4ED8"), Color.Parse("#F8FAFC"), Color.Parse("#F59E0B"), CrestPattern.Chevron);
        if (n.Contains("Atl", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#DC2626"), Color.Parse("#F8FAFC"), Color.Parse("#1E3A8A"), CrestPattern.VerticalStripes);
        if (n.Contains("Tottenham", StringComparison.OrdinalIgnoreCase) || n.Contains("Spurs", StringComparison.OrdinalIgnoreCase))
            return new(Color.Parse("#F8FAFC"), Color.Parse("#1E293B"), Color.Parse("#38BDF8"), CrestPattern.CenterStripe);

        int hash = 17;
        foreach (char ch in n)
            hash = unchecked(hash * 31 + ch);
        return FallbackPalettes[Math.Abs(hash) % FallbackPalettes.Length];
    }
}
