using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Core.Storage;

/// <summary>Isolated per-user storage directory (AppData on Windows, Application Support on macOS).</summary>
public static class OriginPaths
{
    internal static string? OverrideDataDirectory { get; set; }

    public static string DataDirectory =>
        !string.IsNullOrWhiteSpace(OverrideDataDirectory)
            ? OverrideDataDirectory!
            : OperatingSystem.IsMacOS()
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Library",
                    "Application Support",
                    "ShinryoFM27-Origin")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinryoFM27-Origin");

    public static string File(params string[] parts) =>
        Path.Combine([DataDirectory, .. parts]);

    public static string Directory(params string[] parts) =>
        Path.Combine([DataDirectory, .. parts]);

    public static void WriteTextAtomic(string path, string content, Encoding? encoding = null)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
            System.IO.Directory.CreateDirectory(dir);
        string tmp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            System.IO.File.WriteAllText(tmp, content, encoding ?? Encoding.UTF8);
            System.IO.File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            try { if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp); } catch { }
        }
    }

    public static void BackupCorruptFile(string path)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return;
            string bak = $"{path}.corrupt.{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
            if (!System.IO.File.Exists(bak))
                System.IO.File.Move(path, bak);
        }
        catch { }
    }
}

public enum UiLanguage { Vietnamese, English }
public enum UiThemeMode { Dark, Light }
public enum FmEditionMode { Desktop, Touch }

public sealed class UserPreferences
{
    static readonly object PrefsGate = new();
    public UiLanguage Language { get; set; } = UiLanguage.Vietnamese;
    public UiThemeMode Theme { get; set; } = UiThemeMode.Dark;
    public FmEditionMode Edition { get; set; } = FmEditionMode.Desktop;
    public string LastUsbHost { get; set; } = "127.0.0.1";
    public int LastUsbPort { get; set; } = 12345;
    public string LastUsbDeviceSerial { get; set; } = "";
    public string LastUsbTransportKind { get; set; } = "";
    public string CurrencyCode { get; set; } = "EUR";
    public string DatePattern { get; set; } = "dd-MM-yyyy";
    public string GraphicsDirectory { get; set; } = "";
    public bool OnboardingCompleted { get; set; } = false;
    public bool LanguageChosen { get; set; } = false;
    public bool PersistToDisk { get; set; } = true;

    public static UserPreferences Load(string? path = null)
    {
        path ??= OriginPaths.File("preferences.json");
        var prefs = new UserPreferences();
        lock (PrefsGate)
        {
            try
            {
                if (!System.IO.File.Exists(path)) return prefs;
                var obj = JsonNode.Parse(System.IO.File.ReadAllText(path))?.AsObject();
                if (obj is null) return prefs;
                static string? ReadStr(JsonObject o, string key) =>
                    o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
                static int? ReadInt(JsonObject o, string key) =>
                    o[key] is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;
                static bool? ReadBool(JsonObject o, string key) =>
                    o[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

                if (Enum.TryParse<UiLanguage>(ReadStr(obj, "language"), out var lang)) prefs.Language = lang;
                if (Enum.TryParse<UiThemeMode>(ReadStr(obj, "theme"), out var theme)) prefs.Theme = theme;
                if (Enum.TryParse<FmEditionMode>(ReadStr(obj, "edition"), out var ed)) prefs.Edition = ed;
                if (ReadStr(obj, "lastUsbHost") is { Length: > 0 } uh) prefs.LastUsbHost = uh;
                if (ReadInt(obj, "lastUsbPort") is { } parsedPort && parsedPort is >= 1 and <= 65535) prefs.LastUsbPort = parsedPort;
                if (ReadStr(obj, "lastUsbDeviceSerial") is { } us) prefs.LastUsbDeviceSerial = us;
                if (ReadStr(obj, "lastUsbTransportKind") is { } ut) prefs.LastUsbTransportKind = ut;
                if (ReadStr(obj, "currency") is { Length: > 0 } cur) prefs.CurrencyCode = cur;
                if (ReadStr(obj, "datePattern") is { Length: > 0 } dp) prefs.DatePattern = dp;
                if (ReadStr(obj, "graphicsDirectory") is { } gd) prefs.GraphicsDirectory = gd;
                if (ReadBool(obj, "onboardingCompleted") is { } ob) prefs.OnboardingCompleted = ob;
                if (ReadBool(obj, "languageChosen") is { } lc) prefs.LanguageChosen = lc;
            }
            catch { OriginPaths.BackupCorruptFile(path); }
        }
        return prefs;
    }

    public void Save(string? path = null)
    {
        if (!PersistToDisk && path is null) return;
        path ??= OriginPaths.File("preferences.json");
        lock (PrefsGate)
        {
            try
            {
                var obj = new JsonObject
                {
                    ["language"] = Language.ToString(),
                    ["theme"] = Theme.ToString(),
                    ["edition"] = Edition.ToString(),
                    ["lastUsbHost"] = LastUsbHost,
                    ["lastUsbPort"] = LastUsbPort,
                    ["lastUsbDeviceSerial"] = LastUsbDeviceSerial,
                    ["lastUsbTransportKind"] = LastUsbTransportKind,
                    ["currency"] = CurrencyCode,
                    ["datePattern"] = DatePattern,
                    ["graphicsDirectory"] = GraphicsDirectory,
                    ["onboardingCompleted"] = OnboardingCompleted,
                    ["languageChosen"] = LanguageChosen,
                };
                OriginPaths.WriteTextAtomic(path, obj.ToJsonString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}

public sealed record StoredTacticEntry(
    string Id,
    string Author,
    string Title,
    string Formation,
    string Preset,
    string Description,
    string? FmfFileName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<StoredTacticNote> Notes,
    string? Mentality = null,
    bool OptimizeRolesPerSlot = false,
    IReadOnlyDictionary<int, string>? CustomSlotRoleKeys = null);

public sealed record StoredTacticNote(string Id, string Author, string Text, DateTimeOffset CreatedAt);

/// <summary>100% offline local Tactics Library supporting search, .fmf Base64 storage, notes, and safe atomic persistence.</summary>
public sealed class TacticVault
{
    readonly string _filePath;
    readonly object _gate = new();

    public TacticVault(string? filePath = null)
    {
        _filePath = filePath ?? OriginPaths.File("tactic-vault.json");
    }

    public IReadOnlyList<StoredTacticEntry> List()
    {
        lock (_gate)
        {
            var root = ReadRoot();
            var list = new List<StoredTacticEntry>();
            foreach (var obj in (root["tactics"] as JsonArray ?? []).OfType<JsonObject>())
            {
                string id = obj["id"]?.GetValue<string>() ?? "";
                if (id.Length == 0) continue;
                var notes = (obj["notes"] as JsonArray ?? []).OfType<JsonObject>()
                    .Select(n => new StoredTacticNote(
                        n["id"]?.GetValue<string>() ?? "",
                        n["author"]?.GetValue<string>() ?? "",
                        n["text"]?.GetValue<string>() ?? "",
                        ParseDate(n["createdAt"])))
                    .OrderBy(n => n.CreatedAt)
                    .ToArray();

                Dictionary<int, string>? customRoles = null;
                if (obj["customSlotRoles"] is JsonObject roleObj && roleObj.Count > 0)
                {
                    customRoles = [];
                    foreach (var kv in roleObj)
                    {
                        if (int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int slotIdx)
                            && kv.Value?.GetValue<string>() is { Length: > 0 } rKey)
                        {
                            customRoles[slotIdx] = rKey;
                        }
                    }
                    if (customRoles.Count == 0) customRoles = null;
                }

                list.Add(new StoredTacticEntry(
                    id,
                    obj["author"]?.GetValue<string>() ?? "",
                    obj["title"]?.GetValue<string>() ?? "",
                    obj["formation"]?.GetValue<string>() ?? "",
                    obj["preset"]?.GetValue<string>() ?? "",
                    obj["description"]?.GetValue<string>() ?? "",
                    obj["fmfFileName"]?.GetValue<string>() is { Length: > 0 } fn ? fn : null,
                    ParseDate(obj["createdAt"]),
                    notes,
                    obj["mentality"]?.GetValue<string>() is { Length: > 0 } ment ? ment : null,
                    obj["optimizeRoles"]?.GetValue<bool>() ?? false,
                    customRoles));
            }
            return list.OrderByDescending(t => t.CreatedAt).ToArray();
        }
    }

    public string SaveTactic(
        string author,
        string title,
        string formation,
        string preset,
        string description,
        string? fmfFileName,
        byte[]? fmfBytes,
        string? mentality = null,
        bool optimizeRolesPerSlot = false,
        IReadOnlyDictionary<int, string>? customSlotRoleKeys = null)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Tactic title cannot be empty.");
        lock (_gate)
        {
            var root = ReadRoot();
            var arr = root["tactics"] as JsonArray ?? [];
            root["tactics"] = arr;
            string id = NewId();
            var obj = new JsonObject
            {
                ["id"] = id,
                ["author"] = string.IsNullOrWhiteSpace(author) ? "Shinryo" : author.Trim(),
                ["title"] = title.Trim(),
                ["formation"] = formation,
                ["preset"] = preset,
                ["description"] = description.Trim(),
                ["createdAt"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["notes"] = new JsonArray(),
            };
            if (!string.IsNullOrWhiteSpace(mentality))
                obj["mentality"] = mentality.Trim();
            if (optimizeRolesPerSlot)
                obj["optimizeRoles"] = true;
            if (customSlotRoleKeys is { Count: > 0 })
            {
                var roleObj = new JsonObject();
                foreach (var kv in customSlotRoleKeys)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                        roleObj[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;
                }
                if (roleObj.Count > 0)
                    obj["customSlotRoles"] = roleObj;
            }
            if (fmfBytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(fmfFileName))
            {
                obj["fmfFileName"] = Path.GetFileName(fmfFileName);
                obj["fmfBase64"] = Convert.ToBase64String(fmfBytes);
            }
            arr.Add((JsonNode)obj);
            WriteRoot(root);
            return id;
        }
    }

    public byte[]? GetFmfBytes(string tacticId)
    {
        lock (_gate)
        {
            var root = ReadRoot();
            var target = (root["tactics"] as JsonArray ?? []).OfType<JsonObject>()
                .FirstOrDefault(o => string.Equals(o["id"]?.GetValue<string>(), tacticId, StringComparison.Ordinal));
            string? b64 = target?["fmfBase64"]?.GetValue<string>();
            return string.IsNullOrEmpty(b64) ? null : Convert.FromBase64String(b64);
        }
    }

    public string AddNote(string tacticId, string author, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Note cannot be empty.");
        lock (_gate)
        {
            var root = ReadRoot();
            var target = (root["tactics"] as JsonArray ?? []).OfType<JsonObject>()
                .FirstOrDefault(o => string.Equals(o["id"]?.GetValue<string>(), tacticId, StringComparison.Ordinal))
                ?? throw new InvalidOperationException("Tactic not found.");
            var notes = target["notes"] as JsonArray ?? [];
            target["notes"] = notes;
            string nid = NewId();
            notes.Add((JsonNode)new JsonObject
            {
                ["id"] = nid,
                ["author"] = string.IsNullOrWhiteSpace(author) ? "Shinryo" : author.Trim(),
                ["text"] = text.Trim(),
                ["createdAt"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            });
            WriteRoot(root);
            return nid;
        }
    }

    public bool DeleteTactic(string tacticId)
    {
        lock (_gate)
        {
            var root = ReadRoot();
            if (root["tactics"] is not JsonArray arr) return false;
            for (int i = arr.Count - 1; i >= 0; i--)
            {
                if (arr[i] is JsonObject o && string.Equals(o["id"]?.GetValue<string>(), tacticId, StringComparison.Ordinal))
                {
                    arr.RemoveAt(i);
                    WriteRoot(root);
                    return true;
                }
            }
            return false;
        }
    }

    JsonObject ReadRoot()
    {
        try
        {
            if (!File.Exists(_filePath)) return new JsonObject { ["tactics"] = new JsonArray() };
            var root = JsonNode.Parse(File.ReadAllText(_filePath))?.AsObject() ?? new JsonObject();
            if (root["tactics"] is not JsonArray) root["tactics"] = new JsonArray();
            return root;
        }
        catch
        {
            OriginPaths.BackupCorruptFile(_filePath);
            return new JsonObject { ["tactics"] = new JsonArray() };
        }
    }

    void WriteRoot(JsonObject root) =>
        OriginPaths.WriteTextAtomic(_filePath, root.ToJsonString(), Encoding.UTF8);

    static DateTimeOffset ParseDate(JsonNode? n) =>
        n?.GetValue<string>() is { } s && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            ? dto
            : DateTimeOffset.MinValue;

    static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
}

public sealed record ShortlistBucket(string Id, string Name, List<int> PlayerIds);

public sealed class ShortlistVault
{
    readonly string _filePath;
    readonly object _gate = new();

    public ShortlistVault(string? filePath = null)
    {
        _filePath = filePath ?? OriginPaths.File("shortlists.json");
    }

    public IReadOnlyList<ShortlistBucket> LoadBuckets()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                return
                [
                    new ShortlistBucket("primary", "Shortlist Chính", []),
                    new ShortlistBucket("wonderkids", "Wonderkids U21", []),
                    new ShortlistBucket("bargains", "Giá hời / Hết hợp đồng", []),
                ];
            }
            try
            {
                var arr = JsonNode.Parse(File.ReadAllText(_filePath))?["buckets"] as JsonArray ?? [];
                var res = new List<ShortlistBucket>();
                foreach (var o in arr.OfType<JsonObject>())
                {
                    string id = o["id"]?.GetValue<string>() ?? "";
                    string name = o["name"]?.GetValue<string>() ?? id;
                    var ids = (o["playerIds"] as JsonArray ?? []).Select(v => v?.GetValue<int>() ?? 0).Where(x => x > 0).ToList();
                    if (id.Length > 0) res.Add(new ShortlistBucket(id, name, ids));
                }
                return res;
            }
            catch
            {
                OriginPaths.BackupCorruptFile(_filePath);
                return [new ShortlistBucket("primary", "Shortlist Chính", [])];
            }
        }
    }

    public void AddPlayer(string bucketId, int playerId)
    {
        if (playerId <= 0) return;
        lock (_gate)
        {
            var buckets = LoadBuckets().ToList();
            var b = buckets.FirstOrDefault(x => x.Id == bucketId);
            if (b is null)
            {
                b = new ShortlistBucket(bucketId, bucketId, []);
                buckets.Add(b);
            }
            if (!b.PlayerIds.Contains(playerId))
                b.PlayerIds.Add(playerId);
            Save(buckets);
        }
    }

    public void RemovePlayer(string bucketId, int playerId)
    {
        lock (_gate)
        {
            var buckets = LoadBuckets().ToList();
            var b = buckets.FirstOrDefault(x => x.Id == bucketId);
            if (b is null) return;
            b.PlayerIds.Remove(playerId);
            Save(buckets);
        }
    }

    public string CreateBucket(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Bucket name cannot be empty.");
        lock (_gate)
        {
            var buckets = LoadBuckets().ToList();
            string cleanName = name.Trim();
            string id = string.Concat(cleanName.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-');
            if (id.Length == 0) id = "bucket";
            int n = 2;
            string candidate = id;
            while (buckets.Any(b => b.Id == candidate)) candidate = $"{id}-{n++}";
            buckets.Add(new ShortlistBucket(candidate, cleanName, []));
            Save(buckets);
            return candidate;
        }
    }

    public bool DeleteBucket(string bucketId)
    {
        if (bucketId == "primary") return false;
        lock (_gate)
        {
            var buckets = LoadBuckets().ToList();
            int removed = buckets.RemoveAll(b => b.Id == bucketId);
            if (removed == 0) return false;
            Save(buckets);
            return true;
        }
    }

    void Save(IEnumerable<ShortlistBucket> buckets)
    {
        if (Path.GetDirectoryName(_filePath) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        var arr = new JsonArray();
        foreach (var b in buckets)
        {
            var ids = new JsonArray();
            foreach (int id in b.PlayerIds) ids.Add((JsonNode)JsonValue.Create(id)!);
            arr.Add((JsonNode)new JsonObject
            {
                ["id"] = b.Id,
                ["name"] = b.Name,
                ["playerIds"] = ids,
            });
        }
        OriginPaths.WriteTextAtomic(_filePath, new JsonObject { ["buckets"] = arr }.ToJsonString(), Encoding.UTF8);
    }

    public static string ExportPlayersCsv(IEnumerable<PlayerEntity> players, DateOnly gameDate)
    {
        static string CsvEsc(string s) => $"\"{(s ?? "").Replace("\"", "\"\"")}\"";
        var sb = new StringBuilder();
        sb.AppendLine("ID,Name,Age,Nation,Club,Pos,CA,PA,ValueEUR,WageEUR");
        foreach (var p in players)
            sb.AppendLine($"{p.Id},{CsvEsc(p.DisplayName)},{p.AgeAt(gameDate)},{CsvEsc(p.NationalityName)},{CsvEsc(p.ClubName)},{p.PrimaryPositionCode()},{p.Ca},{p.Pa},{p.AskingPriceEur},{p.WageWeeklyEur}");
        return sb.ToString();
    }

    public static string ExportPlayersJson(IEnumerable<PlayerEntity> players, DateOnly gameDate)
    {
        var arr = new JsonArray();
        foreach (var p in players)
        {
            arr.Add((JsonNode)new JsonObject
            {
                ["id"] = p.Id,
                ["name"] = p.DisplayName,
                ["age"] = p.AgeAt(gameDate),
                ["nation"] = p.NationalityName,
                ["club"] = p.ClubName,
                ["position"] = p.PrimaryPositionCode(),
                ["ca"] = p.Ca,
                ["pa"] = p.Pa,
                ["valueEur"] = p.AskingPriceEur,
                ["wageWeeklyEur"] = p.WageWeeklyEur,
            });
        }
        return new JsonObject { ["exportedAt"] = DateTimeOffset.UtcNow.ToString("O"), ["players"] = arr }
            .ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }
}

public static class PlayerNotesVault
{
    static readonly object NotesGate = new();

    public static string Load(int playerId)
    {
        string path = OriginPaths.File("notes", $"{playerId}.txt");
        lock (NotesGate)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : ""; }
            catch { return ""; }
        }
    }

    public static void Save(int playerId, string text)
    {
        string path = OriginPaths.File("notes", $"{playerId}.txt");
        lock (NotesGate)
        {
            try { OriginPaths.WriteTextAtomic(path, text ?? "", Encoding.UTF8); }
            catch { }
        }
    }
}

public sealed record SavedScoutFocus(string Id, string Name, string SpecJson, DateTimeOffset CreatedAt);

/// <summary>Persists custom FM27 Recruitment Focus filter definitions offline under %LocalApplicationData%\ShinryoFM27-Origin\scout-focuses.json.</summary>
public sealed class ScoutFocusVault
{
    readonly string _filePath;
    readonly object _gate = new();

    public ScoutFocusVault(string? filePath = null)
    {
        _filePath = filePath ?? OriginPaths.File("scout-focuses.json");
    }

    public IReadOnlyList<SavedScoutFocus> LoadAll()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath)) return [];
            try
            {
                var arr = JsonNode.Parse(File.ReadAllText(_filePath))?["focuses"] as JsonArray ?? [];
                var list = new List<SavedScoutFocus>(arr.Count);
                foreach (var o in arr.OfType<JsonObject>())
                {
                    string id = o["id"]?.GetValue<string>() ?? "";
                    string name = o["name"]?.GetValue<string>() ?? "";
                    string specJson = o["specJson"]?.GetValue<string>() ?? "{}";
                    DateTimeOffset created = o["createdAt"]?.GetValue<string>() is { } ds
                        && DateTimeOffset.TryParse(ds, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
                            ? dto
                            : DateTimeOffset.MinValue;
                    if (id.Length > 0 && name.Length > 0)
                        list.Add(new SavedScoutFocus(id, name, specJson, created));
                }
                return list.OrderByDescending(f => f.CreatedAt).ToArray();
            }
            catch
            {
                OriginPaths.BackupCorruptFile(_filePath);
                return [];
            }
        }
    }

    public string Save(string name, string specJson)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Focus name cannot be empty.");
        lock (_gate)
        {
            var list = LoadAll().ToList();
            string cleanName = name.Trim();
            string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
            list.Insert(0, new SavedScoutFocus(id, cleanName, specJson, DateTimeOffset.UtcNow));
            WriteAll(list);
            return id;
        }
    }

    public bool Delete(string id)
    {
        lock (_gate)
        {
            var list = LoadAll().ToList();
            int removed = list.RemoveAll(f => string.Equals(f.Id, id, StringComparison.Ordinal));
            if (removed == 0) return false;
            WriteAll(list);
            return true;
        }
    }

    void WriteAll(IEnumerable<SavedScoutFocus> focuses)
    {
        var arr = new JsonArray();
        foreach (var f in focuses)
        {
            arr.Add((JsonNode)new JsonObject
            {
                ["id"] = f.Id,
                ["name"] = f.Name,
                ["specJson"] = f.SpecJson,
                ["createdAt"] = f.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            });
        }
        OriginPaths.WriteTextAtomic(_filePath, new JsonObject { ["focuses"] = arr }.ToJsonString(), Encoding.UTF8);
    }
}
