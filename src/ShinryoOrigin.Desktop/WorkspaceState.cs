using Avalonia.Threading;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop;

public enum TacticAssignmentStatus { Starter, Backup, FormationSlotMatch }

public sealed record ActiveTacticAssignment(
    int SlotIndex,
    FormationSlot Slot,
    RoleDefinition Role,
    TacticAssignmentStatus Status,
    string FormationName,
    TacticalPresetKind Preset,
    TeamMentality Mentality);

/// <summary>Central application state shared across live world, tabs, Squad Builder, and Tactics Rating.</summary>
public sealed class WorkspaceState : IDisposable
{
    DispatcherTimer? _freezeTimer;
    int _freezeEnforceInFlight;
    bool _disposed;
    public bool IsDisposed => _disposed;
    public bool AutoFreezeEnabled { get; private set; }
    public event Action? FreezeStateChanged;
    public event Action? LedgerMutated;
    public event Action? LedgerBusyChanged;
    public event Action? LiveSessionDisconnected;
    public event Action? EditionModeChanged;
    public event Action? ConnectionBusyChanged;
    public event Action? UsbDevicesChanged;
    public WorldSnapshot World { get; private set; }
    public Fm27LiveSession? LiveSession { get; private set; }
    public FmEditionMode EditionMode { get; private set; }
    public bool IsTouchMode => EditionMode == FmEditionMode.Touch;
    public UsbMobileDevice? ActiveUsbDevice { get; private set; }
    public string? ActiveUsbTransport { get; private set; }
    public bool IsTouchSessionWorld { get; private set; }
    public bool IsUsbLiveSession => LiveSession?.Memory is PagedMemoryChannel or GdbRspMemoryChannel or AdbRootMemoryChannel;
    public bool IsConnectingLive { get; private set; }
    public bool IsLedgerBusy { get; private set; }
    public string? DraftUsbHost { get; set; }
    public string? DraftUsbPort { get; set; }
    public string? DraftUsbPid { get; set; }
    public string? DraftUsbModuleBase { get; set; }
    public string? DraftDateAnchor { get; set; }
    public string? SelectedUsbDeviceId { get; set; }
    public IReadOnlyList<UsbMobileDevice> CachedUsbDevices { get; set; } = [];
    public UsbEnvironmentDiagnostics? LastUsbDiagnostics { get; set; }
    public bool IsDisconnectedLiveWorld { get; private set; }

    public void NotifyUsbDevicesChanged() => UsbDevicesChanged?.Invoke();
    public bool IsSandboxMode => !World.IsLiveProcess && !IsDisconnectedLiveWorld && World.Players.Count > 0;
    public bool CanEditSandbox => IsSandboxMode && LiveSession is null;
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
    public bool IsUsingLiveInGameLineup { get; private set; }
    public FmfProbeResult? LoadedFmf { get; private set; }

    // Global 2-Slot Compare Tray
    public PlayerEntity? PinnedCompareA { get; private set; }
    public PlayerEntity? PinnedCompareB { get; private set; }
    public event Action? CompareTrayChanged;

    // Temporary "Test in XI" Tactical What-If Simulation
    public int? SimulatedSlotIndex { get; private set; }
    public PlayerEntity? SimulatedPlayer { get; private set; }
    public PlayerEntity? SimulatedReplacedPlayer { get; private set; }
    public double? SimulatedDeltaOverall { get; private set; }
    PlayerEntity? _preSimPinnedPlayer;
    int? _preSimRemovedTargetSlot;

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
        EditionMode = Preferences.Edition;
        World = initial ?? CreateEmptyLiveReadyWorld();
        SelectDefaultClubsFromWorld();
    }

    public void SetConnectingLive(bool busy)
    {
        if (IsConnectingLive == busy) return;
        IsConnectingLive = busy;
        ConnectionBusyChanged?.Invoke();
    }

    void SetLedgerBusy(bool busy)
    {
        if (IsLedgerBusy == busy) return;
        IsLedgerBusy = busy;
        LedgerBusyChanged?.Invoke();
    }

    public bool IsSessionMismatchedFor(FmEditionMode targetMode) =>
        (LiveSession is not null || IsDisconnectedLiveWorld) &&
        ((targetMode == FmEditionMode.Touch && !IsTouchSessionWorld) ||
         (targetMode == FmEditionMode.Desktop && IsTouchSessionWorld));

    public void SetEditionMode(FmEditionMode mode, bool savePreference = true)
    {
        if (EditionMode == mode) return;
        EditionMode = mode;
        if (savePreference)
        {
            Preferences.Edition = mode;
            Preferences.Save();
        }

        // Prevent a PC/Mac live or disconnected session from masquerading as an FM-Touch USB session (or vice versa)
        if (IsSessionMismatchedFor(mode))
            ResetLiveSessionForEditionSwitch();

        EditionModeChanged?.Invoke();
    }

    public void ResetLiveSessionForEditionSwitch()
    {
        AutoFreezeEnabled = false;
        _freezeTimer?.Stop();
        LiveSession?.Dispose();
        LiveSession = null;
        ActiveUsbDevice = null;
        ActiveUsbTransport = null;
        IsTouchSessionWorld = false;
        IsDisconnectedLiveWorld = false;
        Ledger.Clear();
        Freezes.Clear();
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        PinnedCompareA = null;
        PinnedCompareB = null;
        World = CreateEmptyLiveReadyWorld();
        World.SourceLabel = IsTouchMode ? "Waiting for FM Touch USB" : "Waiting for FM27";
        WorldReloaded?.Invoke();
        FreezeStateChanged?.Invoke();
        CompareTrayChanged?.Invoke();
    }

    public bool ApplyUsbLiveWorld(Fm27LiveSession session, WorldSnapshot world, UsbMobileDevice? device, string transportLabel)
    {
        bool switchedEdition = EditionMode != FmEditionMode.Touch;
        if (switchedEdition)
        {
            EditionMode = FmEditionMode.Touch;
            Preferences.Edition = FmEditionMode.Touch;
            Preferences.Save();
        }
        bool ok = ApplyLiveWorld(session, world, device, transportLabel);
        if (ok && switchedEdition)
            EditionModeChanged?.Invoke();
        return ok;
    }

    public ClubEntity? TargetClub => World.Clubs.FirstOrDefault(c => c.Id == SelectedClubId) ?? World.Clubs.FirstOrDefault();
    public ClubEntity? OpponentClub => OpponentClubId is { } id ? World.Clubs.FirstOrDefault(c => c.Id == id) : null;

    public IReadOnlyList<PlayerEntity> SquadOf(ClubEntity? club) =>
        club is null ? [] : World.Players.Where(p => p.ClubId == club.Id).ToArray();

    public IReadOnlyList<PlayerEntity> EffectiveSquadOf(ClubEntity? club)
    {
        var baseSquad = SquadOf(club);
        if (SimulatedPlayer is { } sim && club is not null && club.Id == SelectedClubId && !baseSquad.Any(p => p.Id == sim.Id))
            return baseSquad.Concat([sim]).ToArray();
        return baseSquad;
    }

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

    public bool ApplyLiveWorld(Fm27LiveSession? next, WorldSnapshot world, UsbMobileDevice? usbDevice = null, string? usbTransport = null)
    {
        if (_disposed)
        {
            if (!ReferenceEquals(LiveSession, next))
                next?.Dispose();
            return false;
        }
        if (next is not null && world.Players.Count == 0 && world.Clubs.Count == 0)
        {
            if (!ReferenceEquals(LiveSession, next))
                next.Dispose();
            bool vi = Preferences.Language == UiLanguage.Vietnamese;
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            bool touchTarget = IsTouchMode || next.Memory is PagedMemoryChannel or GdbRspMemoryChannel or AdbRootMemoryChannel;
            string gameName = touchTarget ? "FM Touch" : "FM27";
            NotifyToast(
                vi ? $"{gameName} đang ở màn hình chính (0 cầu thủ) — hãy Load Save rồi bấm Tải lại ({reloadKey})."
                   : $"{gameName} is on the main menu (0 players) — load a save first, then press Reload ({reloadKey}).",
                isWarning: true);
            return false;
        }
        if (!ReferenceEquals(LiveSession, next))
            LiveSession?.Dispose();
        LiveSession = next;
        bool isUsb = next?.Memory is PagedMemoryChannel or GdbRspMemoryChannel or AdbRootMemoryChannel;
        IsTouchSessionWorld = isUsb;
        if (isUsb)
        {
            ActiveUsbDevice = usbDevice ?? ActiveUsbDevice;
            ActiveUsbTransport = usbTransport ?? ActiveUsbTransport;
        }
        else
        {
            ActiveUsbDevice = null;
            ActiveUsbTransport = null;
        }
        IsDisconnectedLiveWorld = false;
        Ledger.Clear();
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        PinnedCompareA = null;
        PinnedCompareB = null;
        World = world;
        Freezes.RebindToWorld(world, next?.Abi);
        if (next is null || Freezes.Entries.Count == 0)
        {
            SetAutoFreeze(false);
        }
        else if (AutoFreezeEnabled)
        {
            if (isUsb)
            {
                SyncFrozenEntitiesFromRegistry();
                if (_freezeTimer is not null)
                    _freezeTimer.Interval = TimeSpan.FromSeconds(4);
                _ = EnforceFreezesBackgroundAsync(next);
            }
            else
            {
                Freezes.Enforce(next.Memory);
                if (Freezes.Entries.Count == 0)
                    SetAutoFreeze(false);
                else
                    SyncFrozenEntitiesFromRegistry();
            }
        }
        SelectDefaultClubsFromWorld();
        WorldReloaded?.Invoke();
        FreezeStateChanged?.Invoke();
        CompareTrayChanged?.Invoke();
        return true;
    }

    public void SetFormation(string formationName)
    {
        if (string.Equals(SelectedFormationName, formationName, StringComparison.OrdinalIgnoreCase))
            return;
        SelectedFormationName = formationName;
        CustomSlotRoles.Clear();
        PinnedStarters.Clear();
        IsUsingLiveInGameLineup = false;
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        NotifyTacticsChanged();
    }

    public int ApplyLiveInGameLineup(bool notify = true)
    {
        var club = TargetClub;
        if (club is null || !club.IsUserControlled || World.UserActiveLineup.Count < 6)
        {
            IsUsingLiveInGameLineup = false;
            return 0;
        }

        var playerById = new Dictionary<int, PlayerEntity>(World.Players.Count);
        foreach (var pl in World.Players)
            playerById.TryAdd(pl.Id, pl);
        var formation = FormationCatalog.FindOrDefault(SelectedFormationName);
        var mapped = FormationCatalog.MapLiveLineupToFormationSlots(World.UserActiveLineup, playerById, formation);

        PinnedStarters.Clear();
        foreach (var kv in mapped)
            PinnedStarters[kv.Key] = kv.Value;

        IsUsingLiveInGameLineup = mapped.Count >= 6;
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        if (notify)
            NotifyTacticsChanged();
        return mapped.Count;
    }

    public void ClearLiveInGameLineupFlag() => IsUsingLiveInGameLineup = false;

    public void ClearPinnedStartersToAutoBestXi(bool notify = true)
    {
        PinnedStarters.Clear();
        IsUsingLiveInGameLineup = false;
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        if (notify)
            NotifyTacticsChanged();
    }

    public void ApplyLoadedFmf(FmfProbeResult probe)
    {
        LoadedFmf = probe;
        if (probe.Preset is { } p) SelectedPreset = p;
        if (probe.Mentality is { } m) SelectedMentality = m;
        if (probe.FormationName is { } f && !string.Equals(SelectedFormationName, f, StringComparison.OrdinalIgnoreCase))
        {
            SetFormation(f);
            return;
        }
        NotifyTacticsChanged();
    }

    public void ClearLoadedFmf()
    {
        if (LoadedFmf is null) return;
        LoadedFmf = null;
        NotifyTacticsChanged();
    }

    public void SetTargetClub(int clubId)
    {
        SelectedClubId = clubId;
        PinnedStarters.Clear();
        IsUsingLiveInGameLineup = false;
        ExitSimulateInXi(silent: true, restorePreviousPins: false);
        NotifyTacticsChanged();
    }

    public void SetAutoFreeze(bool enabled)
    {
        if (enabled && (IsDisconnectedLiveWorld || (!IsSandboxMode && LiveSession is null)))
            enabled = false;
        AutoFreezeEnabled = enabled;
        if (enabled)
        {
            if (_freezeTimer is null)
            {
                _freezeTimer = new DispatcherTimer { Interval = IsUsbLiveSession ? TimeSpan.FromSeconds(4) : TimeSpan.FromSeconds(2) };
                _freezeTimer.Tick += (_, _) =>
                {
                    if (!AutoFreezeEnabled || LiveSession is not { } sess) return;
                    if (!sess.Memory.IsAlive)
                    {
                        DetachDeadLiveSession();
                        return;
                    }
                    if (IsUsbLiveSession)
                    {
                        _ = EnforceFreezesBackgroundAsync(sess);
                        return;
                    }
                    int removedBefore = Freezes.LastStaleRemovedCount;
                    Freezes.Enforce(sess.Memory);
                    HandlePostFreezeEnforce(sess, removedBefore);
                };
            }
            else
            {
                _freezeTimer.Interval = IsUsbLiveSession ? TimeSpan.FromSeconds(4) : TimeSpan.FromSeconds(2);
            }
            _freezeTimer.Start();
        }
        else
        {
            _freezeTimer?.Stop();
        }
        FreezeStateChanged?.Invoke();
    }

    void HandlePostFreezeEnforce(Fm27LiveSession targetSess, int removedBefore)
    {
        if (!ReferenceEquals(LiveSession, targetSess)) return;
        if (!targetSess.Memory.IsAlive)
        {
            DetachDeadLiveSession();
            return;
        }
        if (Freezes.LastStaleRemovedCount > removedBefore)
        {
            if (Freezes.Entries.Count == 0) SetAutoFreeze(false);
            bool vi = Preferences.Language == UiLanguage.Vietnamese;
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            NotifyToast(
                vi ? $"Một số cầu thủ đóng băng đã bị {(IsTouchMode ? "FM Touch" : "FM27")} giải phóng vùng nhớ — hãy bấm {reloadKey} để đồng bộ lại."
                   : $"Some frozen player pointers expired in {(IsTouchMode ? "FM Touch" : "FM27")} — press {reloadKey} to re-sync.",
                isWarning: true);
            FreezeStateChanged?.Invoke();
        }
    }

    async Task EnforceFreezesBackgroundAsync(Fm27LiveSession targetSess)
    {
        if (Interlocked.CompareExchange(ref _freezeEnforceInFlight, 1, 0) != 0)
            return;
        int removedBefore = Freezes.LastStaleRemovedCount;
        try
        {
            await Task.Run(() => Freezes.Enforce(targetSess.Memory));
        }
        catch
        {
            // Keep UI alive if USB drops mid-tick; IsAlive check below handles disconnect cleanly.
        }
        finally
        {
            Interlocked.Exchange(ref _freezeEnforceInFlight, 0);
        }
        Dispatcher.UIThread.Post(() => HandlePostFreezeEnforce(targetSess, removedBefore));
    }

    public void DetachDeadLiveSession()
    {
        if (LiveSession is not null || World.IsLiveProcess)
            IsDisconnectedLiveWorld = true;
        AutoFreezeEnabled = false;
        _freezeTimer?.Stop();
        LiveSession?.Dispose();
        LiveSession = null;
        ActiveUsbDevice = null;
        ActiveUsbTransport = null;
        World.IsLiveProcess = false;
        LiveSessionDisconnected?.Invoke();
        FreezeStateChanged?.Invoke();
    }

    public (int RamCommitted, int SandboxCommitted, int Failed, bool DisconnectedLive, string Message, bool IsWarning) CommitPendingEditsWithMessage(bool isVi)
    {
        if (IsDisconnectedLiveWorld)
        {
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            return (0, 0, Ledger.PendingCount, true,
                isVi
                    ? $"Đã mất kết nối {(IsTouchMode ? "FM Touch USB" : "FM27")} — hãy bấm {reloadKey} (Tải lại) để kết nối lại trước khi lưu."
                    : $"{(IsTouchMode ? "FM Touch USB" : "FM27")} disconnected — press {reloadKey} (Reload) to reconnect before saving.",
                true);
        }

        int total = Ledger.CommitAll(LiveSession?.Memory);
        if (LiveSession is { } sess)
            Freezes.Enforce(sess.Memory);

        return FormatCommitResult(total, isVi);
    }

    public async Task<(int RamCommitted, int SandboxCommitted, int Failed, bool DisconnectedLive, string Message, bool IsWarning)> CommitPendingEditsWithMessageAsync(bool isVi)
    {
        if (IsDisconnectedLiveWorld)
        {
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            return (0, 0, Ledger.PendingCount, true,
                isVi
                    ? $"Đã mất kết nối {(IsTouchMode ? "FM Touch USB" : "FM27")} — hãy bấm {reloadKey} (Tải lại) để kết nối lại trước khi lưu."
                    : $"{(IsTouchMode ? "FM Touch USB" : "FM27")} disconnected — press {reloadKey} (Reload) to reconnect before saving.",
                true);
        }

        if (!IsUsbLiveSession)
            return CommitPendingEditsWithMessage(isVi);

        if (IsLedgerBusy)
        {
            return (0, 0, 0, false,
                isVi ? "Đang ghi dữ liệu qua cáp USB, vui lòng đợi…" : "USB RAM operation in progress, please wait…",
                false);
        }

        SetLedgerBusy(true);
        try
        {
            var sess = LiveSession;
            int total = await Ledger.CommitAllAsync(sess?.Memory);
            if (sess is not null && ReferenceEquals(LiveSession, sess) && sess.Memory.IsAlive && Freezes.Entries.Count > 0)
                await Task.Run(() => Freezes.Enforce(sess.Memory));
            return FormatCommitResult(total, isVi);
        }
        finally
        {
            SetLedgerBusy(false);
        }
    }

    public async Task<MemoryPatch?> UndoAsync()
    {
        if (!IsUsbLiveSession)
            return Ledger.Undo(LiveSession?.Memory);
        if (IsLedgerBusy)
            return null;
        SetLedgerBusy(true);
        try
        {
            return await Ledger.UndoAsync(LiveSession?.Memory);
        }
        finally
        {
            SetLedgerBusy(false);
        }
    }

    public async Task<MemoryPatch?> RedoAsync()
    {
        if (!IsUsbLiveSession)
            return Ledger.Redo(LiveSession?.Memory);
        if (IsLedgerBusy)
            return null;
        SetLedgerBusy(true);
        try
        {
            return await Ledger.RedoAsync(LiveSession?.Memory);
        }
        finally
        {
            SetLedgerBusy(false);
        }
    }

    public async Task<int> EnforceFreezesAsync()
    {
        if (LiveSession is not { } sess) return 0;
        if (!IsUsbLiveSession)
            return Freezes.Enforce(sess.Memory);
        if (Interlocked.CompareExchange(ref _freezeEnforceInFlight, 1, 0) != 0)
            return 0;
        try
        {
            return await Task.Run(() => Freezes.Enforce(sess.Memory));
        }
        finally
        {
            Interlocked.Exchange(ref _freezeEnforceInFlight, 0);
        }
    }

    public async Task<int> CommitBatchAndEnforceAsync(int batchId)
    {
        if (LiveSession is not { } sess)
            return IsDisconnectedLiveWorld ? 0 : Ledger.CommitBatch(null, batchId);
        if (!IsUsbLiveSession)
        {
            int syncCount = Ledger.CommitBatch(sess.Memory, batchId);
            Freezes.Enforce(sess.Memory);
            return syncCount;
        }
        if (IsLedgerBusy) return 0;
        SetLedgerBusy(true);
        try
        {
            int count = await Ledger.CommitBatchAsync(sess.Memory, batchId);
            if (ReferenceEquals(LiveSession, sess) && sess.Memory.IsAlive && Freezes.Entries.Count > 0)
                await Task.Run(() => Freezes.Enforce(sess.Memory));
            return count;
        }
        finally
        {
            SetLedgerBusy(false);
        }
    }

    (int RamCommitted, int SandboxCommitted, int Failed, bool DisconnectedLive, string Message, bool IsWarning) FormatCommitResult(int total, bool isVi)
    {
        int ram = Ledger.LastCommittedRamCount;
        int sbx = Ledger.LastCommittedSandboxCount;
        int failed = Ledger.LastFailedCommitCount;
        string gameName = IsTouchMode ? "FM Touch" : "FM27";

        if (failed > 0)
        {
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            return (ram, sbx, failed, false,
                isVi
                    ? $"Đã ghi RAM {ram} mục, THẤT BẠI {failed} mục (vùng nhớ {gameName} đã đổi hoặc game vừa tắt) — hãy bấm {reloadKey}."
                    : $"Committed {ram} RAM patch(es), FAILED {failed} (stale pointer or {gameName} closed) — press {reloadKey}.",
                true);
        }

        if (total == 0)
        {
            return (0, 0, 0, false,
                isVi ? "Không có thay đổi nào đang chờ lưu." : "No pending edits to save.",
                false);
        }

        if (IsSandboxMode)
        {
            return (ram, sbx, 0, false,
                isVi
                    ? $"Đã lưu thử {sbx} thay đổi trên Sandbox (KHÔNG ghi vào {gameName})."
                    : $"Saved {sbx} demo edit(s) in Sandbox only (NOT written to {gameName}).",
                false);
        }

        if (ram == 0 && sbx > 0)
        {
            return (0, sbx, 0, false,
                isVi
                    ? $"Không ghi được byte nào xuống RAM {gameName} ({sbx} thay đổi chỉ nằm tạm trên giao diện — thiếu địa chỉ bộ nhớ {gameName})."
                    : $"0 live RAM bytes written ({sbx} UI-only entry/entries lacked live {gameName} memory addresses).",
                true);
        }

        string skippedNote = sbx > 0
            ? (isVi ? $" ({sbx} mục không có địa chỉ RAM đã bị bỏ qua)." : $" ({sbx} unmapped non-RAM item(s) skipped).")
            : "";

        return (ram, sbx, 0, false,
            (isVi
                ? $"Đã ghi & xác minh {ram} thay đổi vào RAM {gameName} — chuyển màn hình trong game để thấy cập nhật (KHÔNG Load lại save)."
                : $"Verified {ram} live RAM edit(s) in {gameName} — switch screen in-game to refresh (do NOT reload save).") + skippedNote,
            false);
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

        if (ApplyLiveInGameLineup(notify: false) == 0)
        {
            PinnedStarters.Clear();
            IsUsingLiveInGameLineup = false;
        }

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

    public void PinForCompare(PlayerEntity player, bool forceSlotB = false)
    {
        if (forceSlotB)
        {
            PinnedCompareB = player;
            if (PinnedCompareA?.Id == player.Id)
                PinnedCompareA = null;
        }
        else if (PinnedCompareA is null || PinnedCompareA.Id == player.Id)
        {
            PinnedCompareA = player;
        }
        else if (PinnedCompareB is null || PinnedCompareB.Id == player.Id)
        {
            PinnedCompareB = player;
        }
        else
        {
            PinnedCompareA = PinnedCompareB;
            PinnedCompareB = player;
        }
        CompareTrayChanged?.Invoke();
    }

    public void ClearComparePins()
    {
        PinnedCompareA = null;
        PinnedCompareB = null;
        CompareTrayChanged?.Invoke();
    }

    public (bool Ok, int SlotIndex, double DeltaOverall, string SlotLabel) StartSimulateInXi(PlayerEntity target)
    {
        ExitSimulateInXi(silent: true);
        var club = TargetClub;
        if (club is null)
            return (false, 0, 0, "");

        var formation = FormationCatalog.FindOrDefault(SelectedFormationName);
        var baseSquad = SquadOf(club);
        var baseSum = TacticsEngine.EvaluateSquad(
            baseSquad, formation, SelectedPreset, SelectedMentality, OptimizeRolesPerSlot, CustomSlotRoles, PinnedStarters);

        int bestSlotIdx = 0;
        double bestKey = double.NegativeInfinity;
        for (int i = 0; i < formation.Slots.Count; i++)
        {
            var pick = baseSum.Picks[i];
            int fam = target.GetPos(pick.Slot.Position);
            RoleDefinition evalRole = OptimizeRolesPerSlot && !CustomSlotRoles.ContainsKey(i)
                ? RoleEvaluator.BestRoleForSlot(target, pick.Slot.Position)
                : pick.Role;
            double score = RoleEvaluator.ScoreForSlot(target, pick.Slot.Position, evalRole);
            double gain = score - pick.StarterScore;
            double rankKey = (fam >= 13 ? 1000.0 : fam * 10.0) + gain + score * 0.25;
            if (rankKey > bestKey)
            {
                bestKey = rankKey;
                bestSlotIdx = i;
            }
        }

        _preSimRemovedTargetSlot = null;
        foreach (var kv in PinnedStarters.ToArray())
        {
            if (kv.Key != bestSlotIdx && kv.Value.Id == target.Id)
            {
                _preSimRemovedTargetSlot = kv.Key;
                PinnedStarters.Remove(kv.Key);
                break;
            }
        }

        _preSimPinnedPlayer = PinnedStarters.TryGetValue(bestSlotIdx, out var existingPin) ? existingPin : null;
        SimulatedSlotIndex = bestSlotIdx;
        SimulatedPlayer = target;
        SimulatedReplacedPlayer = baseSum.Picks[bestSlotIdx].Starter;
        PinnedStarters[bestSlotIdx] = target;

        var simSquad = EffectiveSquadOf(club);
        var simSum = TacticsEngine.EvaluateSquad(
            simSquad, formation, SelectedPreset, SelectedMentality, OptimizeRolesPerSlot, CustomSlotRoles, PinnedStarters);

        double delta = simSum.OverallScore - baseSum.OverallScore;
        SimulatedDeltaOverall = delta;
        NotifyTacticsChanged();
        return (true, bestSlotIdx, delta, formation.Slots[bestSlotIdx].Label);
    }

    public void ExitSimulateInXi(bool silent = false, bool restorePreviousPins = true)
    {
        bool hadSim = SimulatedPlayer is not null || SimulatedSlotIndex is not null;
        var simPlayer = SimulatedPlayer;
        if (restorePreviousPins)
        {
            if (SimulatedSlotIndex is { } idx)
            {
                if (_preSimPinnedPlayer is { } prev)
                    PinnedStarters[idx] = prev;
                else
                    PinnedStarters.Remove(idx);
            }
            if (_preSimRemovedTargetSlot is { } oldSlot && simPlayer is not null && !PinnedStarters.ContainsKey(oldSlot))
                PinnedStarters[oldSlot] = simPlayer;
        }
        SimulatedSlotIndex = null;
        SimulatedPlayer = null;
        SimulatedReplacedPlayer = null;
        SimulatedDeltaOverall = null;
        _preSimPinnedPlayer = null;
        _preSimRemovedTargetSlot = null;
        if (!silent && hadSim)
            NotifyTacticsChanged();
    }

    /// <summary>Resolves the player's actual slot &amp; role in the active team tactics (Starter, Backup, or best formation match).</summary>
    public ActiveTacticAssignment? ResolveActiveTacticAssignment(PlayerEntity player)
    {
        var club = TargetClub;
        var formation = FormationCatalog.FindOrDefault(SelectedFormationName);
        if (club is null || formation.Slots.Count == 0)
            return null;

        var squad = EffectiveSquadOf(club);
        if (squad.Count == 0)
            return null;

        var sum = TacticsEngine.EvaluateSquad(
            squad, formation, SelectedPreset, SelectedMentality, OptimizeRolesPerSlot, CustomSlotRoles, PinnedStarters);

        for (int i = 0; i < sum.Picks.Count; i++)
        {
            var pk = sum.Picks[i];
            if (pk.Starter?.Id == player.Id)
                return new ActiveTacticAssignment(i, pk.Slot, pk.Role, TacticAssignmentStatus.Starter, formation.Name, SelectedPreset, SelectedMentality);
        }

        for (int i = 0; i < sum.Picks.Count; i++)
        {
            var pk = sum.Picks[i];
            if (pk.Backup?.Id == player.Id)
                return new ActiveTacticAssignment(i, pk.Slot, pk.Role, TacticAssignmentStatus.Backup, formation.Name, SelectedPreset, SelectedMentality);
        }

        int bestIdx = -1;
        double bestScore = double.NegativeInfinity;
        for (int i = 0; i < sum.Picks.Count; i++)
        {
            var pk = sum.Picks[i];
            if (player.GetPos(pk.Slot.Position) < 14) continue;
            double sc = RoleEvaluator.ScoreForSlot(player, pk.Slot.Position, pk.Role);
            if (sc > bestScore)
            {
                bestScore = sc;
                bestIdx = i;
            }
        }

        if (bestIdx >= 0)
        {
            var pk = sum.Picks[bestIdx];
            return new ActiveTacticAssignment(bestIdx, pk.Slot, pk.Role, TacticAssignmentStatus.FormationSlotMatch, formation.Name, SelectedPreset, SelectedMentality);
        }

        return null;
    }

    public (int Modified, int Frozen) ApplyMatchdayReadyTop18(bool alsoFreeze = false)
    {
        var result = PrepareMatchdayReadyTop18(alsoFreeze, out int matchdayBatchId);
        if (alsoFreeze && result.Frozen > 0)
        {
            if (LiveSession is { } sess)
            {
                Ledger.CommitBatch(sess.Memory, matchdayBatchId);
                Freezes.Enforce(sess.Memory);
            }
            SetAutoFreeze(true);
        }
        NotifyTacticsChanged();
        NotifyLedgerMutated();
        if (alsoFreeze)
            NotifyFreezeChanged();
        return result;
    }

    public async Task<(int Modified, int Frozen)> ApplyMatchdayReadyTop18Async(bool alsoFreeze = false)
    {
        if (!IsUsbLiveSession)
            return ApplyMatchdayReadyTop18(alsoFreeze);

        var result = PrepareMatchdayReadyTop18(alsoFreeze, out int matchdayBatchId);
        if (alsoFreeze && result.Frozen > 0)
        {
            await CommitBatchAndEnforceAsync(matchdayBatchId);
            SetAutoFreeze(true);
        }
        NotifyTacticsChanged();
        NotifyLedgerMutated();
        if (alsoFreeze)
            NotifyFreezeChanged();
        return result;
    }

    (int Modified, int Frozen) PrepareMatchdayReadyTop18(bool alsoFreeze, out int matchdayBatchId)
    {
        matchdayBatchId = 0;
        if (IsDisconnectedLiveWorld) return (0, 0);
        var club = TargetClub;
        var squad = SquadOf(club);
        if (squad.Count == 0) return (0, 0);

        var formation = FormationCatalog.FindOrDefault(SelectedFormationName);
        var sum = TacticsEngine.EvaluateSquad(
            squad, formation, SelectedPreset, SelectedMentality, OptimizeRolesPerSlot, CustomSlotRoles, PinnedStarters);

        var pickedIds = new HashSet<int>();
        var top18 = new List<PlayerEntity>(18);
        foreach (var pk in sum.Picks)
        {
            if (pk.Starter is { } st && pickedIds.Add(st.Id))
                top18.Add(st);
        }
        foreach (var bench in squad.OrderByDescending(p => p.Ca))
        {
            if (top18.Count >= 18) break;
            if (pickedIds.Add(bench.Id))
                top18.Add(bench);
        }
        if (top18.Count == 0) return (0, 0);

        Ledger.BeginBatch();
        matchdayBatchId = Ledger.ActiveBatchId;
        int modifiedCount = 0;
        try
        {
            int c1 = MassEditEngine.ApplyBatch(top18, MassEditActionKind.HealAndPeakCondition, 0, LiveSession?.Abi, Ledger, allowSandboxFallback: CanEditSandbox);
            int c2 = MassEditEngine.ApplyBatch(top18, MassEditActionKind.MaxMoraleAndFreshness, 0, LiveSession?.Abi, Ledger, allowSandboxFallback: CanEditSandbox);
            modifiedCount = Math.Clamp(Math.Max(c1, c2), 0, top18.Count);
        }
        finally
        {
            Ledger.EndBatch();
        }

        int frozen = 0;
        if (alsoFreeze)
        {
            var abi = LiveSession?.Abi;
            uint relId = LiveSession is { } ls
                ? FreezeRegistry.ResolvePersonIdOffset(ls.Abi, ls.Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min() ?? 0x288u)
                : FreezeRegistry.ResolvePersonIdOffset(abi);
            foreach (var p in top18)
            {
                bool canCondRam = World.IsLiveProcess && p.Address >= 0x10000 && abi is not null && abi.PlayerCondition > 0;
                if (!canCondRam && !CanEditSandbox) continue;

                var guard = abi is not null
                    ? (p.PersonSubobjectAddress >= 0x10000
                        ? new MemoryTargetGuard(p.PersonSubobjectAddress, relId, p.Id)
                        : (p.Address >= 0x10000 && abi.PlayerId > 0 ? new MemoryTargetGuard(p.Address, abi.PlayerId, p.Id) : null))
                    : null;
                ulong condAddr = canCondRam ? p.Address + abi!.PlayerCondition : (ulong)(0x100000L + p.Id);
                Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, condAddr, TransactionLedger.Int16Bytes(10000), "100% Fitness", "Condition", canCondRam, guard));
                if (World.IsLiveProcess && p.Address >= 0x10000 && abi is not null)
                {
                    if (abi.PlayerSharpness > 0)
                        Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(10000), "100% Sharpness", "Sharpness", true, guard));
                    if (abi.PlayerJadedness > 0)
                        Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(0), "0 Jadedness", "Jadedness", true, guard));
                }
                frozen++;
            }
        }
        return (Math.Max(modifiedCount, frozen), frozen);
    }

    void SyncFrozenEntitiesFromRegistry()
    {
        if (Freezes.Entries.Count == 0) return;
        var byId = new Dictionary<int, PlayerEntity>(World.Players.Count);
        foreach (var pl in World.Players)
            byId.TryAdd(pl.Id, pl);
        foreach (var e in Freezes.Entries)
        {
            if (!e.IsRamBacked || !byId.TryGetValue(e.PlayerId, out var p)) continue;
            if (string.Equals(e.FieldKey, "Condition", StringComparison.OrdinalIgnoreCase))
                p.Condition = 10000;
            else if (string.Equals(e.FieldKey, "Sharpness", StringComparison.OrdinalIgnoreCase))
                p.MatchSharpness = 10000;
            else if (string.Equals(e.FieldKey, "Jadedness", StringComparison.OrdinalIgnoreCase))
                p.Jadedness = 0;
        }
    }

    public void SaveAllEdits()
    {
        Ledger.CommitAll(LiveSession?.Memory);
        Freezes.Enforce(LiveSession?.Memory);
    }

    public void Dispose()
    {
        _disposed = true;
        AutoFreezeEnabled = false;
        _freezeTimer?.Stop();
        _freezeTimer = null;
        LiveSession?.Dispose();
        LiveSession = null;
    }
}
