using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Core.Memory;

/// <summary>Thrown when game_plugin.dll is detected in RAM but no local calibrated profile matches its PE build yet.</summary>
public sealed class Fm27ProfileMissingException : InvalidOperationException
{
    public uint PeTimestamp { get; }
    public uint ModuleSize { get; }
    public string SectionSummary { get; }
    public string UserProfilePath { get; }

    public Fm27ProfileMissingException(uint peTimestamp, uint moduleSize, string sectionSummary, string userProfilePath)
        : base($"Detected FM27 module (PE 0x{peTimestamp:X8}, Size 0x{moduleSize:X}). No local calibrated profile found at {userProfilePath}.")
    {
        PeTimestamp = peTimestamp;
        ModuleSize = moduleSize;
        SectionSummary = sectionSummary;
        UserProfilePath = userProfilePath;
    }
}

/// <summary>Clean-room reader & live patcher for FM27 Win64 process memory using <see cref="Fm27BuildCatalog"/>.</summary>
public sealed class Fm27LiveSession : IDisposable
{
    public IMemoryChannel Memory { get; }
    public Fm27BuildCatalog Catalog { get; }
    public Fm27BuildProfile Build { get; }
    public Fm27Win64Abi Abi => Catalog.Abi;

    public Fm27LiveSession(IMemoryChannel memory, Fm27BuildCatalog catalog, Fm27BuildProfile build)
    {
        Memory = memory;
        Catalog = catalog;
        Build = build;
    }

    public static Fm27LiveSession ConnectWindowsLive()
    {
        var catalog = Fm27BuildCatalog.LoadDefault();
        var channel = Win32MemoryChannel.Attach("game_plugin.dll");
        var matched = catalog.Match(channel.PeTimestamp, channel.ModuleSize);
        if (matched is null)
        {
            var sections = Fm27RuntimeScanner.ReadPeSections(channel);
            string secList = string.Join(", ", sections.Select(s => $"{s.Name}@0x{s.VirtualAddress:X}"));
            throw new Fm27ProfileMissingException(channel.PeTimestamp, channel.ModuleSize, secList, Fm27RuntimeScanner.UserProfilePath);
        }
        return new Fm27LiveSession(channel, catalog, matched);
    }

    public WorldSnapshot ReadWorldSnapshot(int maxPlayers = 40000)
    {
        var snapshot = new WorldSnapshot
        {
            GameDate = ReadGameDate(),
            SourceLabel = $"Live FM27 {Build.Build} ({Build.Store})",
            IsLiveProcess = true,
        };

        var clubsByAddr = new Dictionary<ulong, ClubEntity>();
        var rawPlayers = ReadPointerVector(
            Memory.ModuleBase + Build.PlayerListRva,
            Build.PlayerListBeginOffset,
            Build.PlayerListEndOffset,
            maxPlayers);

        int scale = Math.Max(1, Abi.PlayerAttributeScale);
        var nationNames = new Dictionary<ulong, string>();

        foreach (ulong playerAddr in rawPlayers)
        {
            if (playerAddr < 0x10000) continue;
            ulong vtable = Memory.ReadUInt64(playerAddr);
            if (Build.PlayerVtableRvas.Count > 0 && vtable >= Memory.ModuleBase)
            {
                uint vtableRva = (uint)(vtable - Memory.ModuleBase);
                if (!Build.PlayerVtableRvas.Contains(vtableRva))
                    continue;
            }

            int id = Memory.ReadInt32(playerAddr + Abi.PlayerId);
            if (id <= 0) continue;

            string first = ReadNameField(playerAddr + Abi.PlayerFirstName);
            string last = ReadNameField(playerAddr + Abi.PlayerLastName);
            string common = ReadNameField(playerAddr + Abi.PlayerCommonName);
            if (string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(last) && string.IsNullOrWhiteSpace(common))
                continue;

            ulong nationAddr = Memory.ReadUInt64(playerAddr + Abi.PlayerNationPtr);
            string nationName = "";
            int nationId = 0;
            if (nationAddr >= 0x10000)
            {
                nationId = Memory.ReadInt32(nationAddr + Abi.NationId);
                if (!nationNames.TryGetValue(nationAddr, out nationName!))
                {
                    nationName = ReadNameField(nationAddr + Abi.NationName);
                    if (string.IsNullOrWhiteSpace(nationName))
                        nationName = ReadNameField(nationAddr + Abi.NationShortName);
                    nationNames[nationAddr] = nationName;
                }
            }

            ClubEntity? club = ReadPlayerClub(playerAddr, clubsByAddr, nationNames);

            var player = new PlayerEntity
            {
                Address = playerAddr,
                Id = id,
                FirstName = first,
                LastName = last,
                CommonName = string.IsNullOrWhiteSpace(common) ? null : common,
                DateOfBirth = SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(playerAddr + Abi.PlayerDob)),
                HeightCm = Math.Clamp((int)Memory.ReadUInt16(playerAddr + Abi.PlayerHeight), 140, 225),
                NationalityId = nationId,
                NationalityName = nationName,
                ClubId = club?.Id ?? 0,
                ClubName = club?.Name ?? "Free Agent",
                CompetitionName = club?.CompetitionName ?? "",
                Ca = Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCa), (short)1, (short)200),
                Pa = Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerPa), (short)1, (short)200),
                HomeRep = Memory.ReadInt16(playerAddr + Abi.PlayerHomeRep),
                CurrentRep = Memory.ReadInt16(playerAddr + Abi.PlayerCurRep),
                WorldRep = Memory.ReadInt16(playerAddr + Abi.PlayerWorldRep),
                Condition = Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCondition), (short)0, (short)10000),
                MatchSharpness = Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerSharpness), (short)0, (short)10000),
                Jadedness = Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerJadedness), (short)0, (short)10000),
                Morale = Math.Clamp(Memory.ReadByte(playerAddr + Abi.PlayerMorale), (byte)1, (byte)20),
                AskingPriceEur = Math.Max(0, Memory.ReadInt32(playerAddr + Abi.PlayerAskingPrice)),
                Traits = (TraitFlag)Memory.ReadUInt64(playerAddr + Abi.PlayerPreferredMoves),
            };

            foreach (var (attr, off) in Abi.PlayerAttributeOffsets)
            {
                byte raw = Memory.ReadByte(playerAddr + off);
                byte scaled = (byte)Math.Clamp((raw + scale / 2) / scale, 1, 20);
                player.Attributes[(int)attr] = scaled;
            }

            foreach (var (pos, off) in Abi.PlayerPositionOffsets)
                player.Positions[(int)pos] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);

            foreach (var (pt, off) in Abi.PlayerPersonalityOffsets)
                player.Personality[(int)pt] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);

            ulong contractAddr = Memory.ReadUInt64(playerAddr + Abi.PlayerContractPtr);
            if (contractAddr >= 0x10000)
            {
                player.WageWeeklyEur = Math.Max(0, Memory.ReadInt32(contractAddr + Abi.ContractWage));
                player.ContractExpiry = SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(contractAddr + Abi.ContractExpiryDate));
                player.SquadNumber = Memory.ReadByte(contractAddr + Abi.ContractSquadNumber);
            }

            snapshot.Players.Add(player);
        }

        snapshot.Clubs.AddRange(clubsByAddr.Values.OrderByDescending(c => c.Reputation));
        return snapshot;
    }

    public DateOnly ReadGameDate()
    {
        ulong mgr = Memory.ReadUInt64(Memory.ModuleBase + Build.GameDateRva);
        if (mgr < 0x10000) return new DateOnly(2026, 8, 15);
        return SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(mgr + Abi.GameDateOffset));
    }

    public void WritePlayerField(PlayerEntity player, TransactionLedger ledger, Attr attr, byte newValue)
    {
        byte clamped = Math.Clamp(newValue, (byte)1, (byte)20);
        byte oldDisplay = (byte)player.GetAttr(attr);
        player.SetAttr(attr, clamped);
        if (player.Address >= 0x10000 && Abi.PlayerAttributeOffsets.TryGetValue(attr, out uint off))
        {
            byte scale = (byte)Math.Max(1, Abi.PlayerAttributeScale);
            ledger.Record(
                player.Address + off,
                [(byte)Math.Clamp(oldDisplay * scale, 1, 100)],
                [(byte)Math.Clamp(clamped * scale, 1, 100)],
                $"{player.DisplayName}: {attr} -> {clamped}");
        }
    }

    public void WritePlayerAbilities(PlayerEntity player, TransactionLedger ledger, short newCa, short newPa)
    {
        short ca = Math.Clamp(newCa, (short)1, (short)200);
        short pa = Math.Clamp(newPa, (short)1, (short)200);
        if (ca != player.Ca && player.Address >= 0x10000)
            ledger.Record(player.Address + Abi.PlayerCa, TransactionLedger.Int16Bytes(player.Ca), TransactionLedger.Int16Bytes(ca), $"{player.DisplayName}: CA -> {ca}");
        if (pa != player.Pa && player.Address >= 0x10000)
            ledger.Record(player.Address + Abi.PlayerPa, TransactionLedger.Int16Bytes(player.Pa), TransactionLedger.Int16Bytes(pa), $"{player.DisplayName}: PA -> {pa}");
        player.Ca = ca;
        player.Pa = pa;
    }

    public void WritePlayerTraits(PlayerEntity player, TransactionLedger ledger, TraitFlag newTraits)
    {
        if (newTraits != player.Traits && player.Address >= 0x10000)
            ledger.Record(player.Address + Abi.PlayerPreferredMoves, TransactionLedger.UInt64Bytes((ulong)player.Traits), TransactionLedger.UInt64Bytes((ulong)newTraits), $"{player.DisplayName}: Traits updated");
        player.Traits = newTraits;
    }

    ClubEntity? ReadPlayerClub(ulong playerAddr, Dictionary<ulong, ClubEntity> cache, Dictionary<ulong, string> nationNames)
    {
        ulong contractAddr = Memory.ReadUInt64(playerAddr + Abi.PlayerContractPtr);
        ulong clubAddr = 0;
        ulong teamAddr = Memory.ReadUInt64(playerAddr + Abi.PlayerTeamPtr);
        if (contractAddr >= 0x10000)
        {
            ulong cTeam = Memory.ReadUInt64(contractAddr + Abi.ContractTeam);
            if (cTeam >= 0x10000)
            {
                teamAddr = cTeam;
                clubAddr = Memory.ReadUInt64(cTeam + Abi.ContractTeamClub);
            }
        }
        if (clubAddr < 0x10000 && teamAddr >= 0x10000)
            clubAddr = Memory.ReadUInt64(teamAddr + Abi.ContractTeamClub);
        if (clubAddr < 0x10000) return null;

        if (cache.TryGetValue(clubAddr, out var existing))
            return existing;

        int id = Memory.ReadInt32(clubAddr + Abi.ClubId);
        if (id <= 0) return null;

        string name = ReadNameField(clubAddr + Abi.ClubName);
        if (string.IsNullOrWhiteSpace(name))
            name = ReadNameField(clubAddr + Abi.ClubShortName);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        ulong nationAddr = Memory.ReadUInt64(clubAddr + Abi.ClubNationPtr);
        string nationName = "";
        if (nationAddr >= 0x10000 && !nationNames.TryGetValue(nationAddr, out nationName!))
        {
            nationName = ReadNameField(nationAddr + Abi.NationName);
            nationNames[nationAddr] = nationName;
        }

        ulong financePtr = Memory.ReadUInt64(clubAddr + Abi.ClubFinancePtr);
        short rep = teamAddr >= 0x10000 ? Memory.ReadInt16(teamAddr + Abi.TeamReputation) : (short)5000;

        var club = new ClubEntity
        {
            Address = clubAddr,
            Id = id,
            Name = name,
            ShortName = ReadNameField(clubAddr + Abi.ClubShortName),
            NationName = nationName,
            Reputation = Math.Clamp(rep, (short)1, (short)10000),
            BalanceEur = financePtr >= 0x10000 ? Memory.ReadInt32(financePtr + Abi.ClubBalance) : 0,
            TransferBudgetEur = financePtr >= 0x10000 ? Memory.ReadInt32(financePtr + Abi.ClubTransferBudget) : 0,
            WageBudgetWeeklyEur = financePtr >= 0x10000 ? Memory.ReadInt32(financePtr + Abi.ClubWageBudget) : 0,
            WageUsedWeeklyEur = financePtr >= 0x10000 ? Memory.ReadInt32(financePtr + Abi.ClubWageUsed) : 0,
        };
        cache[clubAddr] = club;
        return club;
    }

    string ReadNameField(ulong slotAddress)
    {
        ulong ptr = Memory.ReadUInt64(slotAddress);
        return ptr >= 0x10000 ? SiBinaryCodec.ReadSiString(Memory, ptr) : "";
    }

    IReadOnlyList<ulong> ReadPointerVector(ulong rootSlotAddress, uint beginOffset, uint endOffset, int maxCount)
    {
        ulong vecBase = Memory.ReadUInt64(rootSlotAddress);
        if (vecBase < 0x10000) return [];
        ulong begin = Memory.ReadUInt64(vecBase + beginOffset);
        ulong end = Memory.ReadUInt64(vecBase + endOffset);
        if (begin < 0x10000 || end <= begin) return [];
        ulong byteSpan = end - begin;
        int count = (int)Math.Min((ulong)maxCount, byteSpan / 8UL);
        byte[] raw = new byte[count * 8];
        if (!Memory.TryReadBytes(begin, raw)) return [];
        var list = new ulong[count];
        for (int i = 0; i < count; i++)
            list[i] = BitConverter.ToUInt64(raw, i * 8);
        return list;
    }

    public void Dispose() => Memory.Dispose();
}
