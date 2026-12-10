using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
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

    [Fact]
    public void Elf64AndroidItaniumRttiAndBuildIdResolveCleanly()
    {
        const ulong modBase = 0x70_0000_0000UL;
        const uint modSize = 0x20000u;
        using var ram = new SyntheticMemoryChannel(modBase, modSize, 0u, "libgame_plugin.so");
        ram.AllocateRegion(modBase, (int)modSize);

        // ELF64 little-endian header
        byte[] hdr = new byte[64];
        hdr[0] = 0x7F; hdr[1] = (byte)'E'; hdr[2] = (byte)'L'; hdr[3] = (byte)'F';
        hdr[4] = 2; // ELFCLASS64
        hdr[5] = 1; // ELFDATA2LSB
        hdr[6] = 1; // EV_CURRENT
        BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(16, 2), 3);    // ET_DYN
        BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(18, 2), 183);  // EM_AARCH64
        BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(32, 8), 64);   // e_phoff
        BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(54, 2), 56);   // e_phentsize
        BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(56, 2), 4);    // e_phnum
        Assert.True(ram.TryWriteBytes(modBase, hdr));

        void WritePhdr(int idx, uint pType, uint pFlags, ulong vaddr, ulong memsz)
        {
            byte[] ph = new byte[56];
            BinaryPrimitives.WriteUInt32LittleEndian(ph.AsSpan(0, 4), pType);
            BinaryPrimitives.WriteUInt32LittleEndian(ph.AsSpan(4, 4), pFlags);
            BinaryPrimitives.WriteUInt64LittleEndian(ph.AsSpan(16, 8), vaddr);
            BinaryPrimitives.WriteUInt64LittleEndian(ph.AsSpan(40, 8), memsz);
            Assert.True(ram.TryWriteBytes(modBase + 64UL + (ulong)(idx * 56), ph));
        }

        // Segment 0: RO (.rodata) at 0x0000..0x6000
        WritePhdr(0, 1u, 4u, 0x0000, 0x6000);
        // Segment 1: RX (.text) at 0x6000..0xA000
        WritePhdr(1, 1u, 5u, 0x6000, 0x4000);
        // Segment 2: RW (.data) at 0xA000..0xE000
        WritePhdr(2, 1u, 6u, 0xA000, 0x4000);
        // Segment 3: PT_NOTE (NT_GNU_BUILD_ID) at 0x1000
        WritePhdr(3, 4u, 4u, 0x1000, 36);

        // Write NT_GNU_BUILD_ID note at modBase + 0x1000
        byte[] note = new byte[36];
        BinaryPrimitives.WriteUInt32LittleEndian(note.AsSpan(0, 4), 4);  // namesz ("GNU\0")
        BinaryPrimitives.WriteUInt32LittleEndian(note.AsSpan(4, 4), 20); // descsz (SHA-1)
        BinaryPrimitives.WriteUInt32LittleEndian(note.AsSpan(8, 4), 3);  // NT_GNU_BUILD_ID
        note[12] = (byte)'G'; note[13] = (byte)'N'; note[14] = (byte)'U'; note[15] = 0;
        for (int i = 0; i < 20; i++) note[16 + i] = (byte)(0xA1 + i);
        Assert.True(ram.TryWriteBytes(modBase + 0x1000UL, note));

        // Write Itanium RTTI name + type_info + vtable (with PAC upper bits on function pointer)
        const uint nameRva = 0x2000u;
        const uint tiRva = 0x2400u;
        const uint vtSlotRva = 0x2810u; // [offset_to_top @ 0x2800, rtti_ptr @ 0x2808, slot0 @ 0x2810]
        const uint fnRva = 0x6200u;
        byte[] mangled = Encoding.ASCII.GetBytes("N2FM6PLAYER6PERSON6PLAYER10PLAYER_IMPE\0");
        Assert.True(ram.TryWriteBytes(modBase + nameRva, mangled));
        ram.WriteUInt64(modBase + tiRva, modBase + 0x2100UL);       // type_info vtable ptr
        ram.WriteUInt64(modBase + tiRva + 8UL, modBase + nameRva);  // __type_name ptr
        ram.WriteUInt64(modBase + vtSlotRva - 16UL, unchecked((ulong)-0x288L)); // subobject offset_to_top
        ram.WriteUInt64(modBase + vtSlotRva - 8UL, modBase + tiRva); // RTTI type_info ptr
        // Slot 0 & Slot 1 inside .text with simulated ARM64 PAC tag in upper 16 bits
        ram.WriteUInt64(modBase + vtSlotRva, (0xAB12UL << 48) | (modBase + fnRva));
        ram.WriteUInt64(modBase + vtSlotRva + 8UL, (0xCD34UL << 48) | (modBase + fnRva + 0x40UL));

        Assert.True(Fm27RuntimeScanner.IsElf64Module(ram));
        Assert.True(Fm27RuntimeScanner.IsItaniumAbiModule(ram));
        Assert.False(Fm27RuntimeScanner.IsMachO64Module(ram));

        uint buildId = Fm27RuntimeScanner.ReadElfBuildIdFingerprint(ram);
        Assert.NotEqual(0u, buildId);

        var sections = Fm27RuntimeScanner.ReadPeSections(ram);
        Assert.Contains(sections, s => s.Name == ".rodata");
        Assert.Contains(sections, s => s.Name == ".text");
        Assert.Contains(sections, s => s.Name == ".data");

        var rtti = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(ram, sections);
        Assert.Contains(rtti, d => d.MangledName.Contains("PLAYER_IMP", StringComparison.Ordinal));

        var vtables = Fm27RuntimeScanner.ResolveVtablesFromRtti(ram, sections, rtti);
        var match = Assert.Single(vtables, v => v.MangledName.Contains("PLAYER_IMP", StringComparison.Ordinal));
        Assert.Equal(vtSlotRva, match.VtableRva);
        Assert.Equal(0x288u, match.SubobjectOffset);
    }

    [Fact]
    public void PagedMemoryChannelCachesReadsAndInvalidatesOnWrite()
    {
        const ulong modBase = 0x1_4000_0000UL;
        using var inner = new SyntheticMemoryChannel(modBase, 0x4000, 0x1111u);
        inner.AllocateRegion(modBase, 0x4000);
        for (int i = 0; i < 0x3000; i++)
            inner.WriteByte(modBase + (ulong)i, (byte)(i & 0xFF));

        using var counter = new ReadWriteCountingChannel(inner);
        using var paged = new PagedMemoryChannel(counter, maxPages: 64);

        // 20 reads inside the same 4KB page -> only 1 underlying page read
        for (int i = 0; i < 20; i++)
            Assert.Equal((byte)(i * 7), paged.ReadByte(modBase + (ulong)(i * 7)));
        Assert.Equal(1, counter.ReadCalls);

        // Cross-page boundary read at 0x0FFE..0x1005
        byte[] cross = new byte[6];
        Assert.True(paged.TryReadBytes(modBase + 0x0FFEUL, cross));
        Assert.Equal([0xFE, 0xFF, 0x00, 0x01, 0x02, 0x03], cross);
        Assert.Equal(2, counter.ReadCalls);

        // Write-through invalidates cached page so read-back sees the live byte immediately
        Assert.True(paged.TryWriteBytes(modBase + 0x0010UL, [0xDE, 0xAD, 0xBE, 0xEF]));
        Assert.Equal(1, counter.WriteCalls);
        byte[] verify = new byte[4];
        Assert.True(paged.TryReadBytes(modBase + 0x0010UL, verify));
        Assert.Equal([0xDE, 0xAD, 0xBE, 0xEF], verify);
        Assert.Equal(3, counter.ReadCalls);

        // Explicit cache invalidation forces fresh read
        paged.InvalidateCache();
        Assert.Equal((byte)0xDE, paged.ReadByte(modBase + 0x0010UL));
        Assert.Equal(4, counter.ReadCalls);
    }

    [Fact]
    public async Task GdbRspMemoryChannelLoopbackReadWriteRleRegionsAndModuleDiscovery()
    {
        const ulong modBase = 0x1_0400_0000UL;
        byte[] backing = new byte[0x4000];
        // Embed a valid Mach-O 64-bit header with LC_SEGMENT_64 (__TEXT) + LC_UUID at modBase
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(0, 4), 0xFEEDFACFu);
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(16, 4), 2);  // ncmds
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(20, 4), 96); // sizeofcmds
        // Cmd 0: LC_SEGMENT_64 (0x19) size 72 at offset 32
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(32, 4), 0x19u);
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(36, 4), 72u);
        Encoding.ASCII.GetBytes("__TEXT").CopyTo(backing.AsSpan(40));
        BinaryPrimitives.WriteUInt64LittleEndian(backing.AsSpan(56, 8), modBase);
        BinaryPrimitives.WriteUInt64LittleEndian(backing.AsSpan(64, 8), 0x4000UL);
        // Cmd 1: LC_UUID (0x1B) size 24 at offset 104
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(104, 4), 0x1Bu);
        BinaryPrimitives.WriteUInt32LittleEndian(backing.AsSpan(108, 4), 24u);
        for (int i = 0; i < 16; i++) backing[112 + i] = (byte)(0x31 + i);
        // Sample data at +0x1000
        backing[0x1000] = 0x00; backing[0x1001] = 0x00; backing[0x1002] = 0x00; backing[0x1003] = 0x00;
        backing[0x1004] = 0x7A; backing[0x1005] = 0x5B;

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var serverTask = Task.Run(() =>
        {
            using var client = listener.AcceptTcpClient();
            using var stream = client.GetStream();
            bool noAck = false;
            while (!cts.IsCancellationRequested)
            {
                int b = stream.ReadByte();
                if (b < 0) break;
                if (b != '$') continue;
                var sb = new StringBuilder();
                while (true)
                {
                    int c = stream.ReadByte();
                    if (c < 0 || c == '#') break;
                    sb.Append((char)c);
                }
                stream.ReadByte(); stream.ReadByte();
                if (!noAck) stream.WriteByte((byte)'+');

                string cmd = sb.ToString();
                string reply;
                if (cmd == "QStartNoAckMode")
                {
                    reply = "OK";
                    noAck = true;
                }
                else if (cmd.StartsWith("qXfer:libraries-macho:read", StringComparison.Ordinal))
                {
                    reply = $"l<library-list-macho><library name=\"game_plugin\" lm=\"0x{modBase:x}\"/></library-list-macho>";
                }
                else if (cmd.StartsWith("qMemoryRegionInfo:", StringComparison.Ordinal))
                {
                    ulong req = ulong.Parse(cmd["qMemoryRegionInfo:".Length..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    reply = req < modBase + 0x4000UL
                        ? $"start:{modBase:x};size:4000;permissions:rw;"
                        : "E01";
                }
                else if (cmd.StartsWith('m'))
                {
                    var parts = cmd[1..].Split(',');
                    ulong addr = ulong.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int len = int.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (addr < modBase || addr + (ulong)len > modBase + (ulong)backing.Length)
                    {
                        reply = "E01";
                    }
                    else if (addr == modBase + 0x1000UL && len == 6)
                    {
                        // Return RLE-compressed zero run ("0*$" = '0' + 7 repeats = eight '0's = 4 zero bytes) + "7a5b"
                        reply = "0*$7a5b";
                    }
                    else
                    {
                        reply = Convert.ToHexString(backing, (int)(addr - modBase), len).ToLowerInvariant();
                    }
                }
                else if (cmd.StartsWith('M'))
                {
                    int colon = cmd.IndexOf(':');
                    var meta = cmd[1..colon].Split(',');
                    ulong addr = ulong.Parse(meta[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte[] bytes = Convert.FromHexString(cmd[(colon + 1)..]);
                    if (addr >= modBase && addr + (ulong)bytes.Length <= modBase + (ulong)backing.Length)
                    {
                        bytes.CopyTo(backing.AsSpan((int)(addr - modBase)));
                        reply = "OK";
                    }
                    else reply = "E01";
                }
                else reply = "";

                byte[] pkt = Encoding.ASCII.GetBytes(GdbRspMemoryChannel.FramePacket(reply));
                stream.Write(pkt, 0, pkt.Length);
                stream.Flush();
            }
        });

        using (var chan = GdbRspMemoryChannel.ConnectTcp("127.0.0.1", port))
        {
            Assert.True(chan.IsAlive);
            Assert.Equal(modBase, chan.ModuleBase);
            Assert.True(chan.ModuleSize >= 0x4000u);
            Assert.NotEqual(0u, chan.PeTimestamp);

            // RLE read
            byte[] rleBuf = new byte[6];
            Assert.True(chan.TryReadBytes(modBase + 0x1000UL, rleBuf));
            Assert.Equal([0x00, 0x00, 0x00, 0x00, 0x7A, 0x5B], rleBuf);

            // Write + read-back
            Assert.True(chan.TryWriteBytes(modBase + 0x1200UL, [0x11, 0x22, 0x33, 0x44]));
            byte[] wb = new byte[4];
            Assert.True(chan.TryReadBytes(modBase + 0x1200UL, wb));
            Assert.Equal([0x11, 0x22, 0x33, 0x44], wb);

            // Unmapped E01 returns false without marking session dead
            byte[] bad = new byte[4];
            Assert.False(chan.TryReadBytes(0x9999_0000UL, bad));
            Assert.True(chan.IsAlive);

            // Regions enumeration
            var regs = chan.EnumerateReadableRegions();
            var r = Assert.Single(regs);
            Assert.Equal(modBase, r.BaseAddress);
            Assert.True(r.IsWritable);
        }

        cts.Cancel();
        await serverTask.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task UsbmuxdClientLoopbackListsDevicesAndOpensTunnelInNetworkByteOrder()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        ushort capturedWirePort = 0;

        var serverTask = Task.Run(() =>
        {
            for (int conn = 0; conn < 2; conn++)
            {
                using var client = listener.AcceptTcpClient();
                using var stream = client.GetStream();
                byte[] hdr = new byte[16];
                int read = 0;
                while (read < 16)
                {
                    int n = stream.Read(hdr, read, 16 - read);
                    if (n <= 0) return;
                    read += n;
                }
                int totalLen = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0, 4));
                byte[] body = new byte[totalLen - 16];
                read = 0;
                while (read < body.Length)
                {
                    int n = stream.Read(body, read, body.Length - read);
                    if (n <= 0) return;
                    read += n;
                }
                string reqXml = Encoding.UTF8.GetString(body);
                uint tag = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(12, 4));

                if (reqXml.Contains("ListDevices", StringComparison.Ordinal))
                {
                    string respXml = """
                        <?xml version="1.0" encoding="UTF-8"?>
                        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                        <plist version="1.0"><dict>
                          <key>DeviceList</key>
                          <array><dict>
                            <key>DeviceID</key><integer>42</integer>
                            <key>Properties</key><dict>
                              <key>ConnectionType</key><string>USB</string>
                              <key>ProductID</key><integer>4776</integer>
                              <key>SerialNumber</key><string>00008130-0011223344556677</string>
                            </dict>
                          </dict></array>
                        </dict></plist>
                        """;
                    WriteMuxPacket(stream, tag, respXml);
                }
                else if (reqXml.Contains("Connect", StringComparison.Ordinal))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(reqXml, @"<key>PortNumber</key>\s*<integer>(\d+)</integer>");
                    if (m.Success) capturedWirePort = ushort.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);

                    string okXml = """
                        <?xml version="1.0" encoding="UTF-8"?>
                        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                        <plist version="1.0"><dict>
                          <key>MessageType</key><string>Result</string>
                          <key>Number</key><integer>0</integer>
                        </dict></plist>
                        """;
                    WriteMuxPacket(stream, tag, okXml);

                    // Upgraded raw tunnel check: echo 4 bytes back
                    byte[] ping = new byte[4];
                    if (stream.Read(ping, 0, 4) == 4)
                    {
                        stream.Write(ping, 0, 4);
                        stream.Flush();
                    }
                }
            }
        });

        static void WriteMuxPacket(Stream s, uint tag, string xml)
        {
            byte[] b = Encoding.UTF8.GetBytes(xml);
            byte[] h = new byte[16];
            BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0, 4), (uint)(16 + b.Length));
            BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4, 4), 1);
            BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(8, 4), 8);
            BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(12, 4), tag);
            s.Write(h, 0, 16);
            s.Write(b, 0, b.Length);
            s.Flush();
        }

        var iosList = UsbMobileDiscovery.DiscoverIosDevices(usbmuxPortOverride: port);
        var ios = Assert.Single(iosList);
        Assert.Equal(UsbDevicePlatform.Ios, ios.Platform);
        Assert.Equal(42, ios.UsbmuxDeviceId);
        Assert.Contains("iPhone", ios.DisplayName);

        using var tunnel = UsbmuxdClient.OpenUsbTunnel(42, 12345, timeoutMs: 2000, tcpPortOverride: port);
        Assert.NotNull(tunnel);
        tunnel!.Write([0x46, 0x4D, 0x32, 0x37], 0, 4);
        tunnel.Flush();
        byte[] echo = new byte[4];
        Assert.Equal(4, tunnel.Read(echo, 0, 4));
        Assert.Equal([0x46, 0x4D, 0x32, 0x37], echo);

        // Verify PortNumber was network-byte-order swapped: 12345 (0x3039) -> 0x3930 (14640)
        Assert.Equal((ushort)0x3930, capturedWirePort);
        await serverTask.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void UsbMobileDiscoveryParsesAdbDevicesAndProcMapsCleanly()
    {
        string adbOut = """
            * daemon not running; starting now at tcp:5037
            * daemon started successfully
            List of devices attached
            R5CW10ABCD     device usb:1-1 product:dm3q model:SM_S918B device:dm3q transport_id:2
            emulator-5554  unauthorized transport_id:3
            192.168.1.9:5555 offline
            """;
        var devs = UsbMobileDiscovery.ParseAdbDevicesOutput(adbOut);
        Assert.Equal(3, devs.Count);
        Assert.Equal("R5CW10ABCD", devs[0].Id);
        Assert.Equal("SM S918B", devs[0].DisplayName);
        Assert.True(devs[0].IsAuthorized);
        Assert.False(devs[1].IsAuthorized);
        Assert.Contains("Allow USB Debugging", devs[1].TransportHint);
        Assert.False(devs[2].IsAuthorized);

        string maps = """
            7a10000000-7a10200000 r--p 00000000 fd:00 1001 /data/app/com.sega.score.touch/lib/arm64/libgame_plugin.so (deleted)
            7a10200000-7a10800000 r-xp 00200000 fd:00 1001 /data/app/com.sega.score.touch/lib/arm64/libgame_plugin.so (deleted)
            7a10800000-7a10900000 rw-p 00800000 fd:00 1001 /data/app/com.sega.score.touch/lib/arm64/libgame_plugin.so (deleted)
            7a20000000-7a20010000 ---p 00000000 00:00 0    [anon:guard]
            7a30000000-7a31000000 rw-p 00000000 00:00 0    [anon:scudo:primary]
            """;
        AdbRootMemoryChannel.ParseProcMaps(maps, null, out ulong modBase, out uint modSize, out string modName, out var regions);
        Assert.Equal(0x7a10000000UL, modBase);
        Assert.Equal(0x900000u, modSize);
        Assert.Equal("libgame_plugin.so", modName);
        Assert.Equal(4, regions.Count); // excludes ---p guard page
        Assert.Contains(regions, r => r.BaseAddress == 0x7a30000000UL && r.IsWritable);
    }

    [Fact]
    public async Task CartonQaRegressions_UncachedGuardValidationChunkedXferAndBadPrefsType()
    {
        // 1. ValidateGuard bypasses PagedMemoryChannel cache so mutated remote player ID is detected immediately
        const ulong modBase = 0x1_0400_0000UL;
        using var backing = new SyntheticMemoryChannel(modBase, 0x4000, 0x2222u);
        backing.AllocateRegion(modBase, 0x4000);
        ulong objAddr = modBase + 0x1000UL;
        backing.WriteInt32(objAddr + 0x0CUL, 777);

        using var paged = new PagedMemoryChannel(backing, maxPages: 64, ttlMs: 30_000);
        // Prime the 4KB page cache
        Assert.Equal(777, paged.ReadInt32(objAddr + 0x0CUL));
        // Mutate underlying RAM out-of-band (simulating game reallocating the player object on device)
        backing.WriteInt32(objAddr + 0x0CUL, 999);
        // Cached read still sees 777, but ValidateGuard MUST read uncached and reject 777!
        Assert.Equal(777, paged.ReadInt32(objAddr + 0x0CUL));
        Assert.False(TransactionLedger.ValidateGuard(paged, new MemoryTargetGuard(objAddr, 0x0Cu, 777)));
        Assert.True(TransactionLedger.ValidateGuard(paged, new MemoryTargetGuard(objAddr, 0x0Cu, 999)));

        // 2. GdbRspMemoryChannel handles chunked 'm' qXfer + <mach-header address=.../> child element + 0x7D escape
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string fullLibXml = "<library-list-macho><library name=\"libfoo.dylib\"><mach-header address=\"0x100000000\"/></library>" +
                            "<library name=\"game_plugin\"><mach-header address=\"0x108000000\"/></library></library-list-macho>";
        var srvTask = Task.Run(() =>
        {
            using var cli = listener.AcceptTcpClient();
            using var st = cli.GetStream();
            bool noAck = false;
            while (true)
            {
                int b = st.ReadByte();
                if (b < 0) break;
                if (b != '$') continue;
                var sb = new StringBuilder();
                while (true)
                {
                    int c = st.ReadByte();
                    if (c < 0 || c == '#') break;
                    sb.Append((char)c);
                }
                st.ReadByte(); st.ReadByte();
                if (!noAck) st.WriteByte((byte)'+');
                string cmd = sb.ToString();
                string reply = "";
                if (cmd == "QStartNoAckMode") { reply = "OK"; noAck = true; }
                else if (cmd.StartsWith("qXfer:libraries-macho:read::", StringComparison.Ordinal))
                {
                    string range = cmd["qXfer:libraries-macho:read::".Length..];
                    int off = int.Parse(range.Split(',')[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (off == 0) reply = "m" + fullLibXml[..60];
                    else if (off < fullLibXml.Length) reply = "l" + fullLibXml[off..];
                    else reply = "l";
                }
                else if (cmd.StartsWith('m')) reply = "E01";
                else if (cmd.StartsWith("qMemoryRegionInfo:", StringComparison.Ordinal)) reply = "E01";

                byte[] pkt = Encoding.ASCII.GetBytes(GdbRspMemoryChannel.FramePacket(reply));
                st.Write(pkt, 0, pkt.Length);
                st.Flush();
            }
        });

        using (var gdb = GdbRspMemoryChannel.ConnectTcp("127.0.0.1", port))
        {
            Assert.Equal(0x1_0800_0000UL, gdb.ModuleBase);
        }
        await srvTask.WaitAsync(TimeSpan.FromSeconds(2));

        // 3. UserPreferences.Load survives one bad JSON type without wiping valid fields
        string tmpPrefs = Path.Combine(Path.GetTempPath(), $"shinryo-prefs-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tmpPrefs, """
                {
                  "language": "English",
                  "edition": "Touch",
                  "lastUsbPort": "not-an-int",
                  "lastUsbHost": "127.0.0.1"
                }
                """);
            var p = UserPreferences.Load(tmpPrefs);
            Assert.Equal(UiLanguage.English, p.Language);
            Assert.Equal(FmEditionMode.Touch, p.Edition);
            Assert.Equal(12345, p.LastUsbPort); // fallback default, file NOT wiped
        }
        finally
        {
            if (File.Exists(tmpPrefs)) File.Delete(tmpPrefs);
        }

        // 4. Desktop vs FM Touch (Android ELF64 & iOS Mach-O64) ABI profile path isolation + batched Android probe + copyable helper commands
        Assert.NotEqual(Fm27RuntimeScanner.UserProfilePath, Fm27RuntimeScanner.TouchAndroidUserProfilePath);
        Assert.NotEqual(Fm27RuntimeScanner.UserProfilePath, Fm27RuntimeScanner.TouchIosUserProfilePath);
        Assert.NotEqual(Fm27RuntimeScanner.TouchAndroidUserProfilePath, Fm27RuntimeScanner.TouchIosUserProfilePath);
        Assert.Equal(Fm27RuntimeScanner.UserProfilePath, Fm27RuntimeScanner.ResolveProfilePath(backing));
        Assert.NotEqual(Fm27RuntimeScanner.UserProfilePath, Fm27RuntimeScanner.ResolveProfilePath(paged));

        var baseAndroid = new UsbMobileDevice("R5CW10ABCD", "SM S918B", UsbDevicePlatform.Android, "Android", "device", true, false, null, null, "");
        string batchOut = """
            __OS__:14
            __ID__:uid=2000(shell) gid=2000(shell)
            __SUC__:uid=0(root) gid=0(root)
            __SU0__:
            __PS__
            __FM__:com.sega.score.touch:18422
            """;
        var enriched = UsbMobileDiscovery.ParseAndroidDeviceProbe(baseAndroid, batchOut);
        Assert.Equal("Android 14", enriched.OsVersion);
        Assert.True(enriched.HasRootOrDebugBridge);
        Assert.Equal("com.sega.score.touch", enriched.DetectedGamePackage);
        Assert.Equal(18422, enriched.DetectedGamePid);

        string fwdCmd = UsbMobileDiscovery.BuildAndroidForwardCommand(enriched, 23456);
        Assert.Contains("-s R5CW10ABCD", fwdCmd);
        Assert.Contains("tcp:23456", fwdCmd);
        string gdbCmd = UsbMobileDiscovery.BuildAndroidGdbServerCommand(enriched, 23456);
        Assert.Contains("--attach 18422", gdbCmd);

        var iosSample = new UsbMobileDevice("00008130-ABCD", "iPhone (USB)", UsbDevicePlatform.Ios, "iOS / iPadOS", "usb", true, false, null, null, "", 42);
        Assert.Contains("--udid 00008130-ABCD", UsbMobileDiscovery.BuildIosPymobileCommand(iosSample, 23456));
        Assert.Contains("-u 00008130-ABCD", UsbMobileDiscovery.BuildIosIproxyCommand(iosSample, 23456));

        // 5. Passive ProbePort detects active loopback listener WITHOUT triggering a TCP accept (never kills single-session gdbserver/debugserver)
        using var passiveListener = new TcpListener(IPAddress.Loopback, 0);
        passiveListener.Start();
        int passivePort = ((IPEndPoint)passiveListener.LocalEndpoint).Port;
        Assert.True(GdbRspMemoryChannel.ProbePort("127.0.0.1", passivePort));
        Assert.False(passiveListener.Pending());
    }

    [Fact]
    public async Task Round6Qa_BasenameRegex_PsFallback_LowestPid_AndAsyncUsbLedger()
    {
        // 1. Parent bundle path "Football Manager 27 Touch.app/Frameworks/libswiftCore.dylib" must NEVER shadow real binary
        const string iosXml = """
            <library-list-macho version="1.0">
              <library name="/var/containers/Bundle/Application/UUID/Football Manager 27 Touch.app/Frameworks/libswiftCore.dylib"><mach-header address="0x101000000"/></library>
              <library name="/var/containers/Bundle/Application/UUID/Football Manager 27 Touch.app/Frameworks/UnityFramework.framework/UnityFramework"><mach-header address="0x105500000"/></library>
              <library name="/var/containers/Bundle/Application/UUID/Football Manager 27 Touch.app/Football Manager 27 Touch"><mach-header address="0x104000000"/></library>
            </library-list-macho>
            """;
        Assert.Equal(0x105500000UL, GdbRspMemoryChannel.ParseMainModuleBaseFromLibraryXml(iosXml, "game_plugin"));

        const string androidXml = """
            <library-list-svr4 version="1.0">
              <library name="/data/app/~~abc==/FM27Touch-123/lib/arm64/libc++_shared.so" lm="0x7000010000"/>
              <library name="/data/app/~~abc==/FM27Touch-123/lib/arm64/libunity.so" lm="0x7000020000"/>
              <library name="/data/app/~~abc==/FM27Touch-123/lib/arm64/libgame_plugin.so" lm="0x7000090000"/>
            </library-list-svr4>
            """;
        Assert.Equal(0x7000090000UL, GdbRspMemoryChannel.ParseMainModuleBaseFromLibraryXml(androidXml, "game_plugin"));

        // 2. Multiple PIDs from pidof pick lowest valid PID; __PS__ fallback handles both ps -A and legacy toolbox ps
        var baseDev = new UsbMobileDevice("SER-R6", "Galaxy Tab", UsbDevicePlatform.Android, "Android", "device", true, false, null, null, "");
        var multiPid = UsbMobileDiscovery.ParseAndroidDeviceProbe(baseDev, "__OS__:14\n__ID__:uid=2000(shell)\n__FM__:com.sega.score.touch:19402 4120 12888\n");
        Assert.Equal(4120, multiPid.DetectedGamePid);

        var psModern = UsbMobileDiscovery.ParseAndroidDeviceProbe(baseDev, "__OS__:12\n__ID__:uid=2000(shell)\n__PS__\n  8844 com.sega.score.touch\n  6102 com.sega.score.touch\n");
        Assert.Equal("com.sega.score.touch", psModern.DetectedGamePackage);
        Assert.Equal(6102, psModern.DetectedGamePid);

        var psLegacy = UsbMobileDiscovery.ParseAndroidDeviceProbe(baseDev, "__OS__:9\n__ID__:uid=0(root)\n__PS__\nu0_a211  7315  612  1540000 220000 SyS_epoll_ 00000000 S com.netflix.NGP.FootballManagerMobile\n");
        Assert.True(psLegacy.HasRootOrDebugBridge);
        Assert.Equal("com.netflix.NGP.FootballManagerMobile", psLegacy.DetectedGamePackage);
        Assert.Equal(7315, psLegacy.DetectedGamePid);

        // 3. Async CommitAllAsync / UndoAsync / RedoAsync work cleanly over PagedMemoryChannel and invoke callbacks
        const ulong baseAddr = 0x7100000000UL;
        using var backing = new SyntheticMemoryChannel(baseAddr, 0x2000, 0x1u, "libgame_plugin.so");
        backing.AllocateRegion(baseAddr, 0x2000);
        backing.WriteUInt32(baseAddr + 0x100, 777u);
        backing.WriteInt16(baseAddr + 0x120, 120);
        using var paged = new PagedMemoryChannel(backing);

        var ledger = new TransactionLedger();
        short modelCa = 120;
        var guard = new MemoryTargetGuard(baseAddr + 0x100, 0, 777);
        ledger.Record(baseAddr + 0x120, TransactionLedger.Int16Bytes(120), TransactionLedger.Int16Bytes(190), "CA 120->190",
            onUndo: () => modelCa = 120, onRedo: () => modelCa = 190, isRamBacked: true, guard: guard);
        modelCa = 190;

        int committed = await ledger.CommitAllAsync(paged);
        Assert.Equal(1, committed);
        Assert.Equal((short)190, backing.ReadInt16(baseAddr + 0x120));

        var undone = await ledger.UndoAsync(paged);
        Assert.NotNull(undone);
        Assert.Equal((short)120, modelCa);
        Assert.Equal((short)120, backing.ReadInt16(baseAddr + 0x120));

        var redone = await ledger.RedoAsync(paged);
        Assert.NotNull(redone);
        Assert.Equal((short)190, modelCa);
        Assert.Equal((short)190, backing.ReadInt16(baseAddr + 0x120));
    }

    [Fact]
    public async Task Round7CarbonQa_GdbPartialReads_MalformedRle_AndLedgerConcurrentEpochGuards()
    {
        // 1. DecodeRspRle fails closed on malformed RLE (leading '*', trailing '*', invalid repeat count)
        Assert.Equal("", GdbRspMemoryChannel.DecodeRspRle("*$abc"));
        Assert.Equal("", GdbRspMemoryChannel.DecodeRspRle("00*"));
        Assert.Equal("", GdbRspMemoryChannel.DecodeRspRle("0*\x1D")); // 29 - 29 == 0 -> invalid

        // 2. GdbRspMemoryChannel negotiates qSupported:PacketSize and loops over partial 'm' replies
        const ulong modBase = 0x1_0400_0000UL;
        byte[] backingBytes = new byte[256];
        for (int i = 0; i < backingBytes.Length; i++) backingBytes[i] = (byte)((i * 13 + 7) & 0xFF);

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(() =>
        {
            using var client = listener.AcceptTcpClient();
            using var stream = client.GetStream();
            bool noAck = false;
            while (true)
            {
                int ch = stream.ReadByte();
                if (ch < 0) break;
                if (ch != '$') continue;
                var sb = new StringBuilder();
                while (true)
                {
                    int b = stream.ReadByte();
                    if (b < 0 || b == '#') break;
                    sb.Append((char)b);
                }
                if (stream.ReadByte() < 0 || stream.ReadByte() < 0) break;
                if (!noAck) stream.WriteByte((byte)'+');

                string cmd = sb.ToString();
                string reply;
                if (cmd == "QStartNoAckMode") { noAck = true; reply = "OK"; }
                else if (cmd.StartsWith("qSupported", StringComparison.Ordinal)) { reply = "PacketSize=200;QStartNoAckMode+"; }
                else if (cmd.StartsWith('m'))
                {
                    var parts = cmd[1..].Split(',');
                    ulong addr = ulong.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int reqLen = int.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    // Simulate a stub that caps every 'm' response to at most 16 bytes (partial reply!)
                    int serveLen = Math.Min(16, Math.Min(reqLen, (int)(modBase + (ulong)backingBytes.Length - addr)));
                    reply = serveLen > 0
                        ? Convert.ToHexString(backingBytes, (int)(addr - modBase), serveLen).ToLowerInvariant()
                        : "E01";
                }
                else reply = "";

                byte[] pkt = Encoding.ASCII.GetBytes(GdbRspMemoryChannel.FramePacket(reply));
                stream.Write(pkt, 0, pkt.Length);
                stream.Flush();
            }
        });

        using (var chan = GdbRspMemoryChannel.ConnectTcp("127.0.0.1", port, moduleBase: modBase, moduleSize: 256, moduleName: "game_plugin"))
        {
            byte[] readBuf = new byte[128];
            Assert.True(chan.TryReadBytes(modBase + 16, readBuf));
            Assert.Equal(backingBytes.AsSpan(16, 128).ToArray(), readBuf);
        }
        await serverTask.WaitAsync(TimeSpan.FromSeconds(5));

        // 3. TransactionLedger UndoAsync detects concurrent Record mid-USB-write, rolls back RAM, and never pops P2
        const ulong baseAddr = 0x7200000000UL;
        using var synth = new SyntheticMemoryChannel(baseAddr, 0x2000, 0x1u, "libgame_plugin.so");
        synth.AllocateRegion(baseAddr, 0x2000);
        synth.WriteInt16(baseAddr + 0x20, 100);
        synth.WriteInt16(baseAddr + 0x24, 50);

        var ledger = new TransactionLedger();
        short val1 = 100, val2 = 50;
        ledger.Record(baseAddr + 0x20, TransactionLedger.Int16Bytes(100), TransactionLedger.Int16Bytes(150), "P1",
            onUndo: () => val1 = 100, onRedo: () => val1 = 150, isRamBacked: true);
        val1 = 150;
        Assert.Equal(1, ledger.CommitAll(synth));
        Assert.Equal((short)150, synth.ReadInt16(baseAddr + 0x20));

        bool injectedP2 = false;
        using var raceChan = new HookedWriteChannel(synth, () =>
        {
            if (injectedP2) return;
            injectedP2 = true;
            // Simulate user editing another field while UndoAsync is writing P1.Before over USB
            ledger.Record(baseAddr + 0x24, TransactionLedger.Int16Bytes(50), TransactionLedger.Int16Bytes(75), "P2",
                onUndo: () => val2 = 50, onRedo: () => val2 = 75, isRamBacked: true);
            val2 = 75;
        });

        var undone = await ledger.UndoAsync(raceChan);
        Assert.Null(undone); // Aborted safely due to concurrent mutation
        Assert.Equal((short)150, val1); // P1.OnUndo was NOT called
        Assert.Equal((short)75, val2); // P2.OnUndo was NOT called
        Assert.Equal((short)150, synth.ReadInt16(baseAddr + 0x20)); // RAM rolled back to P1.After
        Assert.Equal("P2", ledger.PeekUndoSummary); // P2 was NEVER wrongly popped!
        Assert.Equal(1, ledger.PendingCount);

        // 4. CommitAllAsync ignores Clear()d generation and never pollutes the newly cleared ledger
        bool clearedMidFlight = false;
        using var clearChan = new HookedWriteChannel(synth, () =>
        {
            if (clearedMidFlight) return;
            clearedMidFlight = true;
            ledger.Clear();
        });
        int commitAfterClear = await ledger.CommitAllAsync(clearChan);
        Assert.Equal(0, commitAfterClear);
        Assert.Equal(0, ledger.PendingCount);
        Assert.False(ledger.CanUndo);
        Assert.Equal(0, ledger.LastCommittedRamCount);
    }

    [Fact]
    public async Task Round8CarbonQa_AppleDebugserverJson_FmodExclusion_HandshakeFailFast_AndTouchProfileMatch()
    {
        // 1. Apple debugserver jGetLoadedDynamicLibrariesInfos JSON: libfmod.dylib must NOT shadow UnityFramework
        const string appleJson = """
            {
              "images": [
                { "load_address": 4311744512, "pathname": "/var/containers/Bundle/Application/X/Football Manager 27 Touch.app/Frameworks/libfmod.dylib" },
                { "load_address": 4362076160, "pathname": "/var/containers/Bundle/Application/X/Football Manager 27 Touch.app/Frameworks/UnityFramework.framework/UnityFramework" },
                { "load_address": 4328521728, "pathname": "/var/containers/Bundle/Application/X/Football Manager 27 Touch.app/Football Manager 27 Touch" }
              ]
            }
            """;
        var (appleBase, appleName) = GdbRspMemoryChannel.ParseMainModuleFromAppleImagesJson(appleJson, "game_plugin");
        Assert.Equal(4362076160UL, appleBase);
        Assert.Equal("UnityFramework", appleName);

        // 2. XML & Android /proc/maps must NEVER pick libfmod*.so over libil2cpp.so / libgame_plugin.so
        const string xmlWithFmod = """
            <library-list-svr4 version="1.0">
              <library name="/data/app/fm/lib/arm64/libfmod.so" lm="0x7000010000"/>
              <library name="/data/app/fm/lib/arm64/libfmodstudio.so" lm="0x7000020000"/>
              <library name="/data/app/fm/lib/arm64/libil2cpp.so" lm="0x7000080000"/>
            </library-list-svr4>
            """;
        Assert.Equal(0x7000080000UL, GdbRspMemoryChannel.ParseMainModuleBaseFromLibraryXml(xmlWithFmod, "game_plugin"));

        const string mapsWithFmod = """
            7000010000-7000050000 r-xp 00000000 fd:01 11 /data/app/fm/lib/arm64/libfmod.so
            7000060000-70000a0000 r-xp 00000000 fd:01 12 /data/app/fm/lib/arm64/libfmodstudio.so
            7000100000-7000900000 r-xp 00000000 fd:01 13 /data/app/fm/lib/arm64/libil2cpp.so
            """;
        AdbRootMemoryChannel.ParseProcMaps(mapsWithFmod, "libgame_plugin.so", out ulong mapsBase, out _, out string mapsName, out _);
        Assert.Equal(0x7000100000UL, mapsBase);
        Assert.Equal("libil2cpp.so", mapsName);

        // 3. Mock Apple debugserver returning empty for qXfer:libraries-macho but real JSON for jGetLoadedDynamicLibrariesInfos
        using var appleListener = new TcpListener(IPAddress.Loopback, 0);
        appleListener.Start();
        int applePort = ((IPEndPoint)appleListener.LocalEndpoint).Port;
        var appleServer = Task.Run(() =>
        {
            using var client = appleListener.AcceptTcpClient();
            using var stream = client.GetStream();
            bool noAck = false;
            while (true)
            {
                int ch = stream.ReadByte();
                if (ch < 0) break;
                if (ch != '$') continue;
                var sb = new StringBuilder();
                while (true)
                {
                    int b = stream.ReadByte();
                    if (b < 0 || b == '#') break;
                    if (b == 0x7D)
                    {
                        int esc = stream.ReadByte();
                        if (esc < 0) break;
                        sb.Append((char)(esc ^ 0x20));
                    }
                    else
                    {
                        sb.Append((char)b);
                    }
                }
                if (stream.ReadByte() < 0 || stream.ReadByte() < 0) break;
                if (!noAck) stream.WriteByte((byte)'+');

                string cmd = sb.ToString();
                string reply = cmd switch
                {
                    "QStartNoAckMode" => "OK",
                    _ when cmd.StartsWith("qSupported", StringComparison.Ordinal) => "PacketSize=4000;QStartNoAckMode+",
                    _ when cmd.StartsWith("jGetLoadedDynamicLibrariesInfos:", StringComparison.Ordinal) => appleJson,
                    _ => "",
                };
                if (cmd == "QStartNoAckMode") noAck = true;
                byte[] pkt = Encoding.ASCII.GetBytes(GdbRspMemoryChannel.FramePacket(GdbRspMemoryChannel.EscapeRspBinary(reply)));
                stream.Write(pkt, 0, pkt.Length);
                stream.Flush();
            }
        });
        using (var iosChan = GdbRspMemoryChannel.ConnectTcp("127.0.0.1", applePort, moduleBase: 0, moduleSize: 0x10000, moduleName: "game_plugin"))
        {
            Assert.True(iosChan.IsAlive);
            Assert.Equal(4362076160UL, iosChan.ModuleBase);
            Assert.Equal("UnityFramework", iosChan.ModuleName);
        }
        await appleServer.WaitAsync(TimeSpan.FromSeconds(5));

        // 4. Non-GDB / immediate-EOF TCP port throws IOException in ConnectTcp (never returns dead IsAlive==false channel)
        using var deadListener = new TcpListener(IPAddress.Loopback, 0);
        deadListener.Start();
        int deadPort = ((IPEndPoint)deadListener.LocalEndpoint).Port;
        var deadServer = Task.Run(() =>
        {
            using var c = deadListener.AcceptTcpClient();
            // Immediately close without answering GDB-RSP handshake
        });
        Assert.Throws<IOException>(() => GdbRspMemoryChannel.ConnectTcp("127.0.0.1", deadPort));
        await deadServer.WaitAsync(TimeSpan.FromSeconds(5));

        // 5. Fm27BuildCatalog.Match falls back to (PeTimestamp, ModuleName) when /proc/maps vs ELF p_memsz ImageSize differs
        using var dummyChan = new SyntheticMemoryChannel(0x7000000000UL, 0x4200000, 0xCAFEBABEu, "libgame_plugin.so");
        var report = Fm27AutoCalibrator.CalibrateFromChannel(dummyChan);
        var reloadedCat = Fm27BuildCatalog.Parse(report.GeneratedProfileJson);
        var matchedDiffSize = reloadedCat.Match(0xCAFEBABEu, 0x4350000u, "libgame_plugin.so");
        Assert.NotNull(matchedDiffSize);
        Assert.Equal("libgame_plugin.so", matchedDiffSize!.ModuleName);
    }

    [Fact]
    public void Round9CarbonQa_ApkExtractNativeLibsFalse_AndroidIosProfileSplit_AndMergeUpsert()
    {
        // 1. Android 10-15 extractNativeLibs="false": /proc/<pid>/maps has only *.apk mappings (no .so suffix)
        const ulong fmodBase = 0x70_0100_0000UL;
        const ulong gameBase = 0x70_0200_0000UL;
        const string apkMaps = """
            6f00000000-6f00200000 r-xp 00000000 fd:01 1 /system/priv-app/SystemUI/SystemUI.apk
            7001000000-7001001000 r--p 00100000 fd:02 10 /data/app/~~x==/com.sega.score.touch-1/split_config.arm64_v8a.apk
            7001001000-7001040000 r-xp 00101000 fd:02 10 /data/app/~~x==/com.sega.score.touch-1/split_config.arm64_v8a.apk
            7002000000-7002001000 r--p 00500000 fd:02 10 /data/app/~~x==/com.sega.score.touch-1/split_config.arm64_v8a.apk
            7002001000-7002080000 r-xp 00501000 fd:02 10 /data/app/~~x==/com.sega.score.touch-1/split_config.arm64_v8a.apk
            """;

        var candidates = AdbRootMemoryChannel.ExtractApkMappingCandidates(apkMaps);
        Assert.Equal(2, candidates.Count);
        Assert.DoesNotContain(candidates, c => c.BaseAddress == 0x6f00000000UL); // /system/ excluded

        using var ram = new SyntheticMemoryChannel(gameBase, 0x10000, 0, "probe");
        ram.AllocateRegion(fmodBase, 0x4000);
        ram.AllocateRegion(gameBase, 0x4000);

        static void WriteMinimalElf64WithSoname(SyntheticMemoryChannel mem, ulong baseAddr, uint loadSize, string soname)
        {
            byte[] hdr = new byte[4096];
            hdr[0] = 0x7F; hdr[1] = (byte)'E'; hdr[2] = (byte)'L'; hdr[3] = (byte)'F';
            hdr[4] = 2; hdr[5] = 1; // ELF64 LE
            BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(32, 8), 64UL); // e_phoff
            BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(54, 2), 56);   // e_phentsize
            BinaryPrimitives.WriteUInt16LittleEndian(hdr.AsSpan(56, 2), 2);    // e_phnum

            // PHDR 0: PT_LOAD (vaddr=0, memsz=loadSize)
            BinaryPrimitives.WriteUInt32LittleEndian(hdr.AsSpan(64, 4), 1u);
            BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(64 + 16, 8), 0UL);
            BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(64 + 40, 8), loadSize);

            // PHDR 1: PT_DYNAMIC (vaddr=0x1000, memsz=0x100)
            BinaryPrimitives.WriteUInt32LittleEndian(hdr.AsSpan(120, 4), 2u);
            BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(120 + 16, 8), 0x1000UL);
            BinaryPrimitives.WriteUInt64LittleEndian(hdr.AsSpan(120 + 40, 8), 0x100UL);
            mem.TryWriteBytes(baseAddr, hdr);

            // Dynamic section at +0x1000: DT_STRTAB (5) -> +0x2000, DT_SONAME (14) -> offset 1, DT_NULL (0)
            byte[] dyn = new byte[48];
            BinaryPrimitives.WriteInt64LittleEndian(dyn.AsSpan(0, 8), 5L);
            BinaryPrimitives.WriteUInt64LittleEndian(dyn.AsSpan(8, 8), baseAddr + 0x2000UL);
            BinaryPrimitives.WriteInt64LittleEndian(dyn.AsSpan(16, 8), 14L);
            BinaryPrimitives.WriteUInt64LittleEndian(dyn.AsSpan(24, 8), 1UL);
            mem.TryWriteBytes(baseAddr + 0x1000UL, dyn);

            byte[] strtab = new byte[64];
            Encoding.ASCII.GetBytes(soname).CopyTo(strtab, 1);
            mem.TryWriteBytes(baseAddr + 0x2000UL, strtab);
        }

        WriteMinimalElf64WithSoname(ram, fmodBase, 0x40000u, "libfmod.so");
        WriteMinimalElf64WithSoname(ram, gameBase, 0x80000u, "libgame_plugin.so");

        Assert.True(AdbRootMemoryChannel.TryDiscoverModuleFromApkMappings(ram, candidates, "libgame_plugin.so", out ulong foundBase, out uint foundSize, out string foundName));
        Assert.Equal(gameBase, foundBase);
        Assert.Equal(0x80000u, foundSize);
        Assert.Equal("libgame_plugin.so", foundName);

        // 2. Android ELF64 vs iOS Mach-O64 profile paths are strictly isolated
        using var androidSynth = new SyntheticMemoryChannel(gameBase, 0x4000, 0x1111u, "libgame_plugin.so");
        using var iosSynth = new SyntheticMemoryChannel(0x1_0400_0000UL, 0x4000, 0x2222u, "UnityFramework");
        using var androidPaged = new PagedMemoryChannel(androidSynth);
        using var iosPaged = new PagedMemoryChannel(iosSynth);
        Assert.Equal(Fm27RuntimeScanner.TouchAndroidUserProfilePath, Fm27RuntimeScanner.ResolveProfilePath(androidPaged));
        Assert.Equal(Fm27RuntimeScanner.TouchIosUserProfilePath, Fm27RuntimeScanner.ResolveProfilePath(iosPaged));
        Assert.NotEqual(Fm27RuntimeScanner.TouchAndroidUserProfilePath, Fm27RuntimeScanner.TouchIosUserProfilePath);

        // 3. MergeProfileJsonIfPresent upserts by PeTimestamp even when ImageSize differs (/proc/maps vs ELF p_memsz)
        string tmpPath = Path.Combine(Path.GetTempPath(), $"shinryo-r9-merge-{Guid.NewGuid():N}.json");
        try
        {
            using var chanOld = new SyntheticMemoryChannel(gameBase, 0x4200000, 0xDEADBEEFu, "libgame_plugin.so");
            using var chanNew = new SyntheticMemoryChannel(gameBase, 0x4350000, 0xDEADBEEFu, "libgame_plugin.so");
            string jsonOld = Fm27AutoCalibrator.CalibrateFromChannel(chanOld).GeneratedProfileJson;
            string jsonNew = Fm27AutoCalibrator.CalibrateFromChannel(chanNew).GeneratedProfileJson;
            File.WriteAllText(tmpPath, jsonOld);

            string merged = Fm27AutoCalibrator.MergeProfileJsonIfPresent(tmpPath, jsonNew, 0xDEADBEEFu, 0x4350000u);
            var mergedCat = Fm27BuildCatalog.Parse(merged);
            var matchingBuilds = mergedCat.Builds.Where(b => b.PeTimestamp == 0xDEADBEEFu).ToArray();
            Assert.Single(matchingBuilds);
            Assert.Equal(0x4350000u, matchingBuilds[0].ImageSize);
        }
        finally
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
        }
    }

    sealed class HookedWriteChannel(IMemoryChannel inner, Action onWrite) : IMemoryChannel
    {
        public bool IsAlive => inner.IsAlive;
        public ulong ModuleBase => inner.ModuleBase;
        public uint ModuleSize => inner.ModuleSize;
        public uint PeTimestamp => inner.PeTimestamp;
        public string ModuleName => inner.ModuleName;
        public bool TryReadBytes(ulong address, Span<byte> buffer) => inner.TryReadBytes(address, buffer);
        public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
        {
            bool ok = inner.TryWriteBytes(address, data);
            onWrite();
            return ok;
        }
        public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => inner.EnumerateReadableRegions();
        public void Dispose() { }
    }

    sealed class ReadWriteCountingChannel(IMemoryChannel inner) : IMemoryChannel
    {
        public int ReadCalls { get; private set; }
        public int WriteCalls { get; private set; }
        public bool IsAlive => inner.IsAlive;
        public ulong ModuleBase => inner.ModuleBase;
        public uint ModuleSize => inner.ModuleSize;
        public uint PeTimestamp => inner.PeTimestamp;
        public string ModuleName => inner.ModuleName;
        public bool TryReadBytes(ulong address, Span<byte> buffer)
        {
            ReadCalls++;
            return inner.TryReadBytes(address, buffer);
        }
        public bool TryWriteBytes(ulong address, ReadOnlySpan<byte> data)
        {
            WriteCalls++;
            return inner.TryWriteBytes(address, data);
        }
        public IReadOnlyList<MemoryRegionInfo> EnumerateReadableRegions() => inner.EnumerateReadableRegions();
        public void Dispose() { }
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

    [Fact]
    public void SiBinaryCodecAndProfileHealthRejectHeapPointerMojibake()
    {
        // 1. A 64-bit Windows heap pointer (0x0000_00E0_5546_AFC0) at obj+0x10 reads as "꿀商à" in UTF-16LE — must be rejected
        using var ram = new SyntheticMemoryChannel(0x1_4000_0000UL, 0x100000, 0x6B132166u);
        ulong fakeObj = 0x3000_0000UL;
        ram.AllocateRegion(fakeObj, 0x100);
        ram.WriteUInt64(fakeObj + 0x10, 0x0000_00E0_5546_AFC0UL);
        Assert.Equal("", SiBinaryCodec.ReadSiString(ram, fakeObj));

        // 2. Plausible name validation rejects pointer mojibake while keeping valid Latin, Vietnamese, and East Asian names
        Assert.False(SiBinaryCodec.IsPlausibleEntityName("꿀商à"));
        Assert.False(SiBinaryCodec.IsPlausibleEntityName("荫啊à"));
        Assert.False(SiBinaryCodec.IsPlausibleEntityName("攀啊à"));
        Assert.False(SiBinaryCodec.IsPlausibleEntityName("□□à"));

        Assert.True(SiBinaryCodec.IsPlausibleEntityName("Chelsea"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("Real Madrid"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("Bayern München"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("Hà Nội FC"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("Ẩn Thế Ốc"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("FC 서울"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("横浜F・マリノス"));
        Assert.True(SiBinaryCodec.IsPlausibleEntityName("上海海港"));

        // 3. Health check flags cached profile when ClubName points to heap-pointer sub-objects (0x18), passes when pointing to UTF-8 strings (0xC0)
        ulong modBase = ram.ModuleBase;
        ram.AllocateRegion(modBase, 0x1000);
        ulong clubTbl = 0x3100_0000UL;
        ulong vecObj = 0x3100_1000UL;
        ulong ptrArr = 0x3100_2000UL;
        ulong clubsBase = 0x3101_0000UL;
        ulong heapSubsBase = 0x3102_0000UL;
        ulong stringsBase = 0x3103_0000UL;
        ram.AllocateRegion(clubTbl, 0x100);
        ram.AllocateRegion(vecObj, 0x40);
        ram.AllocateRegion(ptrArr, 0x100);
        ram.AllocateRegion(clubsBase, 0x2000);
        ram.AllocateRegion(heapSubsBase, 0x1000);
        ram.AllocateRegion(stringsBase, 0x1000);

        ram.WriteUInt64(modBase + 0x200, clubTbl);
        ram.WriteUInt64(clubTbl + 0x80, vecObj);
        ram.WriteUInt64(vecObj + 0x00, ptrArr);
        ram.WriteUInt64(vecObj + 0x08, ptrArr + 6 * 8);

        string[] clubNames = ["Chelsea", "Arsenal", "Liverpool", "Man City", "Real Madrid", "Barcelona"];
        for (int i = 0; i < clubNames.Length; i++)
        {
            ulong club = clubsBase + (ulong)(i * 0x200);
            ulong badSub = heapSubsBase + (ulong)(i * 0x40);
            ulong goodStr = stringsBase + (ulong)(i * 0x80);

            ram.WriteUInt64(ptrArr + (ulong)(i * 8), club);
            ram.WriteInt32(club + 0x0C, 100 + i);
            ram.WriteUInt64(club + 0x18, badSub);
            ram.WriteUInt64(badSub + 0x10, 0x0000_00E0_5546_AFC0UL + (ulong)(i * 0x20));

            byte[] utf8 = Encoding.UTF8.GetBytes(clubNames[i] + "\0");
            ram.WriteUInt32(goodStr, (uint)(utf8.Length - 1));
            ram.TryWriteBytes(goodStr + 4, utf8);
            ram.WriteUInt64(club + 0xC0, goodStr);
        }

        var testProfile = new Fm27BuildProfile(
            "test", "Local", "game_plugin.dll", 0x6B132166u, 0x100000u,
            0, 0, 0, 0, 0, [], 0, 0, 0, 0, 0, 0, 0, 0, 0,
            ClubTableRva: 0x200u, TableVectorPtrOffset: 0x80u);

        var defaultAbi = Fm27BuildCatalog.LoadDefault().Abi;
        var badAbi = defaultAbi with { ClubId = 0x0Cu, ClubName = 0x18u, ClubShortName = 0x48u };
        var goodAbi = defaultAbi with { ClubId = 0x0Cu, ClubName = 0xC0u, ClubShortName = 0xC8u };

        Assert.False(Fm27LiveSession.AreCachedEntityNameOffsetsHealthy(ram, testProfile, badAbi));
        Assert.True(Fm27LiveSession.AreCachedEntityNameOffsetsHealthy(ram, testProfile, goodAbi));
    }
}
