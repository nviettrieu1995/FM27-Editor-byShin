using System.Buffers.Binary;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Core.Domain;

public sealed record MemoryPatch(
    ulong Address,
    byte[] Before,
    byte[] After,
    string Summary,
    DateTimeOffset Timestamp,
    Action? OnUndo = null,
    Action? OnRedo = null);

public sealed record FreezeEntry(int PlayerId, string PlayerName, ulong Address, byte[] Bytes, string FieldLabel);

/// <summary>Tracks all edits with full Undo/Redo support and applies live patches safely when attached.</summary>
public sealed class TransactionLedger
{
    readonly List<MemoryPatch> _pending = [];
    readonly Stack<MemoryPatch> _undoStack = [];
    readonly Stack<MemoryPatch> _redoStack = [];
    readonly object _gate = new();
    int _batchDepth;
    bool _batchDirty;

    public event Action? Changed;

    public int PendingCount { get { lock (_gate) return _pending.Count; } }
    public bool CanUndo { get { lock (_gate) return _undoStack.Count > 0; } }
    public bool CanRedo { get { lock (_gate) return _redoStack.Count > 0; } }
    public IReadOnlyList<MemoryPatch> PendingPatches { get { lock (_gate) return _pending.ToArray(); } }

    public void BeginBatch()
    {
        lock (_gate) _batchDepth++;
    }

    public void EndBatch()
    {
        bool fire = false;
        lock (_gate)
        {
            if (_batchDepth > 0) _batchDepth--;
            if (_batchDepth == 0 && _batchDirty)
            {
                _batchDirty = false;
                fire = true;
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
        Action? onRedo = null)
    {
        if (before.SequenceEqual(after)) return;
        lock (_gate)
        {
            if (address >= 0x10000
                && _pending.Count > 0
                && _undoStack.Count > 0
                && _pending[^1].Address == address
                && ReferenceEquals(_pending[^1], _undoStack.Peek()))
            {
                var prev = _undoStack.Pop();
                _pending.RemoveAt(_pending.Count - 1);
                _redoStack.Clear();
                if (prev.Before.AsSpan().SequenceEqual(after))
                {
                    NotifyChanged();
                    return;
                }
                var merged = new MemoryPatch(address, prev.Before, after.ToArray(), summary, DateTimeOffset.UtcNow, prev.OnUndo, onRedo);
                _pending.Add(merged);
                _undoStack.Push(merged);
                NotifyChanged();
                return;
            }

            var patch = new MemoryPatch(address, before.ToArray(), after.ToArray(), summary, DateTimeOffset.UtcNow, onUndo, onRedo);
            _pending.Add(patch);
            _undoStack.Push(patch);
            _redoStack.Clear();
        }
        NotifyChanged();
    }

    public int CommitAll(IMemoryChannel? liveChannel)
    {
        MemoryPatch[] snapshot;
        lock (_gate)
        {
            snapshot = _pending.ToArray();
            _pending.Clear();
        }
        int applied = 0;
        if (liveChannel is not null)
        {
            foreach (var p in snapshot)
            {
                if (p.Address >= 0x10000 && liveChannel.TryWriteBytes(p.Address, p.After))
                    applied++;
            }
        }
        else
        {
            applied = snapshot.Length;
        }
        Changed?.Invoke();
        return applied;
    }

    public MemoryPatch? Undo(IMemoryChannel? liveChannel)
    {
        MemoryPatch patch;
        bool wasPending;
        lock (_gate)
        {
            if (_undoStack.Count == 0) return null;
            patch = _undoStack.Pop();
            wasPending = _pending.Remove(patch);
            _redoStack.Push(patch);
        }
        if (!wasPending && liveChannel is not null && patch.Address >= 0x10000)
            liveChannel.TryWriteBytes(patch.Address, patch.Before);
        patch.OnUndo?.Invoke();
        NotifyChanged();
        return patch;
    }

    public MemoryPatch? Redo(IMemoryChannel? liveChannel)
    {
        MemoryPatch patch;
        lock (_gate)
        {
            if (_redoStack.Count == 0) return null;
            patch = _redoStack.Pop();
            _undoStack.Push(patch);
            if (liveChannel is null)
                _pending.Add(patch);
        }
        if (liveChannel is not null && patch.Address >= 0x10000)
            liveChannel.TryWriteBytes(patch.Address, patch.After);
        patch.OnRedo?.Invoke();
        NotifyChanged();
        return patch;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _pending.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
        }
        Changed?.Invoke();
    }

    public bool DiscardPending(MemoryPatch target)
    {
        bool removed;
        lock (_gate)
        {
            removed = _pending.Remove(target);
            if (!removed) return false;

            if (_undoStack.Count > 0)
            {
                var remaining = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = remaining.Length - 1; i >= 0; i--)
                {
                    if (!ReferenceEquals(remaining[i], target))
                        _undoStack.Push(remaining[i]);
                }
            }
        }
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
            discarded = _pending.ToArray();
            _pending.Clear();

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

    public IReadOnlyList<FreezeEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

    public void AddOrReplace(FreezeEntry entry)
    {
        lock (_gate)
        {
            _entries.RemoveAll(e => e.PlayerId == entry.PlayerId && e.Address == entry.Address);
            _entries.Add(entry);
        }
    }

    public void Remove(int playerId)
    {
        lock (_gate) _entries.RemoveAll(e => e.PlayerId == playerId);
    }

    public void Clear()
    {
        lock (_gate) _entries.Clear();
    }

    public int Enforce(IMemoryChannel? channel)
    {
        if (channel is null) return 0;
        FreezeEntry[] copy;
        lock (_gate) copy = _entries.ToArray();
        int count = 0;
        foreach (var e in copy)
        {
            if (e.Address >= 0x10000 && channel.TryWriteBytes(e.Address, e.Bytes))
                count++;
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
    public static int ApplyBatch(
        IEnumerable<PlayerEntity> players,
        MassEditActionKind action,
        int parameter = 2,
        Fm27Win64Abi? abi = null,
        TransactionLedger? ledger = null)
    {
        int modified = 0;
        ledger?.BeginBatch();
        try
        {
            foreach (var p in players)
            {
                switch (action)
                {
                case MassEditActionKind.HealAndPeakCondition:
                    p.InjuryName = null;
                    p.InjuryDays = 0;
                    p.IsBanned = false;
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                    {
                        ledger.Record(p.Address + abi.PlayerCondition, TransactionLedger.Int16Bytes(p.Condition), TransactionLedger.Int16Bytes(10000), $"{p.DisplayName}: Condition=100%");
                        ledger.Record(p.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(p.MatchSharpness), TransactionLedger.Int16Bytes(10000), $"{p.DisplayName}: Sharpness=100%");
                        ledger.Record(p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(p.Jadedness), TransactionLedger.Int16Bytes(0), $"{p.DisplayName}: Jadedness=0");
                    }
                    p.Condition = 10000;
                    p.MatchSharpness = 10000;
                    p.Jadedness = 0;
                    modified++;
                    break;

                case MassEditActionKind.MaxMoraleAndFreshness:
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                    {
                        ledger.Record(p.Address + abi.PlayerMorale, [p.Morale], [20], $"{p.DisplayName}: Morale=20");
                        ledger.Record(p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(p.Jadedness), TransactionLedger.Int16Bytes(0), $"{p.DisplayName}: Fresh");
                    }
                    p.Morale = 20;
                    p.Jadedness = 0;
                    modified++;
                    break;

                case MassEditActionKind.MatchCaToPa:
                    short targetCa = Math.Max(p.Ca, p.Pa);
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                        ledger.Record(p.Address + abi.PlayerCa, TransactionLedger.Int16Bytes(p.Ca), TransactionLedger.Int16Bytes(targetCa), $"{p.DisplayName}: CA={targetCa}");
                    p.Ca = targetCa;
                    modified++;
                    break;

                case MassEditActionKind.SetPotentialAbility:
                    short newPa = (short)Math.Clamp(parameter, 1, 200);
                    if (abi is not null && ledger is not null && p.Address >= 0x10000)
                        ledger.Record(p.Address + abi.PlayerPa, TransactionLedger.Int16Bytes(p.Pa), TransactionLedger.Int16Bytes(newPa), $"{p.DisplayName}: PA={newPa}");
                    p.Pa = newPa;
                    modified++;
                    break;

                case MassEditActionKind.BoostAllAttributes:
                    int delta = Math.Clamp(parameter, -19, 19);
                    foreach (Attr a in EnumCatalog.StandardPlayerAttrs)
                    {
                        byte before = (byte)p.GetAttr(a);
                        byte after = (byte)Math.Clamp(before + delta, 1, 20);
                        if (after != before)
                        {
                            p.SetAttr(a, after);
                            if (abi is not null && ledger is not null && p.Address >= 0x10000 && abi.PlayerAttributeOffsets.TryGetValue(a, out uint off))
                            {
                                byte scale = (byte)Math.Max(1, abi.PlayerAttributeScale);
                                ledger.Record(p.Address + off, [(byte)(before * scale)], [(byte)(after * scale)], $"{p.DisplayName}: {a}={after}");
                            }
                        }
                    }
                    modified++;
                    break;

                case MassEditActionKind.ExtendContractsTwoYears:
                    DateOnly oldExp = p.ContractExpiry;
                    DateOnly nextExp = oldExp.AddYears(2);
                    if (abi is not null && ledger is not null && p.ContractAddress >= 0x10000 && abi.ContractExpiryDate > 0)
                    {
                        ledger.Record(
                            p.ContractAddress + abi.ContractExpiryDate,
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(oldExp)),
                            TransactionLedger.UInt32Bytes(SiBinaryCodec.EncodePackedDate(nextExp)),
                            $"{p.DisplayName}: Contract -> {nextExp:dd/MM/yyyy}",
                            onUndo: () => p.ContractExpiry = oldExp,
                            onRedo: () => p.ContractExpiry = nextExp);
                    }
                    p.ContractExpiry = nextExp;
                    modified++;
                    break;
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
