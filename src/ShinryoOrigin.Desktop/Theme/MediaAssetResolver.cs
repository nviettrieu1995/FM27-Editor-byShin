using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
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
/// Clean-room local media resolver for optional user-supplied FM27/FM26/FM24 facepacks and logopacks
/// (including Football Manager 27, OneDrive\Documents\Sports Interactive, junction deduplication, and
/// zero-stat streaming FM config.xml portrait/logo indexing), plus deterministic club kit fallbacks.
/// </summary>
public static class MediaAssetResolver
{
    static readonly ConcurrentDictionary<int, Bitmap?> FaceCache = new();
    static readonly ConcurrentDictionary<int, Bitmap?> LogoCache = new();
    static readonly ConcurrentDictionary<int, string> IndexedFaces = new();
    static readonly ConcurrentDictionary<int, (string Path, int Priority)> IndexedLogos = new();
    static readonly ConcurrentDictionary<int, string> IndexedCompLogos = new();
    static readonly object IndexLock = new();

    static readonly string[] FmFolderNames =
    [
        "Football Manager 27",
        "Football Manager 2027",
        "Football Manager 26",
        "Football Manager 2026",
        "Football Manager 24",
        "Football Manager 2024",
    ];

    static readonly ClubKitPalette[] FallbackPalettes =
    [
        new(Color.Parse("#DC2626"), Color.Parse("#0F172A"), Color.Parse("#F59E0B"), CrestPattern.VerticalStripes),
        new(Color.Parse("#1D4ED8"), Color.Parse("#F8FAFC"), Color.Parse("#38BDF8"), CrestPattern.DiagonalSash),
        new(Color.Parse("#059669"), Color.Parse("#ECFDF5"), Color.Parse("#FBBF24"), CrestPattern.CenterStripe),
        new(Color.Parse("#7C3AED"), Color.Parse("#F8FAFC"), Color.Parse("#C4B5FD"), CrestPattern.Chevron),
        new(Color.Parse("#0284C7"), Color.Parse("#0F172A"), Color.Parse("#F8FAFC"), CrestPattern.Halves),
        new(Color.Parse("#B91C1C"), Color.Parse("#FACC15"), Color.Parse("#F8FAFC"), CrestPattern.Quarters),
    ];

    static IReadOnlyList<string> _directFaceDirs = [];
    static IReadOnlyList<string> _directLogoDirs = [];
    static string? _customDirectory;
    static string _indexedSignature = "";
    static int _indexedConfigCount;
    static int _indexingFlag;
    static volatile bool _reindexRequested;

    public static bool AutoDetectSystemRoots { get; set; } = true;
    public static string? CustomDirectory => _customDirectory;
    public static int IndexedFaceCount => IndexedFaces.Count;
    public static int IndexedLogoCount => IndexedLogos.Count;
    public static int IndexedConfigCount => _indexedConfigCount;
    public static bool IsIndexing => Volatile.Read(ref _indexingFlag) == 1;

    /// <summary>Raised on the UI thread (when available) after background config.xml indexing finishes.</summary>
    public static event Action? AssetsIndexed;

    public static void SetCustomDirectory(string? directory)
    {
        string? normalized = string.IsNullOrWhiteSpace(directory) ? null : directory.Trim();
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(_customDirectory, normalized, cmp))
            return;
        _customDirectory = normalized;
        InvalidateIndexAndKickoff();
    }

    public static void ClearCache()
    {
        // Only detach references; avoid synchronous Bitmap.Dispose() while UI render passes may still draw retired frames
        FaceCache.Clear();
        LogoCache.Clear();
    }

    static void InvalidateIndexAndKickoff()
    {
        lock (IndexLock)
        {
            _indexedSignature = "";
            _indexedConfigCount = 0;
            _directFaceDirs = [];
            _directLogoDirs = [];
            IndexedFaces.Clear();
            IndexedLogos.Clear();
            IndexedCompLogos.Clear();
            ClearCache();
        }
        EnsureIndexedAsync();
    }

    static string NormalizePreservingRoot(string rawPath)
    {
        string full = Path.GetFullPath(rawPath.Trim());
        string trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrEmpty(trimmed))
            return string.IsNullOrEmpty(full) ? Path.DirectorySeparatorChar.ToString() : full;
        return trimmed;
    }

    static string CanonicalizeDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        string current = NormalizePreservingRoot(path);

        for (int hop = 0; hop < 8; hop++)
        {
            var suffixSegments = new Stack<string>();
            string? probe = current;
            string? nextResolved = null;

            while (!string.IsNullOrEmpty(probe))
            {
                try
                {
                    var info = new DirectoryInfo(probe);
                    if (info.Exists && info.LinkTarget is not null)
                    {
                        var resolved = info.ResolveLinkTarget(returnFinalTarget: true);
                        if (resolved is not null)
                        {
                            string target = NormalizePreservingRoot(resolved.FullName);
                            while (suffixSegments.Count > 0)
                                target = Path.Combine(target, suffixSegments.Pop());
                            nextResolved = NormalizePreservingRoot(target);
                            break;
                        }
                    }
                }
                catch
                {
                    // fall back to lexical path
                }

                string? parent = Path.GetDirectoryName(probe);
                if (string.IsNullOrEmpty(parent) || string.Equals(parent, probe, StringComparison.Ordinal))
                    break;
                suffixSegments.Push(Path.GetFileName(probe));
                probe = parent;
            }

            if (nextResolved is null || string.Equals(nextResolved, current, StringComparison.Ordinal))
                break;
            current = nextResolved;
        }

        return current;
    }

    public static IReadOnlyList<string> SearchRoots()
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var seen = new HashSet<string>(comparer);
        var roots = new List<string>();

        void TryAddRoot(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            try
            {
                string canonical = CanonicalizeDirectory(dir);
                if (Directory.Exists(canonical) && seen.Add(canonical))
                    roots.Add(canonical);
            }
            catch
            {
                // ignore invalid path characters
            }
        }

        void TryAddSiBase(string? siBase)
        {
            if (string.IsNullOrWhiteSpace(siBase) || !Directory.Exists(siBase)) return;
            foreach (string fmVer in FmFolderNames)
                TryAddRoot(Path.Combine(siBase, fmVer, "graphics"));
        }

        if (!string.IsNullOrWhiteSpace(_customDirectory))
        {
            string custom = _customDirectory.Trim();
            TryAddRoot(custom);
            TryAddRoot(Path.Combine(custom, "graphics"));
            TryAddSiBase(custom);
        }

        if (!AutoDetectSystemRoots)
            return roots;

        TryAddRoot(OriginPaths.Directory("graphics"));

        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrWhiteSpace(docs))
            TryAddSiBase(Path.Combine(docs, "Sports Interactive"));

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            TryAddSiBase(Path.Combine(userProfile, "OneDrive", "Documents", "Sports Interactive"));
            TryAddSiBase(Path.Combine(userProfile, "Documents", "Sports Interactive"));
            if (OperatingSystem.IsMacOS())
            {
                TryAddSiBase(Path.Combine(userProfile, "Library", "Application Support", "Sports Interactive"));
                string containersRoot = Path.Combine(userProfile, "Library", "Containers");
                foreach (string touchVer in (string[])["Football Manager 27 Touch", "Football Manager 2027 Touch", "Football Manager 26 Touch", "Football Manager 2026 Touch"])
                {
                    TryAddRoot(Path.Combine(containersRoot, touchVer, "Data", "Library", "Application Support", "Sports Interactive", touchVer, "graphics"));
                }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            TryAddSiBase(@"C:\Sports Interactive");
            TryAddSiBase(@"D:\Sports Interactive");
        }

        return roots;
    }

    /// <summary>Triggers non-blocking background config.xml indexing if the active search roots haven't been indexed yet.</summary>
    public static void EnsureIndexedAsync()
    {
        var roots = SearchRoots();
        if (roots.Count == 0) return;
        string sig = string.Join("|", roots);
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(_indexedSignature, sig, cmp)) return;
        if (Interlocked.CompareExchange(ref _indexingFlag, 1, 0) != 0)
        {
            _reindexRequested = true;
            return;
        }

        Task.Run(() =>
        {
            try
            {
                do
                {
                    _reindexRequested = false;
                    var curRoots = SearchRoots();
                    string curSig = string.Join("|", curRoots);
                    if (curRoots.Count > 0)
                        RunIndexCore(curRoots, curSig);
                }
                while (_reindexRequested);
            }
            finally
            {
                Interlocked.Exchange(ref _indexingFlag, 0);
            }
            if (Dispatcher.UIThread.CheckAccess())
            {
                ClearCache();
                AssetsIndexed?.Invoke();
            }
            else
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ClearCache();
                    AssetsIndexed?.Invoke();
                });
            }
        });
    }

    /// <summary>Synchronously builds the local face/logo index (used by deterministic tests and explicit refreshes).</summary>
    public static void EnsureIndexedSynchronously()
    {
        var roots = SearchRoots();
        string sig = string.Join("|", roots);
        if (roots.Count == 0)
        {
            _indexedSignature = sig;
            return;
        }
        RunIndexCore(roots, sig);
        if (Dispatcher.UIThread.CheckAccess())
        {
            ClearCache();
            AssetsIndexed?.Invoke();
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                ClearCache();
                AssetsIndexed?.Invoke();
            });
        }
    }

    static IEnumerable<string> EnumerateConfigXmlFiles(
        string root,
        HashSet<string> visitedCanonicalDirs,
        StringComparer pathComparer)
    {
        var dirOpts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = FileAttributes.System,
        };
        var queue = new Queue<string>();
        var seenLocal = new HashSet<string>(pathComparer);

        if (Directory.Exists(root))
        {
            string rootCanon = CanonicalizeDirectory(root);
            if (visitedCanonicalDirs.Add(rootCanon) && seenLocal.Add(root))
                queue.Enqueue(root);
        }

        while (queue.Count > 0)
        {
            string dir = queue.Dequeue();
            string? cfgFound = null;
            string p1 = Path.Combine(dir, "config.xml");
            if (File.Exists(p1))
            {
                cfgFound = p1;
            }
            else if (!OperatingSystem.IsWindows())
            {
                string p2 = Path.Combine(dir, "Config.xml");
                if (File.Exists(p2))
                    cfgFound = p2;
                else
                {
                    string p3 = Path.Combine(dir, "CONFIG.XML");
                    if (File.Exists(p3))
                        cfgFound = p3;
                }
            }

            if (cfgFound is not null)
                yield return cfgFound;

            string[] subDirs;
            try
            {
                subDirs = Directory.GetDirectories(dir, "*", dirOpts);
            }
            catch
            {
                continue;
            }

            foreach (string sub in subDirs)
            {
                try
                {
                    string canon = CanonicalizeDirectory(sub);
                    if (!visitedCanonicalDirs.Add(canon) || !seenLocal.Add(sub))
                        continue;
                    queue.Enqueue(sub);
                }
                catch
                {
                    // skip broken junctions or invalid paths
                }
            }
        }
    }

    static void RunIndexCore(IReadOnlyList<string> roots, string sig)
    {
        var faces = new Dictionary<int, string>();
        var logos = new Dictionary<int, (string Path, int Priority)>();
        var compLogos = new Dictionary<int, string>();
        var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var faceDirs = new HashSet<string>(pathComparer);
        var logoDirs = new HashSet<string>(pathComparer);
        var visitedCanon = new HashSet<string>(pathComparer);
        var dirOpts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = FileAttributes.System,
        };
        int cfgCount = 0;

        // 1. Collect direct face/logo directories upfront (< 15ms) so portraits/crests resolve immediately
        foreach (string root in roots)
        {
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(root, "*", dirOpts))
                {
                    string subName = Path.GetFileName(sub);
                    bool isDirectLogo = subName.Equals("logos", StringComparison.OrdinalIgnoreCase);
                    bool isDirectFace = subName.Equals("faces", StringComparison.OrdinalIgnoreCase)
                                     || subName.Equals("zz_Shinr_Faces", StringComparison.OrdinalIgnoreCase)
                                     || subName.Equals("NG_Regens", StringComparison.OrdinalIgnoreCase);
                    if (!isDirectLogo && !isDirectFace) continue;

                    var targetSet = isDirectLogo ? logoDirs : faceDirs;
                    targetSet.Add(sub);
                    foreach (string childDir in Directory.EnumerateDirectories(sub, "*", dirOpts))
                        targetSet.Add(childDir);
                }
            }
            catch
            {
                // skip unreadable junction/permission folders
            }
        }

        lock (IndexLock)
        {
            _directFaceDirs = faceDirs.ToArray();
            _directLogoDirs = logoDirs.ToArray();
        }

        // 2. Fast Directory-Only BFS to discover config.xml without enumerating 700k+ PNG files
        foreach (string root in roots)
        {
            try
            {
                foreach (string cfg in EnumerateConfigXmlFiles(root, visitedCanon, pathComparer))
                {
                    cfgCount++;
                    ParseConfigXml(cfg, faces, logos, compLogos);
                }
            }
            catch
            {
                // skip unreadable root folders
            }
        }

        lock (IndexLock)
        {
            IndexedFaces.Clear();
            foreach (var kv in faces) IndexedFaces[kv.Key] = kv.Value;

            IndexedLogos.Clear();
            foreach (var kv in logos) IndexedLogos[kv.Key] = kv.Value;

            IndexedCompLogos.Clear();
            foreach (var kv in compLogos) IndexedCompLogos[kv.Key] = kv.Value;

            _indexedConfigCount = cfgCount;
            _indexedSignature = sig;
        }
    }

    static void ParseConfigXml(
        string cfgPath,
        Dictionary<int, string> faces,
        Dictionary<int, (string Path, int Priority)> logos,
        Dictionary<int, string> compLogos)
    {
        string? baseDir = Path.GetDirectoryName(cfgPath);
        if (string.IsNullOrEmpty(baseDir)) return;

        int dirPriority = ComputeLogoPriority(baseDir);

        try
        {
            using var reader = new StreamReader(cfgPath);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                int toIdx = line.IndexOf("graphics/pictures/", StringComparison.OrdinalIgnoreCase);
                if (toIdx < 0) continue;

                string? fromVal = ExtractXmlAttr(line, "from");
                string? toVal = ExtractXmlAttr(line, "to");
                if (string.IsNullOrWhiteSpace(fromVal) || string.IsNullOrWhiteSpace(toVal))
                    continue;

                if (!TryParsePictureTarget(toVal, out string kind, out int id) || id <= 0)
                    continue;

                // Store joined base path without stat/File.Exists so 450k records parse in <150ms.
                string rel = fromVal
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar)
                    .TrimStart(Path.DirectorySeparatorChar);
                string imgBaseOrPath = Path.Combine(baseDir, rel);

                switch (kind)
                {
                    case "person":
                        faces.TryAdd(id, imgBaseOrPath);
                        break;
                    case "club":
                        AddLogoEntry(logos, id, imgBaseOrPath, dirPriority);
                        break;
                    case "comp":
                        compLogos.TryAdd(id, imgBaseOrPath);
                        break;
                }
            }
        }
        catch
        {
            // skip malformed config.xml
        }
    }

    static string? ExtractXmlAttr(string line, string attrName)
    {
        int keyIdx = line.IndexOf($"{attrName}=", StringComparison.OrdinalIgnoreCase);
        if (keyIdx < 0) return null;
        int qStart = keyIdx + attrName.Length + 1;
        if (qStart >= line.Length) return null;
        char quote = line[qStart];
        if (quote != '"' && quote != '\'') return null;
        int qEnd = line.IndexOf(quote, qStart + 1);
        return qEnd > qStart ? line[(qStart + 1)..qEnd] : null;
    }

    static bool TryParsePictureTarget(string toVal, out string kind, out int id)
    {
        kind = "";
        id = 0;
        const string prefix = "graphics/pictures/";
        int pIdx = toVal.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (pIdx < 0) return false;

        ReadOnlySpan<char> rest = toVal.AsSpan(pIdx + prefix.Length);
        int slash1 = rest.IndexOf('/');
        if (slash1 <= 0) return false;
        ReadOnlySpan<char> kindSpan = rest[..slash1];
        rest = rest[(slash1 + 1)..];
        int slash2 = rest.IndexOf('/');
        ReadOnlySpan<char> idSpan = slash2 >= 0 ? rest[..slash2] : rest;
        if (idSpan.StartsWith("r-", StringComparison.OrdinalIgnoreCase))
            idSpan = idSpan[2..];

        if (!int.TryParse(idSpan, out id)) return false;
        if (kindSpan.Equals("person", StringComparison.OrdinalIgnoreCase))
        {
            kind = "person";
            return rest.Contains("portrait", StringComparison.OrdinalIgnoreCase) || slash2 < 0;
        }
        if (kindSpan.Equals("club", StringComparison.OrdinalIgnoreCase))
        {
            kind = "club";
            return rest.Contains("logo", StringComparison.OrdinalIgnoreCase) || slash2 < 0;
        }
        if (kindSpan.Equals("comp", StringComparison.OrdinalIgnoreCase))
        {
            kind = "comp";
            return rest.Contains("logo", StringComparison.OrdinalIgnoreCase) || slash2 < 0;
        }
        return false;
    }

    static int ComputeLogoPriority(string path)
    {
        if (path.Contains("icon", StringComparison.OrdinalIgnoreCase) || path.Contains("small", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (path.Contains("normal", StringComparison.OrdinalIgnoreCase))
            return 3;
        return 2;
    }

    static void AddLogoEntry(Dictionary<int, (string Path, int Priority)> logos, int id, string path, int priority)
    {
        if (!logos.TryGetValue(id, out var existing) || priority > existing.Priority)
            logos[id] = (path, priority);
    }

    static string? ResolveDirectoryCaseInsensitive(string? dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        if (Directory.Exists(dir)) return dir;
        if (OperatingSystem.IsWindows()) return null;

        var missing = new Stack<string>();
        string? cur = NormalizePreservingRoot(dir);
        while (!string.IsNullOrEmpty(cur) && !Directory.Exists(cur))
        {
            string name = Path.GetFileName(cur);
            if (string.IsNullOrEmpty(name)) return null;
            missing.Push(name);
            string? parent = Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.Ordinal))
                return null;
            cur = parent;
        }
        if (string.IsNullOrEmpty(cur)) return null;

        var opts = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
        while (missing.Count > 0)
        {
            string seg = missing.Pop();
            string? match = Directory.EnumerateDirectories(cur, seg, opts).FirstOrDefault();
            if (match is null) return null;
            cur = match;
        }
        return cur;
    }

    static Bitmap? TryOpenByBaseOrPath(string baseOrFullPath)
    {
        if (Path.HasExtension(baseOrFullPath))
        {
            if (TryOpenBitmap(baseOrFullPath) is { } exactBmp)
                return exactBmp;
            if (!OperatingSystem.IsWindows())
            {
                string? dir = ResolveDirectoryCaseInsensitive(Path.GetDirectoryName(baseOrFullPath));
                string file = Path.GetFileName(baseOrFullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    foreach (string candidate in Directory.EnumerateFiles(dir, file, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true }))
                    {
                        if (TryOpenBitmap(candidate) is { } ciBmp) return ciBmp;
                    }
                }
            }
            return null;
        }

        if ((TryOpenBitmap(baseOrFullPath + ".png")
             ?? TryOpenBitmap(baseOrFullPath + ".jpg")
             ?? TryOpenBitmap(baseOrFullPath + ".jpeg")) is { } bmp)
            return bmp;

        if (!OperatingSystem.IsWindows())
        {
            string? dir = ResolveDirectoryCaseInsensitive(Path.GetDirectoryName(baseOrFullPath));
            string stem = Path.GetFileName(baseOrFullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                foreach (string candidate in Directory.EnumerateFiles(dir, $"{stem}.*", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true }))
                {
                    string ext = Path.GetExtension(candidate);
                    if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryOpenBitmap(candidate) is { } ciBmp) return ciBmp;
                    }
                }
            }
        }
        return null;
    }

    public static Bitmap? TryLoadFace(int playerId)
    {
        if (playerId <= 0) return null;
        EnsureIndexedAsync();
        if (FaceCache.TryGetValue(playerId, out var cached) && (cached is not null || !IsIndexing))
            return cached;

        Bitmap? Resolve()
        {
            if (IndexedFaces.TryGetValue(playerId, out string? indexedPath) && TryOpenByBaseOrPath(indexedPath) is { } indexedBmp)
                return indexedBmp;

            string s = playerId.ToString();
            foreach (string dir in _directFaceDirs)
            {
                if (TryOpenByBaseOrPath(Path.Combine(dir, s)) is { } directBmp)
                    return directBmp;
            }

            foreach (string root in SearchRoots())
            {
                foreach (string relBase in new[]
                {
                    Path.Combine("faces", s),
                    Path.Combine("zz_Shinr_Faces", s),
                    Path.Combine("NG_Regens", s),
                    Path.Combine("pictures", "players", s),
                    Path.Combine("pictures", "players", "normal", s),
                    s,
                })
                {
                    if (TryOpenByBaseOrPath(Path.Combine(root, relBase)) is { } bmp) return bmp;
                }
            }
            return null;
        }

        var result = Resolve();
        if (result is not null || !IsIndexing)
            FaceCache[playerId] = result;
        return result;
    }

    public static Bitmap? TryLoadClubLogo(int clubId)
    {
        if (clubId <= 0) return null;
        EnsureIndexedAsync();
        if (LogoCache.TryGetValue(clubId, out var cached) && (cached is not null || !IsIndexing))
            return cached;

        Bitmap? Resolve()
        {
            if (IndexedLogos.TryGetValue(clubId, out var indexedEntry) && TryOpenByBaseOrPath(indexedEntry.Path) is { } indexedBmp)
                return indexedBmp;

            string s = clubId.ToString();
            foreach (string dir in _directLogoDirs)
            {
                if (TryOpenByBaseOrPath(Path.Combine(dir, s)) is { } directBmp)
                    return directBmp;
            }

            foreach (string root in SearchRoots())
            {
                foreach (string relBase in new[]
                {
                    Path.Combine("logos", s),
                    Path.Combine("logos", "normal", s),
                    Path.Combine("logos", "clubs", "normal", s),
                    Path.Combine("logos", "clubs", s),
                    Path.Combine("pictures", "logos", s),
                    s,
                })
                {
                    if (TryOpenByBaseOrPath(Path.Combine(root, relBase)) is { } bmp) return bmp;
                }
            }
            return null;
        }

        var result = Resolve();
        if (result is not null || !IsIndexing)
            LogoCache[clubId] = result;
        return result;
    }

    public static string SummaryText(bool isVi)
    {
        var roots = SearchRoots();
        if (roots.Count == 0 && IndexedFaceCount == 0 && IndexedLogoCount == 0)
            return isVi ? "Chưa tìm thấy thư mục Graphics FM · Đang dùng vector nội bộ" : "No FM Graphics folder detected · Using Studio Vector";

        if (IndexedFaceCount > 0 || IndexedLogoCount > 0)
        {
            return isVi
                ? $"{roots.Count} thư mục · {IndexedFaceCount:N0} ảnh mặt · {IndexedLogoCount:N0} logo ({IndexedConfigCount} config.xml)"
                : $"{roots.Count} folder(s) · {IndexedFaceCount:N0} faces · {IndexedLogoCount:N0} logos ({IndexedConfigCount} configs)";
        }

        return isVi
            ? $"Đã nhận {roots.Count} thư mục FM · đang lập chỉ mục ảnh…"
            : $"Linked {roots.Count} FM folder(s) · indexing graphics…";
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
