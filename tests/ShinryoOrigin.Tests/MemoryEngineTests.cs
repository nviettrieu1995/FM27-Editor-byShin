using System.Text;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Tests;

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
        Assert.Equal(0x4100u, td.Rva);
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
}
