using System.Buffers.Binary;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Core.Domain;

public sealed record MemoryTargetGuard(ulong ObjectBase, uint IdOffset, int ExpectedId, ulong ExpectedVtable = 0);

public sealed record MemoryPatch(
    ulong Address,
    byte[] Before,
    byte[] After,
    string Summary,
    DateTimeOffset Timestamp,
    Action? OnUndo = null,
    Action? OnRedo = null,
    bool IsRamBacked = true,
    MemoryTargetGuard? Guard = null,
    int BatchId = 0);

public sealed record FreezeEntry(
    int PlayerId,
    string PlayerName,
    ulong Address,
    byte[] Bytes,
    string FieldLabel,
    string FieldKey = "",
    bool IsRamBacked = true,
    MemoryTargetGuard? Guard = null);

/// <summary>Tracks all edits with full Undo/Redo support and applies live patches safely when attached.</summary>
public sealed class TransactionLedger
{
    readonly List<MemoryPatch> _pending = [];
    readonly HashSet<MemoryPatch> _committedPatches = [];
    readonly Stack<MemoryPatch> _undoStack = [];
    readonly Stack<MemoryPatch> _redoStack = [];
    readonly object _gate = new();
    readonly object _ioGate = new();
    long _mutationEpoch;
    long _clearEpoch;
    int _commitInFlight;
    int _batchDepth;
    bool _batchDirty;
    int _nextBatchId = 1;
    int _activeBatchId;

    public event Action? Changed;

    public int PendingCount { get { lock (_gate) return _pending.Count; } }
    public int LastFailedCommitCount { get; private set; }
    public int LastCommittedRamCount { get; private set; }
    public int LastCommittedSandboxCount { get; private set; }
    public bool CanUndo { get { lock (_gate) return _undoStack.Count > 0; } }
    public bool CanRedo { get { lock (_gate) return _redoStack.Count > 0; } }
    public string? PeekUndoSummary { get { lock (_gate) return _undoStack.Count > 0 ? _undoStack.Peek().Summary : null; } }
    public string? PeekRedoSummary { get { lock (_gate) return _redoStack.Count > 0 ? _redoStack.Peek().Summary : null; } }
    public int UndoStepCount
    {
        get
        {
            lock (_gate)
            {
                int steps = 0;
                int lastBatch = -1;
                foreach (var p in _undoStack)
                {
                    if (p.BatchId > 0 && p.BatchId == lastBatch) continue;
                    steps++;
                    lastBatch = p.BatchId;
                }
                return steps;
            }
        }
    }
    public IReadOnlyList<MemoryPatch> PendingPatches { get { lock (_gate) return _pending.ToArray(); } }

    public static bool ValidateGuard(IMemoryChannel mem, MemoryTargetGuard? guard)
    {
        if (!mem.IsAlive) return false;
        if (guard is null) return true;
        if (guard.ObjectBase < 0x10000) return false;
        if (guard.ExpectedVtable != 0)
        {
            Span<byte> vtBuf = stackalloc byte[8];
            bool ok = mem is PagedMemoryChannel paged
                ? paged.TryReadUncached(guard.ObjectBase, vtBuf)
                : mem.TryReadBytes(guard.ObjectBase, vtBuf);
            if (!ok) return false;
            ulong actualVt = BinaryPrimitives.ReadUInt64LittleEndian(vtBuf);
            if (actualVt != guard.ExpectedVtable && (actualVt & 0x0000_FFFF_FFFF_FFFFUL) != (guard.ExpectedVtable & 0x0000_FFFF_FFFF_FFFFUL))
                return false;
        }
        if (guard.ExpectedId > 0)
        {
            Span<byte> idBuf = stackalloc byte[4];
            bool ok = mem is PagedMemoryChannel paged
                ? paged.TryReadUncached(guard.ObjectBase + guard.IdOffset, idBuf)
                : mem.TryReadBytes(guard.ObjectBase + guard.IdOffset, idBuf);
            if (!ok || BinaryPrimitives.ReadInt32LittleEndian(idBuf) != guard.ExpectedId)
                return false;
        }
        return true;
    }

    public int ActiveBatchId
    {
        get { lock (_gate) return _activeBatchId; }
    }

    public void BeginBatch()
    {
        lock (_gate)
        {
            if (_batchDepth == 0)
                _activeBatchId = _nextBatchId++;
            _batchDepth++;
        }
    }

    public void EndBatch()
    {
        bool fire = false;
        lock (_gate)
        {
            if (_batchDepth > 0) _batchDepth--;
            if (_batchDepth == 0)
            {
                _activeBatchId = 0;
                if (_batchDirty)
                {
                    _batchDirty = false;
                    fire = true;
                }
            }
        }
        if (fire) Changed?.Invoke();
    }

    void NotifyChanged()
    {
        lock (_gate)
        {
            if (_batchDepth > 0)
            {
                _batchDirty = true;
                return;
            }
        }
        Changed?.Invoke();
    }

    public void Record(
        ulong address,
        ReadOnlySpan<byte> before,
        ReadOnlySpan<byte> after,
        string summary,
        Action? onUndo = null,
        Action? onRedo = null,
        bool isRamBacked = true,
        MemoryTargetGuard? guard = null)
    {
        if (before.SequenceEqual(after)) return;
        lock (_gate)
        {
            _mutationEpoch++;
            if (_commitInFlight == 0
                && (!isRamBacked || address >= 0x10000)
                && _pending.Count > 0
                && _undoStack.Count > 0
                && _pending[^1].Address == address
                && _pending[^1].IsRamBacked == isRamBacked
                && _pending[^1].BatchId == _activeBatchId
                && ReferenceEquals(_pending[^1], _undoStack.Peek()))
            {
                var prev = _undoStack.Pop();
                _pending.RemoveAt(_pending.Count - 1);
                _redoStack.Clear();
                if (!prev.Before.AsSpan().SequenceEqual(after))
                {
                    var merged = new MemoryPatch(address, prev.Before, after.ToArray(), summary, DateTimeOffset.UtcNow, prev.OnUndo, onRedo, isRamBacked, guard ?? prev.Guard, _activeBatchId);
                    _pending.Add(merged);
                    _undoStack.Push(merged);
                }
            }
            else
            {
                var patch = new MemoryPatch(address, before.ToArray(), after.ToArray(), summary, DateTimeOffset.UtcNow, onUndo, onRedo, isRamBacked, guard, _activeBatchId);
                _pending.Add(patch);
                _undoStack.Push(patch);
                _redoStack.Clear();
            }
        }
        NotifyChanged();
    }

    public int CommitAll(IMemoryChannel? liveChannel)
    {
        MemoryPatch[] snapshot;
        lock (_gate)
        {
            snapshot = _pending.ToArray();
        }

        return CommitPatchesCore(snapshot, liveChannel, raiseChanged: true);
    }

    public async Task<int> CommitAllAsync(IMemoryChannel? liveChannel)
    {
        MemoryPatch[] snapshot;
        lock (_gate)
        {
            snapshot = _pending.ToArray();
        }

        int applied = await Task.Run(() => CommitPatchesCore(snapshot, liveChannel, raiseChanged: false));
        NotifyChanged();
        return applied;
    }

    /// <summary>Commits only pending patches belonging to the specified <paramref name="batchId"/>, leaving unrelated pending patches untouched.</summary>
    public int CommitBatch(IMemoryChannel? liveChannel, int batchId)
    {
        if (batchId <= 0)
        {
            lock (_gate)
            {
                LastFailedCommitCount = 0;
                LastCommittedRamCount = 0;
                LastCommittedSandboxCount = 0;
            }
            return 0;
        }
        MemoryPatch[] targetBatch;
        lock (_gate)
        {
            targetBatch = _pending.Where(p => p.BatchId == batchId).ToArray();
            if (targetBatch.Length == 0)
            {
                LastFailedCommitCount = 0;
                LastCommittedRamCount = 0;
                LastCommittedSandboxCount = 0;
                return 0;
            }
        }
        return CommitPatchesCore(targetBatch, liveChannel, raiseChanged: true);
    }

    public async Task<int> CommitBatchAsync(IMemoryChannel? liveChannel, int batchId)
    {
        if (batchId <= 0)
        {
            lock (_gate)
            {
                LastFailedCommitCount = 0;
                LastCommittedRamCount = 0;
                LastCommittedSandboxCount = 0;
            }
            return 0;
        }
        MemoryPatch[] targetBatch;
        lock (_gate)
        {
            targetBatch = _pending.Where(p => p.BatchId == batchId).ToArray();
            if (targetBatch.Length == 0)
            {
                LastFailedCommitCount = 0;
                LastCommittedRamCount = 0;
                LastCommittedSandboxCount = 0;
                return 0;
            }
        }
        int applied = await Task.Run(() => CommitPatchesCore(targetBatch, liveChannel, raiseChanged: false));
        NotifyChanged();
        return applied;
    }

    /// <summary>Commits only pending patches belonging to the most recent batch/entry, leaving unrelated pending patches untouched.</summary>
    public int CommitLastBatch(IMemoryChannel? liveChannel)
    {
        MemoryPatch[] targetBatch;
        lock (_gate)
        {
            if (_pending.Count == 0)
            {
                LastFailedCommitCount = 0;
                LastCommittedRamCount = 0;
                LastCommittedSandboxCount = 0;
                return 0;
            }
            var last = _pending[^1];
            int targetBatchId = last.BatchId;
            targetBatch = targetBatchId > 0
                ? _pending.Where(p => p.BatchId == targetBatchId).ToArray()
                : [last];
        }
        return CommitPatchesCore(targetBatch, liveChannel, raiseChanged: true);
    }

    int CommitPatchesCore(MemoryPatch[] targetBatch, IMemoryChannel? liveChannel, bool raiseChanged)
    {
        int applied = 0;
        int ramApplied = 0;
        int sandboxApplied = 0;
        var failed = new List<MemoryPatch>();
        var succeeded = new List<MemoryPatch>(targetBatch.Length);

        lock (_ioGate)
        {
            long startClearEpoch;
            lock (_gate)
            {
                startClearEpoch = _clearEpoch;
                _commitInFlight++;
            }
            try
            {
                foreach (var p in targetBatch)
                {
                    if (!p.IsRamBacked)
                    {
                        applied++;
                        sandboxApplied++;
                        succeeded.Add(p);
                        continue;
                    }
                    if (liveChannel is not null
                        && liveChannel.IsAlive
                        && p.Address >= 0x10000
                        && ValidateGuard(liveChannel, p.Guard)
                        && liveChannel.TryWriteBytes(p.Address, p.After))
                    {
                        byte[] readBack = new byte[p.After.Length];
                        if (liveChannel.TryReadBytes(p.Address, readBack) && readBack.AsSpan().SequenceEqual(p.After))
                        {
                            applied++;
                            ramApplied++;
                            succeeded.Add(p);
                            continue;
                        }
                    }
                    failed.Add(p);
                }

                lock (_gate)
                {
                    // If Clear() ran mid-flight (e.g., world reloaded or edition switched), do not pollute the new ledger state
                    if (_clearEpoch != startClearEpoch)
                        return 0;

                    foreach (var s in succeeded)
                    {
                        if (_pending.Remove(s))
                            _committedPatches.Add(s);
                    }
                    LastFailedCommitCount = failed.Count;
                    LastCommittedRamCount = ramApplied;
                    LastCommittedSandboxCount = sandboxApplied;
                }
            }
            finally
            {
                lock (_gate)
                {
                    if (_commitInFlight > 0) _commitInFlight--;
                }
            }
        }
        if (raiseChanged)
            NotifyChanged();
        return applied;
    }

    public MemoryPatch? Undo(IMemoryChannel? liveChannel)
    {
        var batch = UndoCore(liveChannel);
        if (batch is null || batch.Count == 0) return null;
        foreach (var patch in batch)
            patch.OnUndo?.Invoke();
        NotifyChanged();
        return batch[0];
    }

    public async Task<MemoryPatch?> UndoAsync(IMemoryChannel? liveChannel)
    {
        var batch = await Task.Run(() => UndoCore(liveChannel));
        if (batch is null || batch.Count == 0) return null;
        foreach (var patch in batch)
            patch.OnUndo?.Invoke();
        NotifyChanged();
        return batch[0];
    }

    List<MemoryPatch>? UndoCore(IMemoryChannel? liveChannel)
    {
        lock (_ioGate)
        {
            var batch = new List<(MemoryPatch Patch, bool WasPending)>();
            long startEpoch;
            lock (_gate)
            {
                if (_undoStack.Count == 0) return null;
                startEpoch = _mutationEpoch;
                var arr = _undoStack.ToArray();
                var first = arr[0];
                int batchId = first.BatchId;
                batch.Add((first, _pending.Contains(first)));
                if (batchId > 0)
                {
                    for (int i = 1; i < arr.Length && arr[i].BatchId == batchId; i++)
                        batch.Add((arr[i], _pending.Contains(arr[i])));
                }
            }

            // Refuse to pop/revert committed RAM patches if the live channel is closed/missing or write-back fails
            var committedRamWrites = new List<MemoryPatch>();
            foreach (var (patch, wasPending) in batch)
            {
                if (!wasPending && patch.IsRamBacked)
                {
                    if (liveChannel is null || !liveChannel.IsAlive || patch.Address < 0x10000 || !ValidateGuard(liveChannel, patch.Guard))
                        return null;
                    committedRamWrites.Add(patch);
                }
            }

            var writtenBefore = new List<MemoryPatch>(committedRamWrites.Count);
            foreach (var patch in committedRamWrites)
            {
                if (!liveChannel!.TryWriteBytes(patch.Address, patch.Before))
                {
                    for (int r = writtenBefore.Count - 1; r >= 0; r--)
                        liveChannel.TryWriteBytes(writtenBefore[r].Address, writtenBefore[r].After);
                    return null;
                }
                writtenBefore.Add(patch);
            }

            bool stackMatches = true;
            lock (_gate)
            {
                if (_mutationEpoch != startEpoch || _undoStack.Count < batch.Count)
                {
                    stackMatches = false;
                }
                else
                {
                    var currentTop = _undoStack.ToArray();
                    for (int i = 0; i < batch.Count; i++)
                    {
                        if (!ReferenceEquals(currentTop[i], batch[i].Patch))
                        {
                            stackMatches = false;
                            break;
                        }
                    }
                    if (stackMatches)
                    {
                        for (int i = 0; i < batch.Count && _undoStack.Count > 0; i++)
                        {
                            var p = _undoStack.Pop();
                            _pending.Remove(p);
                            _redoStack.Push(p);
                        }
                    }
                }
            }

            if (!stackMatches)
            {
                // Ledger was concurrently mutated while USB I/O was in flight: roll back RAM writes cleanly
                if (liveChannel is not null && liveChannel.IsAlive)
                {
                    for (int r = writtenBefore.Count - 1; r >= 0; r--)
                        liveChannel.TryWriteBytes(writtenBefore[r].Address, writtenBefore[r].After);
                }
                return null;
            }

            return batch.Select(x => x.Patch).ToList();
        }
    }

    public MemoryPatch? Redo(IMemoryChannel? liveChannel)
    {
        var batch = RedoCore(liveChannel);
        if (batch is null || batch.Count == 0) return null;
        foreach (var patch in batch)
            patch.OnRedo?.Invoke();
        NotifyChanged();
        return batch[0];
    }

    public async Task<MemoryPatch?> RedoAsync(IMemoryChannel? liveChannel)
    {
        var batch = await Task.Run(() => RedoCore(liveChannel));
        if (batch is null || batch.Count == 0) return null;
        foreach (var patch in batch)
            patch.OnRedo?.Invoke();
        NotifyChanged();
        return batch[0];
    }

    List<MemoryPatch>? RedoCore(IMemoryChannel? liveChannel)
    {
        lock (_ioGate)
        {
            var batch = new List<(MemoryPatch Patch, bool WasCommitted)>();
            long startEpoch;
            lock (_gate)
            {
                if (_redoStack.Count == 0) return null;
                startEpoch = _mutationEpoch;
                var arr = _redoStack.ToArray();
                var first = arr[0];
                int batchId = first.BatchId;
                batch.Add((first, _committedPatches.Contains(first)));
                if (batchId > 0)
                {
                    for (int i = 1; i < arr.Length && arr[i].BatchId == batchId; i++)
                        batch.Add((arr[i], _committedPatches.Contains(arr[i])));
                }
            }

            // Fail closed before popping _redoStack or calling OnRedo when committed RAM patches cannot be safely written
            var committedRamWrites = new List<MemoryPatch>();
            foreach (var (patch, wasCommitted) in batch)
            {
                if (wasCommitted && patch.IsRamBacked)
                {
                    if (liveChannel is null || !liveChannel.IsAlive || patch.Address < 0x10000 || !ValidateGuard(liveChannel, patch.Guard))
                        return null;
                    committedRamWrites.Add(patch);
                }
            }

            var writtenAfter = new List<MemoryPatch>(committedRamWrites.Count);
            foreach (var patch in committedRamWrites)
            {
                if (!liveChannel!.TryWriteBytes(patch.Address, patch.After))
                {
                    for (int r = writtenAfter.Count - 1; r >= 0; r--)
                        liveChannel.TryWriteBytes(writtenAfter[r].Address, writtenAfter[r].Before);
                    return null;
                }
                byte[] readBack = new byte[patch.After.Length];
                if (!liveChannel.TryReadBytes(patch.Address, readBack) || !readBack.AsSpan().SequenceEqual(patch.After))
                {
                    liveChannel.TryWriteBytes(patch.Address, patch.Before);
                    for (int r = writtenAfter.Count - 1; r >= 0; r--)
                        liveChannel.TryWriteBytes(writtenAfter[r].Address, writtenAfter[r].Before);
                    return null;
                }
                writtenAfter.Add(patch);
            }

            bool stackMatches = true;
            lock (_gate)
            {
                if (_mutationEpoch != startEpoch || _redoStack.Count < batch.Count)
                {
                    stackMatches = false;
                }
                else
                {
                    var currentTop = _redoStack.ToArray();
                    for (int i = 0; i < batch.Count; i++)
                    {
                        if (!ReferenceEquals(currentTop[i], batch[i].Patch))
                        {
                            stackMatches = false;
                            break;
                        }
                    }
                    if (stackMatches)
                    {
                        for (int i = 0; i < batch.Count && _redoStack.Count > 0; i++)
                        {
                            var p = _redoStack.Pop();
                            _undoStack.Push(p);
                            if (!_committedPatches.Contains(p) && !_pending.Contains(p))
                                _pending.Add(p);
                        }
                    }
                }
            }

            if (!stackMatches)
            {
                if (liveChannel is not null && liveChannel.IsAlive)
                {
                    for (int r = writtenAfter.Count - 1; r >= 0; r--)
                        liveChannel.TryWriteBytes(writtenAfter[r].Address, writtenAfter[r].Before);
                }
                return null;
            }

            return batch.Select(x => x.Patch).ToList();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _mutationEpoch++;
            _clearEpoch++;
            _pending.Clear();
            _committedPatches.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            LastFailedCommitCount = 0;
            LastCommittedRamCount = 0;
            LastCommittedSandboxCount = 0;
        }
        NotifyChanged();
    }

    public bool DiscardPending(MemoryPatch target)
    {
        bool shouldInvokeUndo = true;
        lock (_gate)
        {
            int idx = _pending.IndexOf(target);
            if (idx < 0) return false;
            _mutationEpoch++;

            // If a later pending patch targets the exact same address, rebase that later patch instead of calling OnUndo out of order
            int nextSameIdx = -1;
            for (int i = idx + 1; i < _pending.Count; i++)
            {
                if (_pending[i].Address == target.Address && _pending[i].IsRamBacked == target.IsRamBacked)
                {
                    nextSameIdx = i;
                    break;
                }
            }

            _pending.RemoveAt(idx);
            _redoStack.Clear();
            MemoryPatch? replacement = null;
            MemoryPatch? replacedOrig = null;
            MemoryPatch? removedNoOp = null;
            if (nextSameIdx >= 0)
            {
                replacedOrig = _pending[nextSameIdx - 1];
                if (target.Before.AsSpan().SequenceEqual(replacedOrig.After))
                {
                    removedNoOp = replacedOrig;
                    _pending.RemoveAt(nextSameIdx - 1);
                }
                else
                {
                    replacement = replacedOrig with
                    {
                        Before = (byte[])target.Before.Clone(),
                        OnUndo = target.OnUndo ?? replacedOrig.OnUndo,
                    };
                    _pending[nextSameIdx - 1] = replacement;
                }
                shouldInvokeUndo = false;
            }

            if (_undoStack.Count > 0)
            {
                var remaining = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = remaining.Length - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(remaining[i], target) || (removedNoOp is not null && ReferenceEquals(remaining[i], removedNoOp))) continue;
                    _undoStack.Push(replacedOrig is not null && ReferenceEquals(remaining[i], replacedOrig) && replacement is not null
                        ? replacement
                        : remaining[i]);
                }
            }
        }
        if (shouldInvokeUndo)
            target.OnUndo?.Invoke();
        NotifyChanged();
        return true;
    }

    public int DiscardAllPending()
    {
        MemoryPatch[] discarded;
        lock (_gate)
        {
            if (_pending.Count == 0) return 0;
            _mutationEpoch++;
            discarded = _pending.ToArray();
            _pending.Clear();
            _redoStack.Clear();
            LastFailedCommitCount = 0;

            if (_undoStack.Count > 0)
            {
                var discardedSet = new HashSet<MemoryPatch>(discarded);
                var remaining = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = remaining.Length - 1; i >= 0; i--)
                {
                    if (!discardedSet.Contains(remaining[i]))
                        _undoStack.Push(remaining[i]);
                }
            }
        }
        for (int i = discarded.Length - 1; i >= 0; i--)
            discarded[i].OnUndo?.Invoke();
        NotifyChanged();
        return discarded.Length;
    }

    public static byte[] Int16Bytes(short val)
    {
        var b = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(b, val);
        return b;
    }

    public static byte[] UInt16Bytes(ushort val)
    {
        var b = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(b, val);
        return b;
    }

    public static byte[] Int32Bytes(int val)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, val);
        return b;
    }

    public static byte[] UInt32Bytes(uint val)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, val);
        return b;
    }

    public static byte[] UInt64Bytes(ulong val)
    {
        var b = new byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(b, val);
        return b;
    }

    public static byte[] SingleBytes(float val)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(b, val);
        return b;
    }
}

public sealed class FreezeRegistry
{
    readonly List<FreezeEntry> _entries = [];
    readonly object _gate = new();

    public int LastStaleRemovedCount { get; private set; }
    public IReadOnlyList<FreezeEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

    public void AddOrReplace(FreezeEntry entry)
    {
        lock (_gate)
        {
            _entries.RemoveAll(e => e.PlayerId == entry.PlayerId
                && (!string.IsNullOrEmpty(e.FieldKey) && !string.IsNullOrEmpty(entry.FieldKey)
                    ? e.FieldKey == entry.FieldKey
                    : e.Address == entry.Address));
            _entries.Add(entry);
        }
    }

    public void Remove(int playerId)
    {
        lock (_gate) _entries.RemoveAll(e => e.PlayerId == playerId);
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            LastStaleRemovedCount = 0;
        }
    }

    public int RebindToWorld(WorldSnapshot world, Fm27Win64Abi? abi)
    {
        var byId = new Dictionary<int, PlayerEntity>(world.Players.Count);
        foreach (var p in world.Players)
            byId.TryAdd(p.Id, p);

        lock (_gate)
        {
            if (_entries.Count == 0) return 0;
            var rebound = new List<FreezeEntry>(_entries.Count);
            foreach (var e in _entries)
            {
                if (!byId.TryGetValue(e.PlayerId, out var p)) continue;
                bool live = world.IsLiveProcess && abi is not null && p.Address >= 0x10000;
                uint off = ResolveFieldOffset(e.FieldKey, e.FieldLabel, abi);
                ulong nextAddr = live && off > 0 ? p.Address + off : (ulong)(0x100000L + p.Id);
                bool nextRamBacked = live && off > 0;
                uint relId = ResolvePersonIdOffset(abi);
                MemoryTargetGuard? nextGuard = !nextRamBacked
                    ? null
                    : (p.PersonSubobjectAddress >= 0x10000
                        ? new MemoryTargetGuard(p.PersonSubobjectAddress, relId, p.Id)
                        : (abi!.PlayerId > 0 ? new MemoryTargetGuard(p.Address, abi.PlayerId, p.Id) : null));
                rebound.Add(e with { PlayerName = p.DisplayName, Address = nextAddr, IsRamBacked = nextRamBacked, Guard = nextGuard });
            }
            _entries.Clear();
            _entries.AddRange(rebound);
            LastStaleRemovedCount = 0;
            return rebound.Count;
        }
    }

    public static uint ResolvePersonIdOffset(Fm27Win64Abi? abi, uint baseSubOff = 0x288u)
    {
        if (abi is null) return 0x0Cu;
        if (abi.PersonSubobjectIdOffset > 0) return abi.PersonSubobjectIdOffset;
        if (abi.PlayerId >= baseSubOff && abi.PlayerId - baseSubOff < 0x180u)
            return abi.PlayerId - baseSubOff;
        return 0x0Cu;
    }

    static uint ResolveFieldOffset(string fieldKey, string fieldLabel, Fm27Win64Abi? abi)
    {
        if (abi is null) return 0;
        string key = !string.IsNullOrEmpty(fieldKey) ? fieldKey : fieldLabel;
        if (key.Contains("Sharpness", StringComparison.OrdinalIgnoreCase)) return abi.PlayerSharpness;
        if (key.Contains("Jadedness", StringComparison.OrdinalIgnoreCase)) return abi.PlayerJadedness;
        if (key.Contains("Morale", StringComparison.OrdinalIgnoreCase)) return abi.PlayerMorale;
        if (key.Contains("Condition", StringComparison.OrdinalIgnoreCase)) return abi.PlayerCondition;
        return 0;
    }

    public int Enforce(IMemoryChannel? channel)
    {
        if (channel is null || !channel.IsAlive) return 0;
        FreezeEntry[] copy;
        lock (_gate) copy = _entries.ToArray();
        int count = 0;
        var stale = new List<FreezeEntry>();
        foreach (var e in copy)
        {
            if (!e.IsRamBacked || e.Address < 0x10000) continue;
            if (!channel.IsAlive) break;
            if (!TransactionLedger.ValidateGuard(channel, e.Guard))
            {
                if (!channel.IsAlive) break;
                stale.Add(e);
                continue;
            }
            if (channel.TryWriteBytes(e.Address, e.Bytes))
                count++;
        }
        if (stale.Count > 0)
        {
            lock (_gate)
            {
                foreach (var s in stale) _entries.Remove(s);
                LastStaleRemovedCount += stale.Count;
            }
        }
        return count;
    }
}

public enum MassEditActionKind
{
    HealAndPeakCondition,
    MaxMoraleAndFreshness,
    MatchCaToPa,
    SetPotentialAbility,
    BoostAllAttributes,
    ExtendContractsTwoYears,
}

public static class MassEditEngine
{
    static ulong SyntheticKey(int playerId, uint tag) => ((ulong)(uint)playerId << 16) | tag;

    public static int ApplyBatch(
        IEnumerable<PlayerEntity> players,
        MassEditActionKind action,
        int parameter = 2,
        Fm27Win64Abi? abi = null,
        TransactionLedger? ledger = null,
        bool allowSandboxFallback = true)
    {
        int modified = 0;
        ledger?.BeginBatch();
        try
        {
            foreach (var p in players)
            {
                MemoryTargetGuard? pGuard = null;
                if (abi is not null)
                {
                    if (p.PersonSubobjectAddress >= 0x10000)
                    {
                        uint relId = FreezeRegistry.ResolvePersonIdOffset(abi);
                        pGuard = new MemoryTargetGuard(p.PersonSubobjectAddress, relId, p.Id);
                    }
                    else if (p.Address >= 0x10000 && abi.PlayerId > 0)
                    {
                        pGuard = new MemoryTargetGuard(p.Address, abi.PlayerId, p.Id);
                    }
                }
                switch (action)
                {
                case MassEditActionKind.HealAndPeakCondition:
                {
                    string? oldInjury = p.InjuryName;
                    int oldInjDays = p.InjuryDays;
                    bool oldBanned = p.IsBanned;
                    short oldCond = p.Condition;
                    short oldSharp = p.MatchSharpness;
                    short oldJade = p.Jadedness;

                    bool canCondRam = abi is not null && p.Address >= 0x10000 && abi.PlayerCondition > 0;
                    bool canSharpRam = abi is not null && p.Address >= 0x10000 && abi.PlayerSharpness > 0;
                    bool canJadeRam = abi is not null && p.Address >= 0x10000 && abi.PlayerJadedness > 0;

                    void UndoHeal()
                    {
                        p.InjuryName = oldInjury;
                        p.InjuryDays = oldInjDays;
                        p.IsBanned = oldBanned;
                        p.Condition = oldCond;
                        p.MatchSharpness = oldSharp;
                        p.Jadedness = oldJade;
                    }
                    void RedoHeal()
                    {
                        p.InjuryName = null;
                        p.InjuryDays = 0;
                        p.IsBanned = false;
                        p.Condition = 10000;
                        p.MatchSharpness = 10000;
                        p.Jadedness = 0;
                    }

                    bool anyRamRecorded = false;
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                    {
                        if (abi.PlayerCondition > 0 && oldCond != 10000)
                        {
                            anyRamRecorded = true;
                            p.Condition = 10000;
                            if (allowSandboxFallback)
                            {
                                p.InjuryName = null;
                                p.InjuryDays = 0;
                                p.IsBanned = false;
                            }
                            ledger.Record(p.Address + abi.PlayerCondition, TransactionLedger.Int16Bytes(oldCond), TransactionLedger.Int16Bytes(10000), $"{p.DisplayName}: Condition=100%",
                                onUndo: () => { p.InjuryName = oldInjury; p.InjuryDays = oldInjDays; p.IsBanned = oldBanned; p.Condition = oldCond; },
                                onRedo: () => { if (allowSandboxFallback) { p.InjuryName = null; p.InjuryDays = 0; p.IsBanned = false; } p.Condition = 10000; },
                                guard: pGuard);
                        }
                        if (abi.PlayerSharpness > 0 && oldSharp != 10000)
                        {
                            anyRamRecorded = true;
                            p.MatchSharpness = 10000;
                            ledger.Record(p.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(oldSharp), TransactionLedger.Int16Bytes(10000), $"{p.DisplayName}: Sharpness=100%",
                                onUndo: () => p.MatchSharpness = oldSharp, onRedo: () => p.MatchSharpness = 10000, guard: pGuard);
                        }
                        if (abi.PlayerJadedness > 0 && oldJade != 0)
                        {
                            anyRamRecorded = true;
                            p.Jadedness = 0;
                            ledger.Record(p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(oldJade), TransactionLedger.Int16Bytes(0), $"{p.DisplayName}: Jadedness=0",
                                onUndo: () => p.Jadedness = oldJade, onRedo: () => p.Jadedness = 0, guard: pGuard);
                        }
                    }

                    bool hadHealEffect = allowSandboxFallback
                        ? (oldInjury != null || oldInjDays > 0 || oldBanned || oldCond != 10000 || oldSharp != 10000 || oldJade != 0)
                        : anyRamRecorded;
                    if (allowSandboxFallback)
                    {
                        RedoHeal();
                        if (hadHealEffect && (!anyRamRecorded || ((oldInjury != null || oldInjDays > 0 || oldBanned) && !canCondRam)))
                            ledger?.Record(SyntheticKey(p.Id, 0x01), [0], [1], $"{p.DisplayName}: Heal & 100% Fit", onUndo: UndoHeal, onRedo: RedoHeal, isRamBacked: false);
                    }
                    if (hadHealEffect) modified++;
                    break;
                }

                case MassEditActionKind.MaxMoraleAndFreshness:
                {
                    byte oldMorale = p.Morale;
                    short oldJade = p.Jadedness;
                    bool anyRam = false;
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                    {
                        if (abi.PlayerMorale > 0 && oldMorale != 20)
                        {
                            anyRam = true;
                            p.Morale = 20;
                            ledger.Record(p.Address + abi.PlayerMorale, [oldMorale], [20], $"{p.DisplayName}: Morale=20",
                                onUndo: () => p.Morale = oldMorale, onRedo: () => p.Morale = 20, guard: pGuard);
                        }
                        if (abi.PlayerJadedness > 0 && oldJade != 0)
                        {
                            anyRam = true;
                            p.Jadedness = 0;
                            ledger.Record(p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(oldJade), TransactionLedger.Int16Bytes(0), $"{p.DisplayName}: Fresh",
                                onUndo: () => p.Jadedness = oldJade, onRedo: () => p.Jadedness = 0, guard: pGuard);
                        }
                    }
                    if (allowSandboxFallback)
                    {
                        p.Morale = 20;
                        p.Jadedness = 0;
                        if ((oldMorale != 20 || oldJade != 0) && !anyRam)
                        {
                            ledger?.Record(SyntheticKey(p.Id, 0x02), [0], [1], $"{p.DisplayName}: Max Morale & Fresh",
                                onUndo: () => { p.Morale = oldMorale; p.Jadedness = oldJade; },
                                onRedo: () => { p.Morale = 20; p.Jadedness = 0; },
                                isRamBacked: false);
                        }
                        if (oldMorale != 20 || oldJade != 0) modified++;
                    }
                    else if (anyRam)
                    {
                        modified++;
                    }
                    break;
                }

                case MassEditActionKind.MatchCaToPa:
                {
                    short oldCa = p.Ca;
                    short targetCa = Math.Max(p.Ca, p.Pa);
                    if (targetCa != oldCa)
                    {
                        if (abi is not null && ledger is not null && p.Address >= 0x10000 && abi.PlayerCa > 0)
                        {
                            p.Ca = targetCa;
                            ledger.Record(p.Address + abi.PlayerCa, TransactionLedger.Int16Bytes(oldCa), TransactionLedger.Int16Bytes(targetCa), $"{p.DisplayName}: CA={targetCa}",
                                onUndo: () => p.Ca = oldCa, onRedo: () => p.Ca = targetCa, guard: pGuard);
                            modified++;
                        }
                        else if (allowSandboxFallback)
                        {
                            p.Ca = targetCa;
                            ledger?.Record(SyntheticKey(p.Id, 0x03), [0], [1], $"{p.DisplayName}: CA={targetCa}",
                                onUndo: () => p.Ca = oldCa, onRedo: () => p.Ca = targetCa, isRamBacked: false);
                            modified++;
                        }
                    }
                    break;
                }

                case MassEditActionKind.SetPotentialAbility:
                {
                    short oldPa = p.Pa;
                    short newPa = (short)Math.Clamp(parameter, 1, 200);
                    if (newPa != oldPa)
                    {
                        if (abi is not null && ledger is not null && p.Address >= 0x10000 && abi.PlayerPa > 0)
                        {
                            p.Pa = newPa;
                            ledger.Record(p.Address + abi.PlayerPa, TransactionLedger.Int16Bytes(oldPa), TransactionLedger.Int16Bytes(newPa), $"{p.DisplayName}: PA={newPa}",
                                onUndo: () => p.Pa = oldPa, onRedo: () => p.Pa = newPa, guard: pGuard);
                            modified++;
                        }
                        else if (allowSandboxFallback)
                        {
                            p.Pa = newPa;
                            ledger?.Record(SyntheticKey(p.Id, 0x04), [0], [1], $"{p.DisplayName}: PA={newPa}",
                                onUndo: () => p.Pa = oldPa, onRedo: () => p.Pa = newPa, isRamBacked: false);
                            modified++;
                        }
                    }
                    break;
                }

                case MassEditActionKind.BoostAllAttributes:
                {
                    int delta = Math.Clamp(parameter, -19, 19);
                    byte[] attrSnap = (byte[])p.Attributes.Clone();
                    bool anyChanged = false;
                    bool anyRamRecorded = false;
                    foreach (Attr a in EnumCatalog.StandardPlayerAttrs)
                    {
                        Attr capturedA = a;
                        byte before = (byte)p.GetAttr(a);
                        byte after = (byte)Math.Clamp(before + delta, 1, 20);
                        if (after != before)
                        {
                            uint off = 0;
                            bool canWriteAttr = abi is not null && ledger is not null && p.Address >= 0x10000 && abi.PlayerAttributeOffsets.TryGetValue(a, out off) && off > 0;
                            if (canWriteAttr)
                            {
                                anyChanged = true;
                                anyRamRecorded = true;
                                p.SetAttr(a, after);
                                byte scale = (byte)Math.Max(1, abi!.PlayerAttributeScale);
                                ledger!.Record(p.Address + off,
                                    [(byte)Math.Clamp(before * scale, 1, 100)],
                                    [(byte)Math.Clamp(after * scale, 1, 100)],
                                    $"{p.DisplayName}: {a}={after}",
                                    onUndo: () => p.SetAttr(capturedA, before),
                                    onRedo: () => p.SetAttr(capturedA, after),
                                    guard: pGuard);
                            }
                            else if (allowSandboxFallback)
                            {
                                anyChanged = true;
                                p.SetAttr(a, after);
                            }
                        }
                    }
                    if (allowSandboxFallback && anyChanged && !anyRamRecorded && ledger is not null)
                    {
                        byte[] afterSnap = (byte[])p.Attributes.Clone();
                        ledger.Record(SyntheticKey(p.Id, 0x05), [0], [1], $"{p.DisplayName}: Attributes {delta:+#;-#;0}",
                            onUndo: () => Array.Copy(attrSnap, p.Attributes, p.Attributes.Length),
                            onRedo: () => Array.Copy(afterSnap, p.Attributes, p.Attributes.Length),
                            isRamBacked: false);
                    }
                    if (anyChanged) modified++;
                    break;
                }

                case MassEditActionKind.ExtendContractsTwoYears:
                {
                    DateOnly oldExp = p.ContractExpiry;
                    DateOnly nextExp = oldExp.AddYears(2);
                    if (abi is not null && ledger is not null && p.ContractAddress >= 0x10000 && abi.ContractExpiryDate > 0)
                    {
                        p.ContractExpiry = nextExp;
                        ledger.Record(
                            p.ContractAddress + abi.ContractExpiryDate,
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(oldExp)),
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(nextExp)),
                            $"{p.DisplayName}: Contract -> {nextExp:dd/MM/yyyy}",
                            onUndo: () => p.ContractExpiry = oldExp,
                            onRedo: () => p.ContractExpiry = nextExp,
                            guard: pGuard);
                        modified++;
                    }
                    else if (allowSandboxFallback)
                    {
                        p.ContractExpiry = nextExp;
                        ledger?.Record(SyntheticKey(p.Id, 0x06), [0], [1], $"{p.DisplayName}: Contract -> {nextExp:dd/MM/yyyy}",
                            onUndo: () => p.ContractExpiry = oldExp,
                            onRedo: () => p.ContractExpiry = nextExp,
                            isRamBacked: false);
                        modified++;
                    }
                    break;
                }
            }
        }
        }
        finally
        {
            ledger?.EndBatch();
        }
        return modified;
    }
}
