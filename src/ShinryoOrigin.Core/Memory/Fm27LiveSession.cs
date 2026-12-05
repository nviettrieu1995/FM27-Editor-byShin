using System.Buffers.Binary;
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

    public static Fm27LiveSession ConnectWindowsLive(bool autoCalibrate = true)
    {
        var catalog = Fm27BuildCatalog.LoadDefault();
        var channel = Win32MemoryChannel.Attach("game_plugin.dll");
        try
        {
            var matched = catalog.Match(channel.PeTimestamp, channel.ModuleSize);
            bool needsCalibration = matched is null ||
                                    (matched.PersonTableRva == 0 && matched.PlayerListRva == 0) ||
                                    (matched.PersonTableRva != 0 && catalog.Abi.PlayerCa == 0);

            if (needsCalibration && autoCalibrate)
            {
                var (calCatalog, calProfile, _) = Fm27AutoCalibrator.AutoCalibrateAndSave(channel);
                if (calProfile.PersonTableRva != 0 && calCatalog.Abi.PlayerCa > 0)
                {
                    catalog = calCatalog;
                    matched = calProfile;
                }
                else
                {
                    matched = null;
                }
            }

            if (matched is null)
            {
                var sections = Fm27RuntimeScanner.ReadPeSections(channel);
                string secList = string.Join(", ", sections.Select(s => $"{s.Name}@0x{s.VirtualAddress:X}"));
                throw new Fm27ProfileMissingException(channel.PeTimestamp, channel.ModuleSize, secList, Fm27RuntimeScanner.UserProfilePath);
            }

            return new Fm27LiveSession(channel, catalog, matched);
        }
        catch
        {
            channel.Dispose();
            throw;
        }
    }

    public WorldSnapshot ReadWorldSnapshot(int maxPlayers = 50000)
    {
        if (Build.PersonTableRva != 0 && Build.PlayerSubobjectOffsets is { Count: > 0 })
            return ReadDatabaseTableWorldSnapshot(maxPlayers);

        return ReadLegacyVectorWorldSnapshot(maxPlayers);
    }

    WorldSnapshot ReadDatabaseTableWorldSnapshot(int maxPlayers)
    {
        var snapshot = new WorldSnapshot
        {
            GameDate = ReadGameDate(),
            SourceLabel = $"Live FM27 {Build.Build} (PE 0x{Build.PeTimestamp:X8})",
            IsLiveProcess = true,
        };

        var directStrCache = new Dictionary<ulong, string>(16384);
        var nameEntryCache = new Dictionary<ulong, string>(32768);
        string ReadStrAt(ulong ptr)
        {
            if (ptr < 0x1_0000_0000UL || ptr > 0x7FFF_FFFF_FFFFUL) return "";
            if (directStrCache.TryGetValue(ptr, out string? cached)) return cached;
            string s = SiBinaryCodec.ReadSiString(Memory, ptr);
            directStrCache[ptr] = s;
            return s;
        }
        string ReadNameAt(ulong ptr)
        {
            if (ptr < 0x1_0000_0000UL || ptr > 0x7FFF_FFFF_FFFFUL) return "";
            if (nameEntryCache.TryGetValue(ptr, out string? cached)) return cached;
            string s = SiBinaryCodec.ReadSiNameField(Memory, ptr);
            nameEntryCache[ptr] = s;
            return s;
        }

        uint vecOff = Build.TableVectorPtrOffset > 0 ? Build.TableVectorPtrOffset : 0x80u;
        var nationMap = ReadNationsTable(vecOff, ReadStrAt, snapshot.Nations);
        var compMap = ReadCompetitionsTable(vecOff, nationMap, ReadStrAt, snapshot.Competitions);
        var stadiumMap = ReadStadiumsTable(vecOff, ReadStrAt);
        var clubMap = ReadClubsTable(vecOff, nationMap, stadiumMap, ReadStrAt);
        var teamMap = ReadTeamsTable(vecOff, clubMap, compMap, stadiumMap);

        var playerSubOffs = Build.PlayerSubobjectOffsets!;
        uint basePlayerSubOff = playerSubOffs.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min();
        uint relId = Abi.PersonSubobjectIdOffset > 0 ? Abi.PersonSubobjectIdOffset : SafeRel(Abi.PlayerId, basePlayerSubOff, 0x0Cu);
        uint relFn = SafeRel(Abi.PlayerFirstName, basePlayerSubOff, 0x50u);
        uint relLn = SafeRel(Abi.PlayerLastName, basePlayerSubOff, 0x58u);
        uint relCn = SafeRel(Abi.PlayerCommonName, basePlayerSubOff, 0x60u);
        uint relNat = SafeRel(Abi.PlayerNationPtr, basePlayerSubOff, 0x68u);
        uint relDob = SafeRel(Abi.PlayerDob, basePlayerSubOff, 0x88u);
        uint relContract = SafeRel(Abi.PlayerContractPtr, basePlayerSubOff, 0xA8u);
        uint relClub = SafeRel(Abi.PlayerClubPtr, basePlayerSubOff, 0x108u);

        int scale = Math.Max(1, Abi.PlayerAttributeScale);
        var rawPersons = ReadDatabaseTablePointers(Build.PersonTableRva, vecOff, 250000);
        var clubWageTotals = new Dictionary<int, long>(4096);
        var clubPlayerCounts = new Dictionary<int, int>(4096);
        var contractBuf = new byte[0x80];
        var vtableBuf = new byte[8];

        foreach (ulong personSubAddr in rawPersons)
        {
            if (personSubAddr < 0x1_0000_0000UL || personSubAddr > 0x7FFF_FFFF_FFFFUL) continue;
            if (!Memory.TryReadBytes(personSubAddr, vtableBuf)) continue;
            ulong vt = BinaryPrimitives.ReadUInt64LittleEndian(vtableBuf);
            if (vt < Memory.ModuleBase || vt >= Memory.ModuleBase + Memory.ModuleSize) continue;
            uint vtRva = (uint)(vt - Memory.ModuleBase);

            // Detect user-controlled human manager club
            if (Build.HumanVtableRva != 0 && vtRva == Build.HumanVtableRva)
            {
                MarkUserControlledClub(personSubAddr, relContract, relClub, clubMap, teamMap);
                continue;
            }

            if (playerSubOffs.TryGetValue(vtRva, out uint itemSubOff) && itemSubOff > 0)
            {
                if (snapshot.Players.Count >= maxPlayers) continue;
                ulong playerBase = personSubAddr - itemSubOff;
                byte[] buf = new byte[itemSubOff + 0x120u];
                if (!Memory.TryReadBytes(playerBase, buf)) continue;

                int subStart = (int)itemSubOff;
                int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(subStart + (int)relId, 4));
                if (id <= 0) continue;

                string fn = ReadNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relFn, 8)));
                string ln = ReadNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relLn, 8)));
                string cn = ReadNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relCn, 8)));
                if (string.IsNullOrWhiteSpace(fn) && string.IsNullOrWhiteSpace(ln) && string.IsNullOrWhiteSpace(cn))
                    continue;

                ulong natAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relNat, 8));
                nationMap.TryGetValue(natAddr, out var nation);

                ulong contractAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relContract, 8));
                int wage = 0;
                DateOnly expiry = new(2028, 6, 30);
                byte squadNum = 0;
                ClubEntity? club = null;
                string compName = "";

                if (contractAddr >= 0x1_0000_0000UL && Memory.TryReadBytes(contractAddr, contractBuf))
                {
                    if (Abi.ContractWage > 0 && Abi.ContractWage + 4 <= (uint)contractBuf.Length)
                        wage = Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(contractBuf.AsSpan((int)Abi.ContractWage, 4)));
                    if (Abi.ContractExpiryDate > 0 && Abi.ContractExpiryDate + 4 <= (uint)contractBuf.Length)
                        expiry = SiBinaryCodec.DecodePackedDate(BinaryPrimitives.ReadUInt32LittleEndian(contractBuf.AsSpan((int)Abi.ContractExpiryDate, 4)));
                    if (Abi.ContractSquadNumber > 0 && Abi.ContractSquadNumber < (uint)contractBuf.Length)
                        squadNum = contractBuf[Abi.ContractSquadNumber];
                    if (Abi.ContractTeam > 0 && Abi.ContractTeam + 8 <= (uint)contractBuf.Length)
                    {
                        ulong teamAddr = BinaryPrimitives.ReadUInt64LittleEndian(contractBuf.AsSpan((int)Abi.ContractTeam, 8));
                        if (teamMap.TryGetValue(teamAddr, out var tInfo))
                        {
                            club = tInfo.Club;
                            compName = tInfo.CompName;
                        }
                    }
                }

                if (club is null && relClub > 0)
                {
                    ulong directClubAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(subStart + (int)relClub, 8));
                    if (clubMap.TryGetValue(directClubAddr, out var dc))
                    {
                        club = dc;
                        compName = dc.CompetitionName;
                    }
                }

                short ca = Abi.PlayerCa > 0 && Abi.PlayerCa + 2 <= (uint)subStart
                    ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCa, 2)), (short)1, (short)200)
                    : (short)100;
                short pa = Abi.PlayerPa > 0 && Abi.PlayerPa + 2 <= (uint)subStart
                    ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerPa, 2)), (short)1, (short)200)
                    : ca;

                var player = new PlayerEntity
                {
                    Address = playerBase,
                    Id = id,
                    FirstName = fn,
                    LastName = ln,
                    CommonName = string.IsNullOrWhiteSpace(cn) ? null : cn,
                    DateOfBirth = SiBinaryCodec.DecodePackedDate(BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(subStart + (int)relDob, 4))),
                    HeightCm = Abi.PlayerHeight > 0 && Abi.PlayerHeight + 2 <= (uint)subStart
                        ? Math.Clamp((int)BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan((int)Abi.PlayerHeight, 2)), 140, 225)
                        : 180,
                    NationalityId = nation?.Id ?? 0,
                    NationalityName = nation?.Name ?? "",
                    ClubId = club?.Id ?? 0,
                    ClubName = club?.Name ?? "Free Agent",
                    CompetitionName = string.IsNullOrWhiteSpace(compName) ? club?.CompetitionName ?? "" : compName,
                    Ca = ca,
                    Pa = pa,
                    HomeRep = Abi.PlayerHomeRep > 0 && Abi.PlayerHomeRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerHomeRep, 2))
                        : (short)0,
                    CurrentRep = Abi.PlayerCurRep > 0 && Abi.PlayerCurRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCurRep, 2))
                        : (short)0,
                    WorldRep = Abi.PlayerWorldRep > 0 && Abi.PlayerWorldRep + 2 <= (uint)subStart
                        ? BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerWorldRep, 2))
                        : (short)0,
                    Condition = Abi.PlayerCondition > 0 && Abi.PlayerCondition + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerCondition, 2)), (short)0, (short)10000)
                        : (short)9500,
                    MatchSharpness = Abi.PlayerSharpness > 0 && Abi.PlayerSharpness + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerSharpness, 2)), (short)0, (short)10000)
                        : (short)9000,
                    Jadedness = Abi.PlayerJadedness > 0 && Abi.PlayerJadedness + 2 <= (uint)subStart
                        ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.PlayerJadedness, 2)), (short)0, (short)10000)
                        : (short)0,
                    Morale = Abi.PlayerMorale > 0 && Abi.PlayerMorale < (uint)subStart
                        ? Math.Clamp(buf[Abi.PlayerMorale], (byte)1, (byte)20)
                        : (byte)15,
                    AskingPriceEur = Abi.PlayerAskingPrice > 0 && Abi.PlayerAskingPrice + 4 <= (uint)subStart
                        ? Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)Abi.PlayerAskingPrice, 4)))
                        : 0,
                    Traits = Abi.PlayerPreferredMoves > 0 && Abi.PlayerPreferredMoves + 8 <= (uint)subStart
                        ? (TraitFlag)BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)Abi.PlayerPreferredMoves, 8))
                        : TraitFlag.None,
                    WageWeeklyEur = wage,
                    ContractExpiry = expiry,
                    SquadNumber = squadNum,
                };

                foreach (var (attr, off) in Abi.PlayerAttributeOffsets)
                {
                    if (off == 0 || off >= (uint)subStart) continue;
                    byte raw = buf[off];
                    player.Attributes[(int)attr] = (byte)Math.Clamp((raw + scale / 2) / scale, 1, 20);
                }

                foreach (var (pos, off) in Abi.PlayerPositionOffsets)
                {
                    if (off == 0 || off >= (uint)subStart) continue;
                    player.Positions[(int)pos] = Math.Clamp(buf[off], (byte)1, (byte)20);
                }

                foreach (var (pt, off) in Abi.PlayerPersonalityOffsets)
                {
                    uint pRel = off >= basePlayerSubOff ? off - basePlayerSubOff : off;
                    int idx = subStart + (int)pRel;
                    if (idx < buf.Length)
                        player.Personality[(int)pt] = Math.Clamp(buf[idx], (byte)1, (byte)20);
                }

                snapshot.Players.Add(player);

                if (club is not null)
                {
                    clubPlayerCounts[club.Id] = clubPlayerCounts.GetValueOrDefault(club.Id) + 1;
                    clubWageTotals[club.Id] = clubWageTotals.GetValueOrDefault(club.Id) + wage;
                }
            }
            else if (Build.NonPlayerVtableRva != 0 && vtRva == Build.NonPlayerVtableRva && snapshot.Staff.Count < 3000)
            {
                ReadStaffEntry(personSubAddr, Build.NonPlayerSubobjectOffset, relId, relFn, relLn, relCn, relNat, relDob, relClub, nationMap, clubMap, ReadNameAt, snapshot.Staff);
            }
        }

        foreach (var club in clubMap.Values)
        {
            if (club.WageUsedWeeklyEur == 0 && clubWageTotals.TryGetValue(club.Id, out long used))
                club.WageUsedWeeklyEur = used;
        }

        snapshot.Clubs.AddRange(clubMap.Values
            .Where(c => c.IsUserControlled || clubPlayerCounts.ContainsKey(c.Id) || !string.IsNullOrWhiteSpace(c.CompetitionName))
            .OrderByDescending(c => c.IsUserControlled)
            .ThenByDescending(c => c.Reputation));

        var usedStadiumNames = new HashSet<string>(snapshot.Clubs.Where(c => !string.IsNullOrWhiteSpace(c.StadiumName)).Select(c => c.StadiumName), StringComparer.OrdinalIgnoreCase);
        snapshot.Stadiums.AddRange(stadiumMap.Values
            .Where(s => !string.IsNullOrWhiteSpace(s.Name) && (usedStadiumNames.Contains(s.Name) || s.Capacity >= 5000))
            .OrderByDescending(s => s.Capacity)
            .Take(2500));

        return snapshot;
    }

    static uint SafeRel(uint fullOff, uint baseSubOff, uint fallback) =>
        fullOff > baseSubOff ? fullOff - baseSubOff : fallback;

    Dictionary<ulong, NationEntity> ReadNationsTable(uint vecOff, Func<ulong, string> readStrAt, List<NationEntity> dest)
    {
        var map = new Dictionary<ulong, NationEntity>();
        if (Build.NationTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.NationTableRva, vecOff, 1000);
        var buf = new byte[0x80];
        uint idOff = Abi.NationId > 0 ? Abi.NationId : 0x0Cu;
        uint nameOff = Abi.NationName > 0 ? Abi.NationName : 0x18u;
        uint shortOff = Abi.NationShortName > 0 ? Abi.NationShortName : 0x20u;

        foreach (ulong addr in ptrs)
        {
            if (addr < 0x1_0000_0000UL || !Memory.TryReadBytes(addr, buf)) continue;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)idOff, 4));
            if (id <= 0) continue;
            string name = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)nameOff, 8)));
            string shortName = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)shortOff, 8)));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            var entity = new NationEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                ShortName = shortName,
            };
            map[addr] = entity;
            dest.Add(entity);
        }
        dest.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return map;
    }

    Dictionary<ulong, CompetitionEntity> ReadCompetitionsTable(uint vecOff, Dictionary<ulong, NationEntity> nations, Func<ulong, string> readStrAt, List<CompetitionEntity> dest)
    {
        var map = new Dictionary<ulong, CompetitionEntity>();
        if (Build.CompTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.CompTableRva, vecOff, 25000);
        var buf = new byte[0x90];
        uint idOff = Abi.CompetitionId > 0 ? Abi.CompetitionId : 0x0Cu;
        uint nameOff = Abi.CompetitionName > 0 ? Abi.CompetitionName : 0x40u;
        uint shortOff = Abi.CompetitionShortName > 0 ? Abi.CompetitionShortName : 0x50u;
        uint natOff = Abi.CompNationPtr > 0 ? Abi.CompNationPtr : 0x60u;

        foreach (ulong addr in ptrs)
        {
            if (addr < 0x1_0000_0000UL || !Memory.TryReadBytes(addr, buf)) continue;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)idOff, 4));
            if (id <= 0) continue;
            string name = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)nameOff, 8)));
            string shortName = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)shortOff, 8)));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            ulong natPtr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)natOff, 8));
            nations.TryGetValue(natPtr, out var nat);

            var comp = new CompetitionEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                ShortName = shortName,
                NationName = nat?.Name ?? "",
                Reputation = 5000,
                TierLevel = 1,
            };
            map[addr] = comp;
            dest.Add(comp);
        }
        return map;
    }

    Dictionary<ulong, StadiumEntity> ReadStadiumsTable(uint vecOff, Func<ulong, string> readStrAt)
    {
        var map = new Dictionary<ulong, StadiumEntity>(16384);
        if (Build.StadiumTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.StadiumTableRva, vecOff, 60000);
        var buf = new byte[0xB0];
        uint idOff = Abi.StadiumId > 0 ? Abi.StadiumId : 0x0Cu;
        uint nameOff = Abi.StadiumName > 0 ? Abi.StadiumName : 0x40u;
        uint capOff = Abi.StadiumCapacity > 0 ? Abi.StadiumCapacity : 0x7Cu;
        uint seatOff = Abi.StadiumSeatingCapacity > 0 ? Abi.StadiumSeatingCapacity : 0x80u;
        uint expOff = Abi.StadiumExpansionCapacity > 0 ? Abi.StadiumExpansionCapacity : 0x8Cu;

        foreach (ulong addr in ptrs)
        {
            if (addr < 0x1_0000_0000UL || !Memory.TryReadBytes(addr, buf)) continue;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)idOff, 4));
            if (id <= 0) continue;
            string name = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)nameOff, 8)));
            if (string.IsNullOrWhiteSpace(name)) continue;

            int cap = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)capOff, 4));
            int seat = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)seatOff, 4));
            int exp = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)expOff, 4));

            map[addr] = new StadiumEntity
            {
                Address = addr,
                Id = id,
                Name = name,
                Capacity = Math.Clamp(cap, 0, 250000),
                SeatingCapacity = Math.Clamp(seat, 0, 250000),
                ExpansionCapacity = Math.Clamp(exp, 0, 250000),
            };
        }
        return map;
    }

    Dictionary<ulong, ClubEntity> ReadClubsTable(
        uint vecOff,
        Dictionary<ulong, NationEntity> nations,
        Dictionary<ulong, StadiumEntity> stadiums,
        Func<ulong, string> readStrAt)
    {
        var map = new Dictionary<ulong, ClubEntity>(32768);
        if (Build.ClubTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.ClubTableRva, vecOff, 60000);
        var buf = new byte[0x180];
        var finBuf = new byte[0x40];
        uint idOff = Abi.ClubId > 0 ? Abi.ClubId : 0x0Cu;
        uint nameOff = Abi.ClubName > 0 ? Abi.ClubName : 0xC0u;
        uint shortOff = Abi.ClubShortName > 0 ? Abi.ClubShortName : 0xC8u;
        uint natOff = Abi.ClubNationPtr > 0 ? Abi.ClubNationPtr : 0xD8u;
        uint stadOff = Abi.ClubStadiumPtr > 0 ? Abi.ClubStadiumPtr : 0x140u;
        uint finOff = Abi.ClubFinancePtr > 0 ? Abi.ClubFinancePtr : 0x150u;
        uint repOff = Abi.ClubReputation > 0 ? Abi.ClubReputation : 0x168u;
        uint balOff = Abi.ClubBalance > 0 ? Abi.ClubBalance : 0x0Cu;

        foreach (ulong addr in ptrs)
        {
            if (addr < 0x1_0000_0000UL || !Memory.TryReadBytes(addr, buf)) continue;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan((int)idOff, 4));
            if (id <= 0) continue;

            string name = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)nameOff, 8)));
            string shortName = readStrAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)shortOff, 8)));
            if (string.IsNullOrWhiteSpace(name)) name = shortName;
            if (string.IsNullOrWhiteSpace(name)) continue;

            ulong natAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)natOff, 8));
            nations.TryGetValue(natAddr, out var nat);

            ulong stadAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)stadOff, 8));
            stadiums.TryGetValue(stadAddr, out var stadium);
            if (stadium is not null && string.IsNullOrWhiteSpace(stadium.ClubName))
                stadium.ClubName = string.IsNullOrWhiteSpace(shortName) ? name : shortName;

            long balance = 0;
            ulong finAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)finOff, 8));
            if (finAddr >= 0x1_0000_0000UL && Memory.TryReadBytes(finAddr, finBuf))
                balance = BinaryPrimitives.ReadInt32LittleEndian(finBuf.AsSpan((int)balOff, 4));

            short rep = Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)repOff, 2)), (short)1, (short)10000);
            map[addr] = new ClubEntity
            {
                Address = addr,
                Id = id,
                Name = string.IsNullOrWhiteSpace(shortName) ? name : shortName,
                ShortName = string.IsNullOrWhiteSpace(shortName) ? name : shortName,
                NationId = nat?.Id ?? 0,
                NationName = nat?.Name ?? "",
                Reputation = rep,
                BalanceEur = balance,
                StadiumId = stadium?.Id ?? 0,
                StadiumName = stadium?.Name ?? "",
            };
        }
        return map;
    }

    Dictionary<ulong, (ClubEntity Club, string CompName)> ReadTeamsTable(
        uint vecOff,
        Dictionary<ulong, ClubEntity> clubs,
        Dictionary<ulong, CompetitionEntity> comps,
        Dictionary<ulong, StadiumEntity> stadiums)
    {
        var map = new Dictionary<ulong, (ClubEntity Club, string CompName)>(65536);
        if (Build.TeamTableRva == 0) return map;
        var ptrs = ReadDatabaseTablePointers(Build.TeamTableRva, vecOff, 120000);
        var buf = new byte[0x80];
        uint tClubOff = Abi.TeamClubOffset > 0 ? Abi.TeamClubOffset : 0x30u;
        uint tCompOff = Abi.TeamCompOffset > 0 ? Abi.TeamCompOffset : 0x50u;
        var stadiumById = new Dictionary<int, int>(stadiums.Count);
        foreach (var s in stadiums.Values) stadiumById[s.Id] = s.Capacity;

        foreach (ulong teamAddr in ptrs)
        {
            if (teamAddr < 0x1_0000_0000UL || !Memory.TryReadBytes(teamAddr, buf)) continue;
            ulong clubAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)tClubOff, 8));
            if (!clubs.TryGetValue(clubAddr, out var club)) continue;

            ulong compAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan((int)tCompOff, 8));
            string compName = "";
            if (comps.TryGetValue(compAddr, out var comp))
            {
                compName = comp.Name;
                if (string.IsNullOrWhiteSpace(club.CompetitionName))
                {
                    club.CompetitionId = comp.Id;
                    club.CompetitionName = comp.Name;
                }
            }

            ulong stadAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(0x78, 8));
            if (stadiums.TryGetValue(stadAddr, out var matchStadium))
            {
                int currentCap = club.StadiumId > 0 && stadiumById.TryGetValue(club.StadiumId, out int cc) ? cc : -1;
                if (matchStadium.Capacity > currentCap)
                {
                    club.StadiumId = matchStadium.Id;
                    club.StadiumName = matchStadium.Name;
                    if (string.IsNullOrWhiteSpace(matchStadium.ClubName))
                        matchStadium.ClubName = club.Name;
                }
            }
            map[teamAddr] = (club, compName);
        }
        return map;
    }

    void MarkUserControlledClub(
        ulong humanSubAddr,
        uint relContract,
        uint relClub,
        Dictionary<ulong, ClubEntity> clubMap,
        Dictionary<ulong, (ClubEntity Club, string CompName)> teamMap)
    {
        ulong contractAddr = Memory.ReadUInt64(humanSubAddr + relContract);
        if (contractAddr >= 0x1_0000_0000UL && Abi.ContractTeam > 0)
        {
            ulong teamAddr = Memory.ReadUInt64(contractAddr + Abi.ContractTeam);
            if (teamMap.TryGetValue(teamAddr, out var tInfo))
            {
                tInfo.Club.IsUserControlled = true;
                return;
            }
        }
        ulong directClub = relClub > 0 ? Memory.ReadUInt64(humanSubAddr + relClub) : 0;
        if (directClub >= 0x1_0000_0000UL && clubMap.TryGetValue(directClub, out var club))
            club.IsUserControlled = true;
    }

    void ReadStaffEntry(
        ulong personSubAddr,
        uint npSubOff,
        uint relId,
        uint relFn,
        uint relLn,
        uint relCn,
        uint relNat,
        uint relDob,
        uint relClub,
        Dictionary<ulong, NationEntity> nations,
        Dictionary<ulong, ClubEntity> clubs,
        Func<ulong, string> readNameAt,
        List<StaffEntity> dest)
    {
        if (npSubOff == 0) npSubOff = 0x100u;
        ulong fullAddr = personSubAddr - npSubOff;
        byte[] buf = new byte[npSubOff + 0x120u];
        if (!Memory.TryReadBytes(fullAddr, buf)) return;

        int sub = (int)npSubOff;
        int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(sub + (int)relId, 4));
        if (id <= 0) return;

        short ca = Abi.StaffCaOffset > 0 && Abi.StaffCaOffset + 2 <= npSubOff
            ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.StaffCaOffset, 2)), (short)1, (short)200)
            : (short)100;
        short pa = Abi.StaffPaOffset > 0 && Abi.StaffPaOffset + 2 <= npSubOff
            ? Math.Clamp(BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan((int)Abi.StaffPaOffset, 2)), (short)1, (short)200)
            : ca;

        ulong clubAddr = relClub > 0 ? BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)relClub, 8)) : 0;
        clubs.TryGetValue(clubAddr, out var club);
        if (ca < 110 && club is not { IsUserControlled: true }) return;

        string fn = readNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)relFn, 8)));
        string ln = readNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)relLn, 8)));
        string cn = readNameAt(BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)relCn, 8)));
        if (string.IsNullOrWhiteSpace(fn) && string.IsNullOrWhiteSpace(ln) && string.IsNullOrWhiteSpace(cn))
            return;

        ulong natAddr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(sub + (int)relNat, 8));
        nations.TryGetValue(natAddr, out var nat);

        dest.Add(new StaffEntity
        {
            Address = fullAddr,
            Id = id,
            FirstName = fn,
            LastName = ln,
            CommonName = string.IsNullOrWhiteSpace(cn) ? null : cn,
            RoleTitle = club is null ? "Free Agent" : "Staff / Coach",
            ClubName = club?.Name ?? "Free Agent",
            NationalityName = nat?.Name ?? "",
            Ca = ca,
            Pa = pa,
            DateOfBirth = SiBinaryCodec.DecodePackedDate(BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(sub + (int)relDob, 4))),
            CoachingAttacking = (byte)Math.Clamp((int)buf[0x10], 1, 20),
            CoachingDefending = (byte)Math.Clamp((int)buf[0x11], 1, 20),
            CoachingTactical = (byte)Math.Clamp((int)buf[0x14], 1, 20),
            CoachingTechnical = (byte)Math.Clamp((int)buf[0x15], 1, 20),
            WorkingWithYoungsters = (byte)Math.Clamp((int)buf[0x19], 1, 20),
            JudgingPlayerAbility = (byte)Math.Clamp((int)buf[0x1E], 1, 20),
            JudgingPlayerPotential = (byte)Math.Clamp((int)buf[0x1F], 1, 20),
        });
    }

    IReadOnlyList<ulong> ReadDatabaseTablePointers(uint tableRva, uint vecOff, int maxCount)
    {
        if (tableRva == 0) return [];
        ulong tbl = Memory.ReadUInt64(Memory.ModuleBase + tableRva);
        if (tbl < 0x1_0000_0000UL) return [];
        ulong vec = Memory.ReadUInt64(tbl + vecOff);
        if (vec < 0x1_0000_0000UL) return [];
        ulong begin = Memory.ReadUInt64(vec);
        ulong end = Memory.ReadUInt64(vec + 8);
        if (begin < 0x1_0000_0000UL || end <= begin) return [];
        int count = (int)Math.Min((ulong)maxCount, (end - begin) / 8UL);
        byte[] raw = new byte[count * 8];
        if (!Memory.TryReadBytes(begin, raw)) return [];
        var list = new ulong[count];
        for (int i = 0; i < count; i++)
            list[i] = BinaryPrimitives.ReadUInt64LittleEndian(raw.AsSpan(i * 8, 8));
        return list;
    }

    WorldSnapshot ReadLegacyVectorWorldSnapshot(int maxPlayers)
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
            string common = Abi.PlayerCommonName > 0 ? ReadNameField(playerAddr + Abi.PlayerCommonName) : "";
            if (string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(last) && string.IsNullOrWhiteSpace(common))
                continue;

            ulong nationAddr = Abi.PlayerNationPtr > 0 ? Memory.ReadUInt64(playerAddr + Abi.PlayerNationPtr) : 0;
            string nationName = "";
            int nationId = 0;
            if (nationAddr >= 0x10000)
            {
                nationId = Memory.ReadInt32(nationAddr + Abi.NationId);
                if (!nationNames.TryGetValue(nationAddr, out nationName!))
                {
                    nationName = ReadNameField(nationAddr + Abi.NationName);
                    if (string.IsNullOrWhiteSpace(nationName) && Abi.NationShortName > 0)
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
                DateOfBirth = Abi.PlayerDob > 0 ? SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(playerAddr + Abi.PlayerDob)) : new DateOnly(2000, 1, 1),
                HeightCm = Abi.PlayerHeight > 0 ? Math.Clamp((int)Memory.ReadUInt16(playerAddr + Abi.PlayerHeight), 140, 225) : 180,
                NationalityId = nationId,
                NationalityName = nationName,
                ClubId = club?.Id ?? 0,
                ClubName = club?.Name ?? "Free Agent",
                CompetitionName = club?.CompetitionName ?? "",
                Ca = Abi.PlayerCa > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCa), (short)1, (short)200) : (short)100,
                Pa = Abi.PlayerPa > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerPa), (short)1, (short)200) : (short)100,
                HomeRep = Abi.PlayerHomeRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerHomeRep) : (short)0,
                CurrentRep = Abi.PlayerCurRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerCurRep) : (short)0,
                WorldRep = Abi.PlayerWorldRep > 0 ? Memory.ReadInt16(playerAddr + Abi.PlayerWorldRep) : (short)0,
                Condition = Abi.PlayerCondition > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerCondition), (short)0, (short)10000) : (short)9500,
                MatchSharpness = Abi.PlayerSharpness > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerSharpness), (short)0, (short)10000) : (short)9000,
                Jadedness = Abi.PlayerJadedness > 0 ? Math.Clamp(Memory.ReadInt16(playerAddr + Abi.PlayerJadedness), (short)0, (short)10000) : (short)0,
                Morale = Abi.PlayerMorale > 0 ? Math.Clamp(Memory.ReadByte(playerAddr + Abi.PlayerMorale), (byte)1, (byte)20) : (byte)15,
                AskingPriceEur = Abi.PlayerAskingPrice > 0 ? Math.Max(0, Memory.ReadInt32(playerAddr + Abi.PlayerAskingPrice)) : 0,
                Traits = Abi.PlayerPreferredMoves > 0 ? (TraitFlag)Memory.ReadUInt64(playerAddr + Abi.PlayerPreferredMoves) : TraitFlag.None,
            };

            foreach (var (attr, off) in Abi.PlayerAttributeOffsets)
            {
                if (off == 0) continue;
                byte raw = Memory.ReadByte(playerAddr + off);
                byte scaled = (byte)Math.Clamp((raw + scale / 2) / scale, 1, 20);
                player.Attributes[(int)attr] = scaled;
            }

            foreach (var (pos, off) in Abi.PlayerPositionOffsets)
            {
                if (off == 0) continue;
                player.Positions[(int)pos] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);
            }

            foreach (var (pt, off) in Abi.PlayerPersonalityOffsets)
            {
                if (off == 0) continue;
                player.Personality[(int)pt] = Math.Clamp(Memory.ReadByte(playerAddr + off), (byte)1, (byte)20);
            }

            ulong contractAddr = Abi.PlayerContractPtr > 0 ? Memory.ReadUInt64(playerAddr + Abi.PlayerContractPtr) : 0;
            if (contractAddr >= 0x10000)
            {
                player.WageWeeklyEur = Abi.ContractWage > 0 ? Math.Max(0, Memory.ReadInt32(contractAddr + Abi.ContractWage)) : 0;
                player.ContractExpiry = Abi.ContractExpiryDate > 0 ? SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(contractAddr + Abi.ContractExpiryDate)) : new DateOnly(2028, 6, 30);
                player.SquadNumber = Abi.ContractSquadNumber > 0 ? Memory.ReadByte(contractAddr + Abi.ContractSquadNumber) : (byte)0;
            }

            snapshot.Players.Add(player);
        }

        snapshot.Clubs.AddRange(clubsByAddr.Values.OrderByDescending(c => c.Reputation));
        return snapshot;
    }

    public DateOnly ReadGameDate()
    {
        if (Build.DirectGameDateRva != 0)
        {
            uint rawDirect = Memory.ReadUInt32(Memory.ModuleBase + Build.DirectGameDateRva);
            var decodedDirect = SiBinaryCodec.DecodePackedDate(rawDirect);
            if (decodedDirect.Year is >= 2024 and <= 2100)
                return decodedDirect;
        }
        if (Build.GameDateRva != 0)
        {
            ulong mgr = Memory.ReadUInt64(Memory.ModuleBase + Build.GameDateRva);
            if (mgr >= 0x10000)
                return SiBinaryCodec.DecodePackedDate(Memory.ReadUInt32(mgr + Abi.GameDateOffset));
        }
        return new DateOnly(2026, 8, 15);
    }

    public void WritePlayerField(PlayerEntity player, TransactionLedger ledger, Attr attr, byte newValue)
    {
        byte clamped = Math.Clamp(newValue, (byte)1, (byte)20);
        byte oldDisplay = (byte)player.GetAttr(attr);
        player.SetAttr(attr, clamped);
        if (player.Address >= 0x10000 && Abi.PlayerAttributeOffsets.TryGetValue(attr, out uint off) && off > 0)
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
        if (ca != player.Ca && player.Address >= 0x10000 && Abi.PlayerCa > 0)
            ledger.Record(player.Address + Abi.PlayerCa, TransactionLedger.Int16Bytes(player.Ca), TransactionLedger.Int16Bytes(ca), $"{player.DisplayName}: CA -> {ca}");
        if (pa != player.Pa && player.Address >= 0x10000 && Abi.PlayerPa > 0)
            ledger.Record(player.Address + Abi.PlayerPa, TransactionLedger.Int16Bytes(player.Pa), TransactionLedger.Int16Bytes(pa), $"{player.DisplayName}: PA -> {pa}");
        player.Ca = ca;
        player.Pa = pa;
    }

    public void WritePlayerTraits(PlayerEntity player, TransactionLedger ledger, TraitFlag newTraits)
    {
        if (newTraits != player.Traits && player.Address >= 0x10000 && Abi.PlayerPreferredMoves > 0)
            ledger.Record(player.Address + Abi.PlayerPreferredMoves, TransactionLedger.UInt64Bytes((ulong)player.Traits), TransactionLedger.UInt64Bytes((ulong)newTraits), $"{player.DisplayName}: Traits updated");
        player.Traits = newTraits;
    }

    ClubEntity? ReadPlayerClub(ulong playerAddr, Dictionary<ulong, ClubEntity> cache, Dictionary<ulong, string> nationNames)
    {
        ulong contractAddr = Abi.PlayerContractPtr > 0 ? Memory.ReadUInt64(playerAddr + Abi.PlayerContractPtr) : 0;
        ulong clubAddr = 0;
        ulong teamAddr = Abi.PlayerTeamPtr > 0 ? Memory.ReadUInt64(playerAddr + Abi.PlayerTeamPtr) : 0;
        if (contractAddr >= 0x10000)
        {
            ulong cTeam = Abi.ContractTeam > 0 ? Memory.ReadUInt64(contractAddr + Abi.ContractTeam) : 0;
            if (cTeam >= 0x10000)
            {
                teamAddr = cTeam;
                clubAddr = Abi.ContractTeamClub > 0 ? Memory.ReadUInt64(cTeam + Abi.ContractTeamClub) : 0;
            }
        }
        if (clubAddr < 0x10000 && teamAddr >= 0x10000 && Abi.ContractTeamClub > 0)
            clubAddr = Memory.ReadUInt64(teamAddr + Abi.ContractTeamClub);
        if (clubAddr < 0x10000) return null;

        if (cache.TryGetValue(clubAddr, out var existing))
            return existing;

        int id = Memory.ReadInt32(clubAddr + Abi.ClubId);
        if (id <= 0) return null;

        string name = ReadNameField(clubAddr + Abi.ClubName);
        if (string.IsNullOrWhiteSpace(name) && Abi.ClubShortName > 0)
            name = ReadNameField(clubAddr + Abi.ClubShortName);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        ulong nationAddr = Abi.ClubNationPtr > 0 ? Memory.ReadUInt64(clubAddr + Abi.ClubNationPtr) : 0;
        string nationName = "";
        if (nationAddr >= 0x10000 && !nationNames.TryGetValue(nationAddr, out nationName!))
        {
            nationName = ReadNameField(nationAddr + Abi.NationName);
            nationNames[nationAddr] = nationName;
        }

        ulong financePtr = Abi.ClubFinancePtr > 0 ? Memory.ReadUInt64(clubAddr + Abi.ClubFinancePtr) : 0;
        short rep = teamAddr >= 0x10000 && Abi.TeamReputation > 0 ? Memory.ReadInt16(teamAddr + Abi.TeamReputation) : (short)5000;

        var club = new ClubEntity
        {
            Address = clubAddr,
            Id = id,
            Name = name,
            ShortName = Abi.ClubShortName > 0 ? ReadNameField(clubAddr + Abi.ClubShortName) : name,
            NationName = nationName,
            Reputation = Math.Clamp(rep, (short)1, (short)10000),
            BalanceEur = financePtr >= 0x10000 && Abi.ClubBalance > 0 ? Memory.ReadInt32(financePtr + Abi.ClubBalance) : 0,
            TransferBudgetEur = financePtr >= 0x10000 && Abi.ClubTransferBudget > 0 ? Memory.ReadInt32(financePtr + Abi.ClubTransferBudget) : 0,
            WageBudgetWeeklyEur = financePtr >= 0x10000 && Abi.ClubWageBudget > 0 ? Memory.ReadInt32(financePtr + Abi.ClubWageBudget) : 0,
            WageUsedWeeklyEur = financePtr >= 0x10000 && Abi.ClubWageUsed > 0 ? Memory.ReadInt32(financePtr + Abi.ClubWageUsed) : 0,
        };
        cache[clubAddr] = club;
        return club;
    }

    string ReadNameField(ulong slotAddress)
    {
        ulong ptr = Memory.ReadUInt64(slotAddress);
        return ptr >= 0x10000 ? SiBinaryCodec.ReadSiNameField(Memory, ptr) : "";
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
