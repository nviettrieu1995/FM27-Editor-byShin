using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop;

/// <summary>Central application state shared across live/sandbox world, tabs, Squad Builder, and Tactics Rating.</summary>
public sealed class WorkspaceState : IDisposable
{
    public WorldSnapshot World { get; private set; }
    public Fm27LiveSession? LiveSession { get; private set; }
    public TransactionLedger Ledger { get; } = new();
    public FreezeRegistry Freezes { get; } = new();
    public TacticVault TacticVault { get; } = new();
    public ShortlistVault ShortlistVault { get; } = new();
    public UserPreferences Preferences { get; } = UserPreferences.Load();

    public string SelectedFormationName { get; set; } = "3-4-3";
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

    public WorkspaceState(WorldSnapshot? initial = null)
    {
        World = initial ?? SandboxWorldGenerator.Create();
        var userClub = World.Clubs.FirstOrDefault(c => c.IsUserControlled) ?? World.Clubs.FirstOrDefault();
        SelectedClubId = userClub?.Id ?? 0;
        OpponentClubId = World.Clubs.FirstOrDefault(c => c.Name.Contains("Man Utd", StringComparison.OrdinalIgnoreCase))?.Id
            ?? World.Clubs.FirstOrDefault(c => c.Id != SelectedClubId)?.Id;
    }

    public ClubEntity? TargetClub => World.Clubs.FirstOrDefault(c => c.Id == SelectedClubId) ?? World.Clubs.FirstOrDefault();
    public ClubEntity? OpponentClub => OpponentClubId is { } id ? World.Clubs.FirstOrDefault(c => c.Id == id) : null;

    public IReadOnlyList<PlayerEntity> SquadOf(ClubEntity? club) =>
        club is null ? World.Players : World.Players.Where(p => p.ClubId == club.Id).ToArray();

    public void LoadLiveWindows()
    {
        var next = Fm27LiveSession.ConnectWindowsLive();
        var world = next.ReadWorldSnapshot();
        LiveSession?.Dispose();
        LiveSession = next;
        Ledger.Clear();
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        World = world;
        SelectedClubId = World.Clubs.FirstOrDefault(c => c.IsUserControlled)?.Id ?? World.Clubs.FirstOrDefault()?.Id ?? 0;
        OpponentClubId = World.Clubs.FirstOrDefault(c => c.Id != SelectedClubId)?.Id;
        WorldReloaded?.Invoke();
    }

    public void LoadSandbox()
    {
        LiveSession?.Dispose();
        LiveSession = null;
        Ledger.Clear();
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        World = SandboxWorldGenerator.Create();
        SelectedClubId = World.Clubs.FirstOrDefault(c => c.IsUserControlled)?.Id ?? World.Clubs.FirstOrDefault()?.Id ?? 0;
        OpponentClubId = World.Clubs.FirstOrDefault(c => c.Name.Contains("Man Utd", StringComparison.OrdinalIgnoreCase))?.Id
            ?? World.Clubs.FirstOrDefault(c => c.Id != SelectedClubId)?.Id;
        WorldReloaded?.Invoke();
    }

    public void NotifyTacticsChanged() => TacticsStateChanged?.Invoke();

    public void SaveAllEdits()
    {
        Ledger.CommitAll(LiveSession?.Memory);
        Freezes.Enforce(LiveSession?.Memory);
    }

    public void Dispose()
    {
        LiveSession?.Dispose();
        LiveSession = null;
    }
}
