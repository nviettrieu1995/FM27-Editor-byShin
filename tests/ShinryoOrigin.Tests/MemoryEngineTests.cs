using System.Text;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Tests;

[Collection("DesktopGlobalState")]
public class MemoryEngineTests
{
    const string SyntheticProfileJson = """
        {
          "schemaVersion": 1,
          "win64Abi": {
            "gameDateOffset": "0x40",
            "player": {
              "attributeScale": 5,
              "id": "0x10",
              "firstName": "0x20",
              "lastName": "0x28",
              "commonName": "0x30",
              "dateOfBirth": "0x38",
              "height": "0x3C",
              "ca": "0x40",
              "pa": "0x42",
              "homeRep": "0x44",
              "curRep": "0x46",
              "worldRep": "0x48",
              "condition": "0x4A",
              "sharpness": "0x4C",
              "jadedness": "0x4E",
              "morale": "0x50",
              "askingPrice": "0x54",
              "preferredMoves": "0x58",
              "nationPtr": "0x60",
              "contractPtr": "0x68",
              "teamPtr": "0x70",
              "attributes": {
                "Finishing": "0x80",
                "Passing": "0x81"
              },
              "positions": {
                "Striker": "0xA0"
              },
              "personality": {
                "Professionalism": "0xB0"
              }
            },
            "contract": {
              "owner": "0x8",
              "team": "0x10",
              "teamClub": "0x18",
              "wage": "0x20",
              "expiryDate": "0x24",
              "squadNumber": "0x28"
            },
            "team": { "reputation": "0x10" },
            "club": {
              "id": "0x8",
              "name": "0x10",
              "shortName": "0x18",
              "nationPtr": "0x20",
              "yearFounded": "0x28",
              "training": "0x2A",
              "youthFacilities": "0x2B",
              "youthCoaching": "0x2C",
              "youthRecruitment": "0x2D",
              "morale": "0x2E",
              "corporateFacilities": "0x2F",
              "averageAttendance": "0x30",
              "financePtr": "0x38",
              "balance": "0x8",
              "transferBudget": "0xC",
              "wageBudget": "0x10",
              "wageUsed": "0x14"
            },
            "nation": { "id": "0x8", "name": "0x10", "shortName": "0x18" },
            "competition": { "id": "0x8", "name": "0x10", "shortName": "0x18", "reputation": "0x20" },
            "stadium": { "id": "0x8", "name": "0x10", "capacity": "0x18" },
            "staff": { "id": "0x8", "firstName": "0x10", "lastName": "0x18", "commonName": "0x20", "ca": "0x28", "pa": "0x2A", "dateOfBirth": "0x2C" }
          },
          "builds": [
            {
              "build": "synthetic-1.0",
              "store": "Steam",
              "moduleName": "game_plugin.dll",
              "peTimestamp": "0x5A5A1234",
              "imageSize": "0x00200000",
              "gameDateRva": "0x1000",
              "gameDateVtableRva": "0x2000",
              "playerListRva": "0x1010",
              "playerListBegin": "0x0",
              "playerListEnd": "0x8",
              "playerVtables": ["0x2010"],
              "clubVtableRva": "0x2020",
              "clubFinanceVtableRva": "0x2030",
              "nationListRva": "0x1020",
              "nationListOffset": "0x0",
              "competitionListRva": "0x1030",
              "competitionListOffset": "0x0",
              "stadiumListRva": "0x1040",
              "stadiumListOffset": "0x0",
              "staffListRva": "0x1050"
            }
          ]
        }
        """;

    [Fact]
    public void SiBinaryCodecRoundTripsPackedDates()
    {
        var d1 = new DateOnly(2026, 9, 12);
        var d2 = new DateOnly(2028, 2, 29);
        Assert.Equal(d1, SiBinaryCodec.DecodePackedDate(SiBinaryCodec.EncodePackedDate(d1)));
        Assert.Equal(d2, SiBinaryCodec.DecodePackedDate(SiBinaryCodec.EncodePackedDate(d2)));
    }

    [Fact]
    public void CleanRoomCatalogLoadsEmptySchemaAndParsesSyntheticUserProfile()
    {
        var cleanDefault = Fm27BuildCatalog.LoadDefault();
        Assert.NotNull(cleanDefault);

        var synthetic = Fm27BuildCatalog.Parse(SyntheticProfileJson);
        var match = synthetic.Match(0x5A5A1234u, 0x00200000u);
        Assert.NotNull(match);
        Assert.Equal("synthetic-1.0", match.Build);
        Assert.Null(synthetic.Match(0xDEADBEEFu, 0x1000u));
    }

    [Fact]
    public void RuntimeScannerParsesPeSectionsAndDiscoversMsvcRtti()
    {
        const ulong ModBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x20000, 0x12345678u);
        ram.AllocateRegion(ModBase, 0x1000);
        // Synthetic DOS + PE32+ header with 2 sections (.text @ 0x1000, .rdata @ 0x4000)
        ram.WriteByte(ModBase + 0, (byte)'M');
        ram.WriteByte(ModBase + 1, (byte)'Z');
        ram.WriteInt32(ModBase + 0x3C, 0x80); // e_lfanew
        ram.WriteByte(ModBase + 0x80, (byte)'P');
        ram.WriteByte(ModBase + 0x81, (byte)'E');
        ram.WriteUInt16(ModBase + 0x86, 2);   // NumberOfSections = 2
        ram.WriteUInt16(ModBase + 0x94, 0xF0); // SizeOfOptionalHeader = 240

        ulong sec0 = ModBase + 0x80 + 24 + 0xF0;
        ram.TryWriteBytes(sec0, ".text\0\0\0"u8);
        ram.WriteUInt32(sec0 + 8, 0x2000);
        ram.WriteUInt32(sec0 + 12, 0x1000);

        ulong sec1 = sec0 + 40;
        ram.TryWriteBytes(sec1, ".rdata\0\0"u8);
        ram.WriteUInt32(sec1 + 8, 0x2000);
        ram.WriteUInt32(sec1 + 12, 0x4000);

        ram.AllocateRegion(ModBase + 0x4000, 0x2000);
        byte[] rttiBytes = Encoding.ASCII.GetBytes(".?AVPLAYER_DATA@@\0");
        ram.TryWriteBytes(ModBase + 0x4110, rttiBytes);

        var sections = Fm27RuntimeScanner.ReadPeSections(ram);
        Assert.Equal(2, sections.Count);
        Assert.Equal(".rdata", sections[1].Name);

        var descriptors = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(ram, sections, ["PLAYER"]);
        var td = Assert.Single(descriptors);
        Assert.Equal(".?AVPLAYER_DATA@@", td.MangledName);
        Assert.Equal(0x4100u, td.DescriptorRva);
    }

    [Fact]
    public void LiveSessionReadsWritesUndoesAndRedoesAgainstSyntheticRam()
    {
        var catalog = Fm27BuildCatalog.Parse(SyntheticProfileJson);
        var profile = catalog.LatestSteamOrDefault()!;
        var abi = catalog.Abi;

        const ulong ModBase = 0x7FF7_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, profile.ImageSize, profile.PeTimestamp);

        ulong dateMgrAddr = 0x2000_0000UL;
        ram.AllocateRegion(ModBase + profile.GameDateRva, 16);
        ram.WriteUInt64(ModBase + profile.GameDateRva, dateMgrAddr);
        ram.AllocateRegion(dateMgrAddr, 0x200);
        ram.WriteUInt32(dateMgrAddr + abi.GameDateOffset, SiBinaryCodec.EncodePackedDate(new DateOnly(2026, 10, 4)));

        ulong vecAddr = 0x2100_0000UL;
        ulong ptrArrayAddr = 0x2200_0000UL;
        ulong playerAddr = 0x2300_0000UL;
        ulong nationAddr = 0x2400_0000UL;

        ram.AllocateRegion(ModBase + profile.PlayerListRva, 16);
        ram.WriteUInt64(ModBase + profile.PlayerListRva, vecAddr);
        ram.AllocateRegion(vecAddr, 32);
        ram.WriteUInt64(vecAddr + profile.PlayerListBeginOffset, ptrArrayAddr);
        ram.WriteUInt64(vecAddr + profile.PlayerListEndOffset, ptrArrayAddr + 8);
        ram.AllocateRegion(ptrArrayAddr, 16);
        ram.WriteUInt64(ptrArrayAddr, playerAddr);

        ram.AllocateRegion(playerAddr, 0x200);
        ram.WriteUInt64(playerAddr, ModBase + profile.PlayerVtableRvas[0]);
        ram.WriteInt32(playerAddr + abi.PlayerId, 991001);
        ram.WriteSiUtf16String(playerAddr + abi.PlayerFirstName, 0x2500_0000UL, "Kenan");
        ram.WriteSiUtf16String(playerAddr + abi.PlayerLastName, 0x2501_0000UL, "Yıldız");
        ram.WriteUInt32(playerAddr + abi.PlayerDob, SiBinaryCodec.EncodePackedDate(new DateOnly(2005, 5, 4)));
        ram.WriteUInt16(playerAddr + abi.PlayerHeight, 187);
        ram.WriteInt16(playerAddr + abi.PlayerCa, 162);
        ram.WriteInt16(playerAddr + abi.PlayerPa, 185);
        ram.WriteByte(playerAddr + abi.PlayerAttributeOffsets[Attr.Finishing], (byte)(15 * abi.PlayerAttributeScale));
        ram.WriteByte(playerAddr + abi.PlayerPositionOffsets[PositionSlot.Striker], 18);
        ram.WriteUInt64(playerAddr + abi.PlayerNationPtr, nationAddr);
        ram.AllocateRegion(nationAddr, 0x200);
        ram.WriteInt32(nationAddr + abi.NationId, 42);
        ram.WriteSiUtf16String(nationAddr + abi.NationName, 0x2502_0000UL, "Turkey");

        using var session = new Fm27LiveSession(ram, catalog, profile);
        var world = session.ReadWorldSnapshot();
        Assert.Equal(new DateOnly(2026, 10, 4), world.GameDate);
        var player = Assert.Single(world.Players);
        Assert.Equal("Kenan Yıldız", player.DisplayName);
        Assert.Equal(162, player.Ca);
        Assert.Equal(185, player.Pa);
        Assert.Equal(15, player.GetAttr(Attr.Finishing));
        Assert.Equal("Turkey", player.NationalityName);

        var ledger = new TransactionLedger();
        session.WritePlayerField(player, ledger, Attr.Finishing, 19);
        session.WritePlayerAbilities(player, ledger, 175, 192);
        Assert.Equal(3, ledger.PendingCount);
        Assert.Equal(3, ledger.CommitAll(ram));
        Assert.Equal((byte)(19 * abi.PlayerAttributeScale), ram.ReadByte(playerAddr + abi.PlayerAttributeOffsets[Attr.Finishing]));
        Assert.Equal((short)175, ram.ReadInt16(playerAddr + abi.PlayerCa));

        ledger.Undo(ram);
        ledger.Undo(ram);
        ledger.Undo(ram);
        Assert.Equal((byte)(15 * abi.PlayerAttributeScale), ram.ReadByte(playerAddr + abi.PlayerAttributeOffsets[Attr.Finishing]));
        Assert.Equal((short)162, ram.ReadInt16(playerAddr + abi.PlayerCa));

        ledger.Redo(ram);
        Assert.Equal((byte)(19 * abi.PlayerAttributeScale), ram.ReadByte(playerAddr + abi.PlayerAttributeOffsets[Attr.Finishing]));
    }

    [Fact]
    public void SandboxWorldHasRealisticDepthAndClubs()
    {
        var world = SandboxWorldGenerator.Create();
        Assert.Equal(20, world.Clubs.Count);
        Assert.True(world.Players.Count >= 440);
        Assert.Contains(world.Players, p => p.DisplayName == "Christian Pulisic");
        Assert.Contains(world.Players, p => p.DisplayName == "Kylian Mbappé");
    }

    [Fact]
    public void RuntimeScannerResolvesMsvcVtablesAndStaticVectorRoots()
    {
        const ulong ModBase = 0x7FF7_0000_0000UL;
        const uint PeTimestamp = 0x6700_1234u;
        const uint ImageSize = 0x0040_0000u;
        using var ram = new SyntheticMemoryChannel(ModBase, ImageSize, PeTimestamp);

        // Minimal clean-room PE32+ header with .rdata (RVA 0x2000) and .data (RVA 0x4000)
        ram.AllocateRegion(ModBase, 0x1000);
        ram.WriteByte(ModBase + 0x00, (byte)'M');
        ram.WriteByte(ModBase + 0x01, (byte)'Z');
        ram.WriteInt32(ModBase + 0x3C, 0x80);
        ram.WriteByte(ModBase + 0x80, (byte)'P');
        ram.WriteByte(ModBase + 0x81, (byte)'E');
        ram.WriteUInt16(ModBase + 0x80 + 6, 2);   // NumberOfSections
        ram.WriteUInt16(ModBase + 0x80 + 20, 240); // SizeOfOptionalHeader

        int secTable = 0x80 + 24 + 240;
        byte[] rdataName = Encoding.ASCII.GetBytes(".rdata\0\0");
        byte[] dataName = Encoding.ASCII.GetBytes(".data\0\0\0");
        for (int i = 0; i < 8; i++)
        {
            ram.WriteByte(ModBase + (uint)(secTable + i), rdataName[i]);
            ram.WriteByte(ModBase + (uint)(secTable + 40 + i), dataName[i]);
        }
        ram.WriteUInt32(ModBase + (uint)(secTable + 8), 0x1000);  // .rdata VSize
        ram.WriteUInt32(ModBase + (uint)(secTable + 12), 0x2000); // .rdata VA
        ram.WriteUInt32(ModBase + (uint)(secTable + 48), 0x1000); // .data VSize
        ram.WriteUInt32(ModBase + (uint)(secTable + 52), 0x4000); // .data VA

        ram.AllocateRegion(ModBase + 0x2000, 0x1000);
        ram.AllocateRegion(ModBase + 0x4000, 0x1000);

        // Synthetic TypeDescriptor at 0x2100 (name string at +0x10 -> 0x2110)
        uint tdRva = 0x2100;
        byte[] mangled = Encoding.ASCII.GetBytes(".?AVPLAYER@FM@@\0");
        for (int i = 0; i < mangled.Length; i++)
            ram.WriteByte(ModBase + 0x2110u + (uint)i, mangled[i]);

        // Synthetic CompleteObjectLocator at 0x2200
        uint colRva = 0x2200;
        ram.WriteUInt32(ModBase + colRva + 0, 1);      // signature = 1 (x64)
        ram.WriteUInt32(ModBase + colRva + 12, tdRva); // pTypeDescriptor RVA
        ram.WriteUInt32(ModBase + colRva + 20, colRva); // pSelf RVA

        // Synthetic vtable[-1] at 0x2300 -> vtable starts at 0x2308
        uint vtableRva = 0x2308;
        ram.WriteUInt64(ModBase + 0x2300, ModBase + colRva);

        // Static pointer vector in .data at 0x4100 pointing to heap vector {begin, end} -> player object
        ulong heapVec = 0x3000_0000UL;
        ulong heapArr = 0x3001_0000UL;
        ulong heapObj = 0x3002_0000UL;
        ram.WriteUInt64(ModBase + 0x4100, heapVec);
        ram.AllocateRegion(heapVec, 32);
        ram.WriteUInt64(heapVec, heapArr);
        ram.WriteUInt64(heapVec + 8, heapArr + 8);
        ram.AllocateRegion(heapArr, 16);
        ram.WriteUInt64(heapArr, heapObj);
        ram.AllocateRegion(heapObj, 64);
        ram.WriteUInt64(heapObj, ModBase + vtableRva);

        // Synthetic packed GameDate anchor at .data + 0x200
        var anchorDate = new DateOnly(2026, 9, 15);
        ulong dateObj = 0x3003_0000UL;
        ram.WriteUInt64(ModBase + 0x4200, dateObj);
        ram.AllocateRegion(dateObj, 0x1000);
        ram.WriteUInt32(dateObj + 0x40, SiBinaryCodec.EncodePackedDate(anchorDate));

        var report = Fm27AutoCalibrator.CalibrateFromChannel(ram, new CalibrationAnchors(KnownGameDate: anchorDate));
        Assert.Equal(2, report.Sections.Count);
        Assert.Contains(report.TypeDescriptors, d => d.MangledName == ".?AVPLAYER@FM@@");
        Assert.Contains(report.Vtables, v => v.VtableRva == vtableRva);
        Assert.Contains(report.StaticVectors, s => s.RootRva == 0x4100u && s.FirstObjectVtableRva == vtableRva);
        Assert.Contains(0x4200u, report.DateCandidateRvas);
        Assert.Contains("0x2308", report.GeneratedProfileJson);
    }

    [Fact]
    public void FreezeRegistryEnforcesPinnedValuesAgainstSyntheticRam()
    {
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x10000, 1);
        ulong addr = 0x4000_0100UL;
        ram.AllocateRegion(0x4000_0000UL, 0x1000);
        ram.WriteInt16(addr, 6500);

        var registry = new FreezeRegistry();
        registry.AddOrReplace(new FreezeEntry(101, "Test Player", addr, TransactionLedger.Int16Bytes(10000), "Condition=100%"));
        Assert.Single(registry.Entries);

        int written = registry.Enforce(ram);
        Assert.Equal(1, written);
        Assert.Equal((short)10000, ram.ReadInt16(addr));

        // Simulate game engine decaying condition back down, then freeze timer re-enforcing it
        ram.WriteInt16(addr, 7200);
        Assert.Equal(1, registry.Enforce(ram));
        Assert.Equal((short)10000, ram.ReadInt16(addr));

        registry.Remove(101);
        Assert.Empty(registry.Entries);
    }

    [Fact]
    public void SiBinaryCodecReadsUtf8LengthPrefixedStringsAndNameEntries()
    {
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x10000, 1);
        ulong strAddr = 0x3000_0000UL;
        ulong nameEntryAddr = 0x3000_1000UL;
        byte[] payload = Encoding.UTF8.GetBytes("Rafael Leão\0");

        ram.AllocateRegion(strAddr, 64);
        ram.WriteUInt32(strAddr, (uint)(payload.Length - 1));
        ram.TryWriteBytes(strAddr + 4, payload);

        ram.AllocateRegion(nameEntryAddr, 16);
        ram.WriteUInt64(nameEntryAddr, strAddr);

        Assert.Equal("Rafael Leão", SiBinaryCodec.ReadSiString(ram, strAddr));
        Assert.Equal("Rafael Leão", SiBinaryCodec.ReadSiNameField(ram, nameEntryAddr));
    }

    [Fact]
    public void RuntimeScannerDetectsCustomSectionNamesViaPeCharacteristics()
    {
        const ulong ModBase = 0x7FF7_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x20000, 0x67009999u);
        ram.AllocateRegion(ModBase, 0x1000);
        ram.WriteByte(ModBase + 0, (byte)'M');
        ram.WriteByte(ModBase + 1, (byte)'Z');
        ram.WriteInt32(ModBase + 0x3C, 0x80);
        ram.WriteByte(ModBase + 0x80, (byte)'P');
        ram.WriteByte(ModBase + 0x81, (byte)'E');
        ram.WriteUInt16(ModBase + 0x86, 2);
        ram.WriteUInt16(ModBase + 0x94, 0xF0);

        // .text marked Read-Only Non-Executable (0x40000040) & .xdata marked Read-Write Non-Executable (0xC0000040)
        int secTable = 0x80 + 24 + 240;
        ram.TryWriteBytes(ModBase + (uint)secTable, ".text\0\0\0"u8);
        ram.WriteUInt32(ModBase + (uint)(secTable + 8), 0x1000);
        ram.WriteUInt32(ModBase + (uint)(secTable + 12), 0x2000);
        ram.WriteUInt32(ModBase + (uint)(secTable + 36), 0x40000040u);

        ram.TryWriteBytes(ModBase + (uint)(secTable + 40), ".xdata\0\0"u8);
        ram.WriteUInt32(ModBase + (uint)(secTable + 48), 0x1000);
        ram.WriteUInt32(ModBase + (uint)(secTable + 52), 0x4000);
        ram.WriteUInt32(ModBase + (uint)(secTable + 76), 0xC0000040u);

        ram.AllocateRegion(ModBase + 0x2000, 0x1000);
        ram.AllocateRegion(ModBase + 0x4000, 0x1000);

        byte[] tdName = Encoding.ASCII.GetBytes(".?AVACTUAL_PLAYER@db@@\0");
        ram.TryWriteBytes(ModBase + 0x4110, tdName);
        ram.WriteUInt32(ModBase + 0x2200, 1);
        ram.WriteUInt32(ModBase + 0x2204, 0x288u); // SubobjectOffset
        ram.WriteUInt32(ModBase + 0x220C, 0x4100u);
        ram.WriteUInt32(ModBase + 0x2214, 0x2200u);
        ram.WriteUInt64(ModBase + 0x2300, ModBase + 0x2200);

        var secs = Fm27RuntimeScanner.ReadPeSections(ram);
        var tds = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(ram, secs, ["ACTUAL_PLAYER"]);
        var vts = Fm27RuntimeScanner.ResolveVtablesFromRtti(ram, secs, tds);

        var vt = Assert.Single(vts);
        Assert.Equal(0x2308u, vt.VtableRva);
        Assert.Equal(0x288u, vt.SubobjectOffset);
    }

    [Fact]
    public void LiveSessionContractStatusAndPersonalityWritersCommitToMemory()
    {
        var catalog = Fm27BuildCatalog.Parse(SyntheticProfileJson);
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x200000, 0x5A5A1234u);
        ulong playerAddr = 0x2000_0000UL;
        ulong contractAddr = 0x2100_0000UL;
        ulong clauseAddr = 0x2200_0000UL;
        ram.AllocateRegion(playerAddr, 0x200);
        ram.AllocateRegion(contractAddr, 0x100);
        ram.AllocateRegion(clauseAddr, 0x40);

        ram.WriteInt32(playerAddr + 0x0Cu, 7);
        ram.WriteInt16(playerAddr + catalog.Abi.PlayerCondition, 9200);
        ram.WriteByte(playerAddr + catalog.Abi.PlayerMorale, 14);
        ram.WriteByte(playerAddr + catalog.Abi.PlayerPersonalityOffsets[PersonalityTrait.Professionalism], 12);
        ram.WriteInt32(contractAddr + catalog.Abi.ContractWage, 50_000);
        ram.WriteUInt32(contractAddr + catalog.Abi.ContractExpiryDate, SiBinaryCodec.EncodePackedDate(new DateOnly(2028, 6, 30)));
        ram.WriteByte(contractAddr + catalog.Abi.ContractSquadNumber, 18);
        ram.WriteInt32(clauseAddr, 4000);

        var player = new PlayerEntity
        {
            Address = playerAddr,
            PersonSubobjectAddress = playerAddr,
            ContractAddress = contractAddr,
            Id = 7,
            FirstName = "Test",
            LastName = "Player",
            Condition = 9200,
            Morale = 14,
            WageWeeklyEur = 50_000,
            ContractExpiry = new DateOnly(2028, 6, 30),
            SquadNumber = 18,
            PlayingTimeCode = 0x03,
        };
        player.Personality[(int)PersonalityTrait.Professionalism] = 12;
        var clause = new ContractClause { Address = clauseAddr, TypeCode = 0x20, AmountEur = 4000 };
        player.ContractClauses.Add(clause);

        using var session = new Fm27LiveSession(ram, catalog, catalog.Builds[0]);
        var ledger = new TransactionLedger();

        session.WritePlayerPersonality(player, ledger, PersonalityTrait.Professionalism, 19);
        session.WritePlayerStatus(player, ledger, condition: 10000, morale: 20);
        session.WritePlayerContract(player, ledger, wageWeeklyEur: 95_000, expiryDate: new DateOnly(2032, 6, 30), squadNumber: 10);
        session.WriteContractClauseAmount(player, ledger, clause, 12_500);

        Assert.True(ledger.PendingCount >= 6);
        int applied = ledger.CommitAll(ram);
        Assert.Equal(applied, ledger.PendingCount == 0 ? applied : -1);

        Assert.Equal((byte)19, ram.ReadByte(playerAddr + catalog.Abi.PlayerPersonalityOffsets[PersonalityTrait.Professionalism]));
        Assert.Equal((short)10000, ram.ReadInt16(playerAddr + catalog.Abi.PlayerCondition));
        Assert.Equal((byte)20, ram.ReadByte(playerAddr + catalog.Abi.PlayerMorale));
        Assert.Equal(95_000, ram.ReadInt32(contractAddr + catalog.Abi.ContractWage));
        Assert.Equal(new DateOnly(2032, 6, 30), SiBinaryCodec.DecodePackedDate(ram.ReadUInt32(contractAddr + catalog.Abi.ContractExpiryDate)));
        Assert.Equal((byte)10, ram.ReadByte(contractAddr + catalog.Abi.ContractSquadNumber));
        Assert.Equal(12_500, ram.ReadInt32(clauseAddr));
    }

    [Fact]
    public void LiveSessionClubFinanceAndFacilityWritersCommitToMemory()
    {
        var catalog = Fm27BuildCatalog.Parse(SyntheticProfileJson);
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x200000, 0x5A5A1234u);
        ulong clubAddr = 0x2300_0000UL;
        ulong finAddr = 0x2400_0000UL;
        ulong detAddr = 0x2500_0000UL;
        ulong attAddr = 0x2600_0000UL;
        ulong stadAddr = 0x2700_0000UL;
        ram.AllocateRegion(clubAddr, 0x200);
        ram.AllocateRegion(finAddr, 0x840);
        ram.AllocateRegion(detAddr, 0x160);
        ram.AllocateRegion(attAddr, 0x80);
        ram.AllocateRegion(stadAddr, 0x80);
        ram.WriteInt32(clubAddr + catalog.Abi.ClubId, 1099);

        var club = new ClubEntity
        {
            Address = clubAddr,
            FinanceAddress = finAddr,
            DetailsAddress = detAddr,
            AttendanceAddress = attAddr,
            StadiumAddress = stadAddr,
            Id = 1099,
            Name = "Milan",
            Reputation = 8650,
            Morale = 16,
            BalanceEur = 50_000_000,
            TransferBudgetEur = 12_000_000,
            SeasonTransferBudgetEur = 20_000_000,
            WageBudgetWeeklyEur = 2_000_000,
            TransferRevenueRetainedPct = 80,
            TrainingFacilities = 16,
            YouthFacilities = 16,
            JuniorCoaching = 15,
            YouthRecruitment = 17,
            CorporateFacilities = 16,
            YouthImportance = 12,
            YearFounded = 1899,
            AverageAttendance = 70_000,
            SeasonTicketHolders = 45_000,
            StadiumCapacity = 75_817,
        };

        using var session = new Fm27LiveSession(ram, catalog, catalog.Builds[0]);
        var ledger = new TransactionLedger();

        session.WriteClubFinances(club, ledger,
            balanceEur: 250_000_000,
            transferBudgetEur: 150_000_000,
            wageBudgetWeeklyEur: 4_500_000,
            transferRevenuePct: 100,
            matchdayTicketEur: 42.5f);
        session.WriteClubFacilitiesAndProfile(club, ledger,
            reputation: 9600,
            training: 20,
            youthFacilities: 20,
            juniorCoaching: 20,
            youthRecruitment: 20,
            avgAttendance: 80_000,
            stadiumCapacity: 90_000);

        Assert.Equal(11, ledger.PendingCount);
        ledger.CommitAll(ram);

        Assert.Equal(250_000_000, ram.ReadInt32(finAddr + catalog.Abi.ClubBalance));
        Assert.Equal(150_000_000, ram.ReadInt32(finAddr + catalog.Abi.ClubTransferBudget));
        Assert.Equal(4_500_000, ram.ReadInt32(finAddr + catalog.Abi.ClubWageBudget));
        Assert.Equal(100, ram.ReadInt32(finAddr + 0x7D0u));
        Assert.Equal((short)9600, ram.ReadInt16(clubAddr + 0x168u));
        Assert.Equal((byte)20, ram.ReadByte(detAddr + 0x120u));
        Assert.Equal((byte)20, ram.ReadByte(detAddr + 0x12Bu));
        Assert.Equal(80_000, ram.ReadInt32(attAddr + 0x68u));
        Assert.Equal(90_000, ram.ReadInt32(stadAddr + catalog.Abi.StadiumCapacity));
    }

    [Fact]
    public void PreferredMovesDiscoveryAndSubobjectWriteWorkCleanly()
    {
        const ulong ModBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x200000, 0x5A5A1234u);
        ulong heapTarget = 0x28C7_0000_0000UL;
        ram.AllocateRegion(heapTarget, 0x1000);

        // Build 30 synthetic PERSON subobject slices (0x130 bytes each):
        // +0x70 = personality (skipped), +0x88 = packed DOB (skipped), +0xA8 = valid readable ptr, +0xC0 = sparse 64-bit traits mask
        var slices = new List<ReadOnlyMemory<byte>>();
        ulong[] sampleMasks =
        [
            (ulong)(TraitFlag.LikesToBeatOffsideTrap | TraitFlag.TriesFirstTimeShots | TraitFlag.GetsCrowdGoing),
            (ulong)(TraitFlag.PlacesShots | TraitFlag.CutsInsideFromLeftWing | TraitFlag.RunsWithBallOften),
            (ulong)(TraitFlag.DictatesTempo | TraitFlag.PlaysOneTwos | TraitFlag.ComesDeepToGetBall),
            (ulong)(TraitFlag.PlaysBallWithFeet | TraitFlag.TriesLongRangePasses | TraitFlag.SwitchesBallToOtherFlank),
            (ulong)(TraitFlag.BringsBallOutOfDefence | TraitFlag.DoesNotDiveIntoTackles),
            (ulong)(TraitFlag.PossessesLongFlatThrow | TraitFlag.GetsForwardWheneverPossible),
            (ulong)(TraitFlag.PlacesShots | TraitFlag.PlayFootballForAsLongAsPossible | TraitFlag.LikesToBeatOffsideTrap),
            (ulong)(TraitFlag.MovesIntoChannels | TraitFlag.CrossesEarly),
        ];

        for (int i = 0; i < 30; i++)
        {
            byte[] buf = new byte[0x130];
            // +0xA8 valid heap pointer (should be rejected by readable pointer filter & dense 100%)
            System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(0xA8, 8), heapTarget + (uint)(i * 8));
            // +0xB0 nullable heap pointer (50% density, high popcount ~16..20, readable)
            if (i % 2 == 0)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(0xB0, 8), heapTarget + 0x400UL + (uint)(i * 8));
            // +0xC0 sparse trait mask (~50% players non-zero, 2-3 bits each)
            ulong mask = i < 16 ? sampleMasks[i % sampleMasks.Length] | (1UL << (i % 12)) : 0UL;
            System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(0xC0, 8), mask);
            // +0x118 dense packed dates
            System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(0x118, 8), 0x07EB_00B6_076C_0001UL + (uint)i);
            slices.Add(buf);
        }

        var skip = new HashSet<uint> { 0x68, 0x70, 0x88, 0xA8, 0x108 };
        uint ppmSubOff = Fm27AutoCalibrator.FindPreferredMovesOffset(ram, slices, skip);
        Assert.Equal(0xC0u, ppmSubOff);

        // Verify WritePlayerTraits resolves against PERSON subobject for both ACTUAL_PLAYER (0x288) and ACTUAL_PLAYER_AND_NON_PLAYER (0x380)
        string json = SyntheticProfileJson
            .Replace("\"preferredMoves\": \"0x58\"", "\"preferredMoves\": \"0x348\"")
            .Replace("\"playerVtables\": [\"0x2010\"]", "\"playerVtables\": [\"0x2010\", \"0x2018\"], \"playerSubobjectOffsets\": { \"0x2010\": \"0x288\", \"0x2018\": \"0x380\" }");
        var catalog = Fm27BuildCatalog.Parse(json);
        var build = catalog.Builds[0];

        ulong p1Base = 0x2000_0000_0000UL;
        ulong p1Sub = p1Base + 0x288UL;
        ulong p2Base = 0x2000_0010_0000UL;
        ulong p2Sub = p2Base + 0x380UL;
        ram.AllocateRegion(p1Base, 0x500);
        ram.AllocateRegion(p2Base, 0x500);
        ram.WriteInt32(p1Sub + 0x0Cu, 29179241);
        ram.WriteInt32(p2Sub + 0x0Cu, 7458500);

        var haaland = new PlayerEntity
        {
            Address = p1Base,
            PersonSubobjectAddress = p1Sub,
            Id = 29179241,
            FirstName = "Erling",
            LastName = "Haaland",
            Traits = TraitFlag.LikesToBeatOffsideTrap,
        };
        var messi = new PlayerEntity
        {
            Address = p2Base,
            PersonSubobjectAddress = p2Sub,
            Id = 7458500,
            FirstName = "Lionel",
            LastName = "Messi",
            Traits = TraitFlag.PlacesShots,
        };

        using var session = new Fm27LiveSession(ram, catalog, build);
        var ledger = new TransactionLedger();
        var nextHaaland = TraitFlag.LikesToBeatOffsideTrap | TraitFlag.TriesFirstTimeShots | TraitFlag.GetsCrowdGoing;
        var nextMessi = TraitFlag.PlacesShots | TraitFlag.PlaysOneTwos | TraitFlag.ComesDeepToGetBall;
        session.WritePlayerTraits(haaland, ledger, nextHaaland);
        session.WritePlayerTraits(messi, ledger, nextMessi);

        Assert.Equal(2, ledger.PendingCount);
        ledger.CommitAll(ram);

        // ACTUAL_PLAYER: base 0x288 + 0xC0 = base + 0x348 (sub + 0xC0)
        Assert.Equal((ulong)nextHaaland, ram.ReadUInt64(p1Sub + 0xC0UL));
        Assert.Equal((ulong)nextHaaland, ram.ReadUInt64(p1Base + 0x348UL));
        // ACTUAL_PLAYER_AND_NON_PLAYER: sub 0x380 + 0xC0 = base + 0x440 (not base + 0x348!)
        Assert.Equal((ulong)nextMessi, ram.ReadUInt64(p2Sub + 0xC0UL));
        Assert.Equal(0UL, ram.ReadUInt64(p2Base + 0x348UL));
    }

    [Fact]
    public void TryDecodePackedDateRejectsInvalidBytesAndSelfHealingGameDateFixesStaleRva()
    {
        // 1. Invalid raw packed date bytes must be rejected instead of falling back to 2026-01-01
        Assert.False(SiBinaryCodec.TryDecodePackedDate(0u, out _));
        Assert.False(SiBinaryCodec.TryDecodePackedDate(0x07EA0000u, out _)); // day = 0
        Assert.False(SiBinaryCodec.TryDecodePackedDate(0x07EA016Eu, out _)); // day = 366 in non-leap 2026
        Assert.True(SiBinaryCodec.TryDecodePackedDate(0x076C0001u, out var sentinel1900));
        Assert.Equal(new DateOnly(1900, 1, 1), sentinel1900);

        // 2. TryReadLiveGameDate returns null when DirectGameDateRva holds 0 or 1900-01-01 sentinel
        const ulong ModBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x200000, 0x77778888u);
        ram.AllocateRegion(ModBase + 0x1000UL, 0x200);
        ram.WriteUInt32(ModBase + 0x1000UL, 0u);
        ram.WriteUInt32(ModBase + 0x1004UL, 0x076C0001u);

        var cat = Fm27BuildCatalog.Parse(SyntheticProfileJson.Replace("\"gameDateRva\": \"0x1000\"", "\"gameDateRva\": \"0x0\", \"directGameDateRva\": \"0x1000\""));
        using var session = new Fm27LiveSession(ram, cat, cat.Builds[0]);
        Assert.Null(session.TryReadLiveGameDate());

        ram.WriteUInt32(ModBase + 0x1000UL, SiBinaryCodec.EncodePackedDate(new DateOnly(1900, 1, 1)));
        Assert.Null(session.TryReadLiveGameDate());

        ram.WriteUInt32(ModBase + 0x1000UL, SiBinaryCodec.EncodePackedDate(new DateOnly(2029, 4, 28)));
        Assert.Equal(new DateOnly(2029, 4, 28), session.TryReadLiveGameDate());

        // 3. Clustered contract date outlier rejection + Joshua Abe age at 28/04/2029
        var counts = new Dictionary<DateOnly, int>
        {
            [new DateOnly(2031, 7, 1)] = 1,   // future arranged transfer outlier
            [new DateOnly(2029, 4, 28)] = 2,
            [new DateOnly(2029, 4, 27)] = 18,
            [new DateOnly(2029, 4, 26)] = 55,
        };
        Assert.Equal(new DateOnly(2029, 4, 28), Fm27LiveSession.ComputeClusteredLatestDate(counts));

        var joshuaAbe = new PlayerEntity { Id = 1, FirstName = "Joshua", LastName = "Abe", DateOfBirth = new DateOnly(2010, 7, 17) };
        Assert.Equal(18, joshuaAbe.AgeAt(new DateOnly(2029, 4, 28)));
    }

    [Fact]
    public void V394CardonCoreGuardsRejectCorruptRamAndDetachCommitAndPreserveSubobjectFreezes()
    {
        const ulong ModBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x200000, 0x77778888u);
        ulong pAddr = 0x5200_0000UL;
        ulong pSub = 0x5200_2000UL;
        ram.AllocateRegion(pAddr, 0x200);
        ram.AllocateRegion(pSub, 0x100);
        ram.WriteInt32(pAddr + 0x10UL, 77);
        ram.WriteInt32(pSub + 0x0CUL, 77);
        ram.WriteByte(pAddr + 0x80UL, 60); // 12 * 5

        var cat = Fm27BuildCatalog.Parse(SyntheticProfileJson);
        using var session = new Fm27LiveSession(ram, cat, cat.Builds[0]);
        var player = new PlayerEntity { Address = pAddr, Id = 77, FirstName = "Guard", LastName = "Test" };
        player.SetAttr(Attr.Finishing, 12);

        // 1. Fail-closed PlayerGuard: even if RAM ID already changed before WritePlayerField, CommitAll must fail and NOT overwrite corrupted memory
        ram.WriteInt32(pAddr + 0x10UL, 999);
        var ledger = new TransactionLedger();
        Assert.True(session.WritePlayerField(player, ledger, Attr.Finishing, 19));
        Assert.Equal(0, ledger.CommitAll(ram));
        Assert.Equal(1, ledger.LastFailedCommitCount);
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal((byte)60, ram.ReadByte(pAddr + 0x80UL));

        // 2. CommitAll(null) refuses RAM-backed patches (keeps pending) while applying synthetic patches
        ram.WriteInt32(pAddr + 0x10UL, 77);
        var detachLedger = new TransactionLedger();
        Assert.True(session.WritePlayerField(player, detachLedger, Attr.Finishing, 18));
        detachLedger.Record(0xDEADUL, [1], [2], "Synthetic", isRamBacked: false);
        Assert.Equal(1, detachLedger.CommitAll(null)); // only synthetic applied
        Assert.Equal(1, detachLedger.LastFailedCommitCount);
        Assert.Equal(1, detachLedger.PendingCount); // RAM patch still pending

        // 3. FreezeRegistry.RebindToWorld uses PersonSubobjectAddress when present so Enforce keeps it alive
        var freezes = new FreezeRegistry();
        freezes.AddOrReplace(new FreezeEntry(77, player.DisplayName, pAddr + 0x4A, TransactionLedger.Int16Bytes(10000), "100% Fit", "Condition", true, new MemoryTargetGuard(pSub, 0x0C, 77)));
        var world = new WorldSnapshot { IsLiveProcess = true };
        world.Players.Add(new PlayerEntity { Id = 77, Address = pAddr, PersonSubobjectAddress = pSub, FirstName = "Guard", LastName = "Test" });
        Assert.Equal(1, freezes.RebindToWorld(world, session.Abi));
        ram.WriteInt16(pAddr + 0x4A, 7500);
        Assert.Equal(1, freezes.Enforce(ram));
        Assert.Equal((short)10000, ram.ReadInt16(pAddr + 0x4A));
    }

    [Fact]
    public void TransactionLedgerCommitAllVerifiesReadBackAndSeparatesRamFromSandboxCounts()
    {
        const ulong modBase = 0x1_4000_0000UL;
        using var ram = new SyntheticMemoryChannel(modBase, 0x1000, 0x12345678u);
        ulong writableAddr = 0x5300_0000UL;
        ram.AllocateRegion(writableAddr, 64);
        ram.WriteByte(writableAddr + 0x10UL, 50);

        var ledger = new TransactionLedger();
        // Empty commit reports zero counts cleanly
        Assert.Equal(0, ledger.CommitAll(ram));
        Assert.Equal(0, ledger.LastCommittedRamCount);
        Assert.Equal(0, ledger.LastCommittedSandboxCount);

        // Mixed RAM + Sandbox batch separates counts accurately and passes read-back
        ledger.Record(writableAddr + 0x10UL, [50], [95], "Finishing -> 19", isRamBacked: true);
        ledger.Record(0x1001UL, [1], [2], "Sandbox-only", isRamBacked: false);
        Assert.Equal(2, ledger.CommitAll(ram));
        Assert.Equal(1, ledger.LastCommittedRamCount);
        Assert.Equal(1, ledger.LastCommittedSandboxCount);
        Assert.Equal(0, ledger.LastFailedCommitCount);
        Assert.Equal((byte)95, ram.ReadByte(writableAddr + 0x10UL));
    }

    [Fact]
    public void StrictQaRegression_NullAbiRebindCommittedUndoGuardMassFallbackAndTacticVault()
    {
        // 1. FreezeRegistry.RebindToWorld(world, null) handles null ABI cleanly
        var freezes = new FreezeRegistry();
        freezes.AddOrReplace(new FreezeEntry(
            77,
            "Guard Test",
            0x5200_004AUL,
            TransactionLedger.Int16Bytes(10000),
            "100% Fit",
            "Condition",
            true,
            new MemoryTargetGuard(0x5200_2000UL, 0x0C, 77)));
        var world = new WorldSnapshot { IsLiveProcess = true };
        world.Players.Add(new PlayerEntity { Id = 77, Address = 0x5200_0000UL, PersonSubobjectAddress = 0x5200_2000UL });
        Assert.Equal(1, freezes.RebindToWorld(world, null));

        // 2. TransactionLedger.Undo(null) refuses to pop or revert a committed RAM-backed patch when disconnected
        const ulong modBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(modBase, 0x1000, 1);
        ulong addr = 0x5400_0010UL;
        ram.AllocateRegion(addr, 32);
        ram.WriteInt16(addr, 120);

        short caMirror = 120;
        var ledger = new TransactionLedger();
        ledger.Record(addr, TransactionLedger.Int16Bytes(120), TransactionLedger.Int16Bytes(190), "CA=190",
            onUndo: () => caMirror = 120, onRedo: () => caMirror = 190, isRamBacked: true);
        caMirror = 190;
        Assert.Equal(1, ledger.CommitAll(ram));
        Assert.True(ledger.CanUndo);

        Assert.Null(ledger.Undo(null));
        Assert.True(ledger.CanUndo);
        Assert.Equal((short)190, caMirror);
        Assert.Equal((short)190, ram.ReadInt16(addr));

        // 3. MassEditEngine with allowSandboxFallback: false skips non-RAM targets without mutating entity
        var liveOrUnmapped = new PlayerEntity { Id = 55, Ca = 130, Pa = 180 };
        var noOpLedger = new TransactionLedger();
        int modified = MassEditEngine.ApplyBatch([liveOrUnmapped], MassEditActionKind.MatchCaToPa, 0, null, noOpLedger, allowSandboxFallback: false);
        Assert.Equal(0, modified);
        Assert.Equal((short)130, liveOrUnmapped.Ca);
        Assert.Equal(0, noOpLedger.PendingCount);

        // 4. TacticVault persists Mentality, OptimizeRolesPerSlot, and CustomSlotRoleKeys
        string tmpVault = Path.Combine(Path.GetTempPath(), $"shinryo-tactics-{Guid.NewGuid():N}.json");
        try
        {
            var vault = new TacticVault(tmpVault);
            vault.SaveTactic(
                "Shinryo",
                "High Press 4231",
                "4-2-3-1",
                TacticalPresetKind.Gegenpress.ToString(),
                "QA regression check",
                null,
                null,
                mentality: TeamMentality.Attacking.ToString(),
                optimizeRolesPerSlot: true,
                customSlotRoleKeys: new Dictionary<int, string> { [10] = "ST:AF:A", [7] = "AMR:IF:A" });
            var listed = vault.List();
            Assert.Single(listed);
            Assert.Equal(TeamMentality.Attacking.ToString(), listed[0].Mentality);
            Assert.True(listed[0].OptimizeRolesPerSlot);
            Assert.NotNull(listed[0].CustomSlotRoleKeys);
            Assert.Equal("ST:AF:A", listed[0].CustomSlotRoleKeys![10]);
        }
        finally
        {
            if (File.Exists(tmpVault)) File.Delete(tmpVault);
        }
    }

    [Fact]
    public void StrictQaRound2Regression_AtomicRedoCommitLastBatchAndFreezeEnforceChannelDrop()
    {
        const ulong modBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(modBase, 0x2000, 1);
        ulong addr1 = 0x5500_0010UL;
        ulong addr2 = 0x5500_0020UL;
        ram.AllocateRegion(addr1, 64);
        ram.WriteInt16(addr1, 110);
        ram.WriteInt16(addr2, 220);

        // 1. CommitLastBatch commits only the latest batch and keeps earlier unrelated pending edits staged
        var ledger = new TransactionLedger();
        ledger.Record(addr1, TransactionLedger.Int16Bytes(110), TransactionLedger.Int16Bytes(175), "Unrelated pending");
        ledger.BeginBatch();
        ledger.Record(addr2, TransactionLedger.Int16Bytes(220), TransactionLedger.Int16Bytes(250), "Last batch item");
        ledger.EndBatch();
        Assert.Equal(1, ledger.CommitLastBatch(ram));
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal((short)110, ram.ReadInt16(addr1));
        Assert.Equal((short)250, ram.ReadInt16(addr2));

        // 2. Redo(null) refuses committed RAM patch without popping stack, mutating C# mirror, or demoting to pending
        short mirror2 = 250;
        var redoLedger = new TransactionLedger();
        redoLedger.Record(addr2, TransactionLedger.Int16Bytes(220), TransactionLedger.Int16Bytes(260), "CA=260",
            onUndo: () => mirror2 = 220, onRedo: () => mirror2 = 260, isRamBacked: true);
        mirror2 = 260;
        Assert.Equal(1, redoLedger.CommitAll(ram));
        Assert.NotNull(redoLedger.Undo(ram));
        Assert.Equal((short)220, mirror2);
        Assert.True(redoLedger.CanRedo);

        Assert.Null(redoLedger.Redo(null));
        Assert.True(redoLedger.CanRedo);
        Assert.Equal(0, redoLedger.PendingCount);
        Assert.Equal((short)220, mirror2);
        Assert.Equal((short)220, ram.ReadInt16(addr2));

        // 3. FreezeRegistry.Enforce does not purge freezes when channel turns !IsAlive mid-loop
        var freezes = new FreezeRegistry();
        freezes.AddOrReplace(new FreezeEntry(
            1, "Player1", addr1, TransactionLedger.Int16Bytes(10000), "Fit", "Condition", true,
            new MemoryTargetGuard(addr2, 0, 220)));
        freezes.AddOrReplace(new FreezeEntry(
            2, "Player2", addr1 + 4, TransactionLedger.Int16Bytes(10000), "Fit", "Condition", true,
            new MemoryTargetGuard(addr2, 0, 220)));
        using var dropChannel = new DropOnReadChannel(ram);
        Assert.Equal(0, freezes.Enforce(dropChannel));
        Assert.Equal(2, freezes.Entries.Count);
    }

    [Fact]
    public void PreReleaseQaRegression_CommitBatchEmptyDoesNotCommitEarlierPendingEdits()
    {
        const ulong modBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(modBase, 0x2000, 1);
        ulong addr1 = 0x5500_0010UL;
        ulong addr2 = 0x5500_0020UL;
        ram.AllocateRegion(addr1, 64);
        ram.WriteInt16(addr1, 110);
        ram.WriteInt16(addr2, 220);

        var ledger = new TransactionLedger();
        ledger.Record(addr1, TransactionLedger.Int16Bytes(110), TransactionLedger.Int16Bytes(180), "Unrelated staged edit");
        ledger.BeginBatch();
        int populatedBatchId = ledger.ActiveBatchId;
        ledger.Record(addr2, TransactionLedger.Int16Bytes(220), TransactionLedger.Int16Bytes(240), "Target batch edit");
        ledger.EndBatch();

        ledger.BeginBatch();
        int emptyBatchId = ledger.ActiveBatchId;
        ledger.EndBatch();

        Assert.Equal(0, ledger.CommitBatch(ram, emptyBatchId));
        Assert.Equal(2, ledger.PendingCount);
        Assert.Equal((short)110, ram.ReadInt16(addr1));
        Assert.Equal((short)220, ram.ReadInt16(addr2));

        Assert.Equal(1, ledger.CommitBatch(ram, populatedBatchId));
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal((short)110, ram.ReadInt16(addr1));
        Assert.Equal((short)240, ram.ReadInt16(addr2));

        // CommitAll writes each pending RAM patch exactly once (no double-write loop)
        using var countChannel = new WriteCountingChannel(ram);
        var singleWriteLedger = new TransactionLedger();
        singleWriteLedger.Record(addr1, TransactionLedger.Int16Bytes(110), TransactionLedger.Int16Bytes(190), "Write once 1");
        singleWriteLedger.Record(addr2, TransactionLedger.Int16Bytes(240), TransactionLedger.Int16Bytes(260), "Write once 2");
        Assert.Equal(2, singleWriteLedger.CommitAll(countChannel));
        Assert.Equal(2, countChannel.WriteCalls);
    }

    sealed class WriteCountingChannel(IMemoryChannel inner) : IMemoryChannel
    {
        public int WriteCalls { get; private set; }
        public bool IsAlive => inner.IsAlive;
        public ulong ModuleBase => inner.ModuleBase;
        public uint ModuleSize => inner.ModuleSize;
        public uint PeTimestamp => inner.PeTimestamp;
        public string ModuleName => inner.ModuleName;
        public bool TryReadBytes(ulong address, Span<byte> buffer) => inner.TryReadBytes(address, buffer);
        public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
        {
            WriteCalls++;
            return inner.TryWriteBytes(address, data);
        }
        public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => inner.EnumerateReadableRegions();
        public void Dispose() { }
    }

    sealed class DropOnReadChannel(IMemoryChannel inner) : IMemoryChannel
    {
        public bool IsAlive { get; private set; } = true;
        public ulong ModuleBase => inner.ModuleBase;
        public uint ModuleSize => inner.ModuleSize;
        public uint PeTimestamp => inner.PeTimestamp;
        public string ModuleName => inner.ModuleName;
        public bool TryReadBytes(ulong address, Span<byte> buffer)
        {
            IsAlive = false;
            return false;
        }
        public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data) => false;
        public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => inner.EnumerateReadableRegions();
        public void Dispose() { }
    }
}
