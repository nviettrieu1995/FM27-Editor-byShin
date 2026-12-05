using Avalonia.Threading;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop;

/// <summary>Central application state shared across live world, tabs, Squad Builder, and Tactics Rating.</summary>
public sealed class WorkspaceState : IDisposable
{
    DispatcherTimer? _freezeTimer;
    public bool AutoFreezeEnabled { get; private set; }
    public event Action? FreezeStateChanged;
    public event Action? LedgerMutated;
    public event Action? LiveSessionDisconnected;
    public WorldSnapshot World { get; private set; }
    public Fm27LiveSession? LiveSession { get; private set; }
    public TransactionLedger Ledger { get; } = new();
    public FreezeRegistry Freezes { get; } = new();
    public TacticVault TacticVault { get; } = new();
    public ShortlistVault ShortlistVault { get; } = new();
    public ScoutFocusVault ScoutFocusVault { get; } = new();
    public NewgenDatabaseVault NewgenVault { get; } = new();
    public UserPreferences Preferences { get; } = UserPreferences.Load();

    public string SelectedFormationName { get; set; } = "4-2-3-1";
    public TacticalPresetKind SelectedPreset { get; set; } = TacticalPresetKind.Balanced;
    public TeamMentality SelectedMentality { get; set; } = TeamMentality.Positive;
    public bool OptimizeRolesPerSlot { get; set; }
    public int SelectedClubId { get; set; }
    public int? OpponentClubId { get; set; }
    public Dictionary<int, RoleDefinition> CustomSlotRoles { get; } = [];
    public Dictionary<int, PlayerEntity> PinnedStarters { get; } = [];

    public event Action? WorldReloaded;
    public event Action? TacticsStateChanged;
    public event Action<string, bool>? ToastRequested;

    public void NotifyToast(string message, bool isWarning = false) => ToastRequested?.Invoke(message, isWarning);

    public static WorldSnapshot CreateEmptyLiveReadyWorld() => new()
    {
        SourceLabel = "Waiting for FM27",
        IsLiveProcess = false,
    };

    public WorkspaceState(WorldSnapshot? initial = null)
    {
        World = initial ?? CreateEmptyLiveReadyWorld();
        SelectDefaultClubsFromWorld();
    }

    public ClubEntity? TargetClub => World.Clubs.FirstOrDefault(c => c.Id == SelectedClubId) ?? World.Clubs.FirstOrDefault();
    public ClubEntity? OpponentClub => OpponentClubId is { } id ? World.Clubs.FirstOrDefault(c => c.Id == id) : null;

    public IReadOnlyList<PlayerEntity> SquadOf(ClubEntity? club) =>
        club is null ? [] : World.Players.Where(p => p.ClubId == club.Id).ToArray();

    public IReadOnlyList<ClubEntity> TopClubsForPicker(int maxCount = 250)
    {
        if (World.Clubs.Count <= maxCount) return World.Clubs;

        var selected = new List<ClubEntity>(maxCount);
        var seenIds = new HashSet<int>();
        void AddClub(ClubEntity? c)
        {
            if (c is not null && seenIds.Add(c.Id) && selected.Count < maxCount)
                selected.Add(c);
        }

        AddClub(TargetClub);
        AddClub(OpponentClub);
        foreach (var uc in World.Clubs.Where(c => c.IsUserControlled)) AddClub(uc);
        if (TargetClub is { CompetitionName.Length: > 0 } tc)
        {
            foreach (var lc in World.Clubs.Where(c => string.Equals(c.CompetitionName, tc.CompetitionName, StringComparison.OrdinalIgnoreCase)).OrderByDescending(c => c.Reputation))
                AddClub(lc);
        }
        foreach (var c in World.Clubs.OrderByDescending(c => c.Reputation))
        {
            AddClub(c);
            if (selected.Count >= maxCount) break;
        }
        return selected;
    }

    public bool ApplyLiveWorld(Fm27LiveSession? next, WorldSnapshot world)
    {
        if (next is not null && world.Players.Count == 0 && world.Clubs.Count == 0)
        {
            next.Dispose();
            bool vi = Preferences.Language == UiLanguage.Vietnamese;
            NotifyToast(
                vi ? "FM27 đang ở màn hình chính (0 cầu thủ) — hãy Load Save rồi bấm Tải lại (F5)."
                   : "FM27 is on the main menu (0 players) — load a save first, then press Reload (F5).",
                isWarning: true);
            return false;
        }
        LiveSession?.Dispose();
        LiveSession = next;
        Ledger.Clear();
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        World = world;
        Freezes.RebindToWorld(world, next?.Abi);
        SelectDefaultClubsFromWorld();
        WorldReloaded?.Invoke();
        FreezeStateChanged?.Invoke();
        return true;
    }

    public void SetAutoFreeze(bool enabled)
    {
        AutoFreezeEnabled = enabled;
        if (enabled)
        {
            if (_freezeTimer is null)
            {
                _freezeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                _freezeTimer.Tick += (_, _) =>
                {
                    if (!AutoFreezeEnabled || LiveSession is not { } sess) return;
                    if (!sess.Memory.IsAlive)
                    {
                        DetachDeadLiveSession();
                        return;
                    }
                    int removedBefore = Freezes.LastStaleRemovedCount;
                    Freezes.Enforce(sess.Memory);
                    if (Freezes.LastStaleRemovedCount > removedBefore)
                    {
                        if (Freezes.Entries.Count == 0) AutoFreezeEnabled = false;
                        bool vi = Preferences.Language == UiLanguage.Vietnamese;
                        NotifyToast(
                            vi ? "Một số cầu thủ đóng băng đã bị FM27 giải phóng vùng nhớ — hãy bấm F5 để đồng bộ lại."
                               : "Some frozen player pointers expired in FM27 — press F5 to re-sync.",
                            isWarning: true);
                        FreezeStateChanged?.Invoke();
                    }
                };
            }
            _freezeTimer.Start();
        }
        else
        {
            _freezeTimer?.Stop();
        }
        FreezeStateChanged?.Invoke();
    }

    public void DetachDeadLiveSession()
    {
        AutoFreezeEnabled = false;
        _freezeTimer?.Stop();
        LiveSession?.Dispose();
        LiveSession = null;
        World.IsLiveProcess = false;
        LiveSessionDisconnected?.Invoke();
        FreezeStateChanged?.Invoke();
    }

    public void NotifyFreezeChanged() => FreezeStateChanged?.Invoke();
    public void NotifyLedgerMutated() => LedgerMutated?.Invoke();

    public void LoadLiveWindows()
    {
        var next = Fm27LiveSession.ConnectWindowsLive(autoCalibrate: true);
        var world = next.ReadWorldSnapshot();
        ApplyLiveWorld(next, world);
    }

    static TacticalPresetKind? MapPresetFourCc(string? fourCc) => fourCc?.ToUpperInvariant() switch
    {
        "TNOC" => TacticalPresetKind.ControlPossession,
        "EGEG" => TacticalPresetKind.Gegenpress,
        "IKIT" => TacticalPresetKind.TikiTaka,
        "TREV" => TacticalPresetKind.VerticalTikiTaka,
        "GNIW" => TacticalPresetKind.WingPlay,
        "TUOR" => TacticalPresetKind.RouteOne,
        "IULF" => TacticalPresetKind.FluidCounterAttack,
        "ERID" => TacticalPresetKind.DirectCounterAttack,
        "ETAC" => TacticalPresetKind.Catenaccio,
        "KRAP" => TacticalPresetKind.ParkTheBus,
        "LLUN" => TacticalPresetKind.Balanced,
        _ => null,
    };

    void SelectDefaultClubsFromWorld()
    {
        var userClub = World.Clubs.FirstOrDefault(c => c.IsUserControlled) ?? World.Clubs.FirstOrDefault();
        SelectedClubId = userClub?.Id ?? 0;

        if (!string.IsNullOrWhiteSpace(World.UserActiveFormation))
            SelectedFormationName = World.UserActiveFormation!;
        if (MapPresetFourCc(World.UserActivePresetFourCc) is { } mappedPreset)
            SelectedPreset = mappedPreset;
        if (World.UserActiveMentalityIndex is >= 0 and <= 6 && Enum.IsDefined(typeof(TeamMentality), World.UserActiveMentalityIndex.Value))
            SelectedMentality = (TeamMentality)World.UserActiveMentalityIndex.Value;

        if (World.NextOpponentClubId is { } nextOppId
            && nextOppId != SelectedClubId
            && World.Clubs.Any(c => c.Id == nextOppId))
        {
            OpponentClubId = nextOppId;
        }
        else
        {
            OpponentClubId = World.Clubs
                .Where(c => c.Id != SelectedClubId && userClub is not null && !string.IsNullOrWhiteSpace(userClub.CompetitionName)
                            && string.Equals(c.CompetitionName, userClub.CompetitionName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.Reputation)
                .FirstOrDefault()?.Id
                ?? World.Clubs.FirstOrDefault(c => c.Id != SelectedClubId)?.Id;
        }
    }

    public void NotifyTacticsChanged() => TacticsStateChanged?.Invoke();

    public void SaveAllEdits()
    {
        Ledger.CommitAll(LiveSession?.Memory);
        Freezes.Enforce(LiveSession?.Memory);
    }

    public void Dispose()
    {
        AutoFreezeEnabled = false;
        _freezeTimer?.Stop();
        _freezeTimer = null;
        LiveSession?.Dispose();
        LiveSession = null;
    }
}
