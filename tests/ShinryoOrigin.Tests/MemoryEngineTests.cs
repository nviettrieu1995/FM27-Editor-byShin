using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Tests;

public class MemoryEngineTests
{
    [Fact]
    public void SiBinaryCodecRoundTripsPackedDates()
    {
        var d1 = new DateOnly(2026, 9, 12);
        var d2 = new DateOnly(2028, 2, 29); // leap day
        Assert.Equal(d1, SiBinaryCodec.DecodePackedDate(SiBinaryCodec.EncodePackedDate(d1)));
        Assert.Equal(d2, SiBinaryCodec.DecodePackedDate(SiBinaryCodec.EncodePackedDate(d2)));
    }

    [Fact]
    public void BuildCatalogLoadsAllWindowsProfilesAndMatchesFingerprints()
    {
        var catalog = Fm27BuildCatalog.LoadDefault();
        Assert.True(catalog.Builds.Count >= 8);
        Assert.True(catalog.Abi.PlayerAttributeOffsets.Count >= 50);
        Assert.Equal(14, catalog.Abi.PlayerPositionOffsets.Count);

        var latestSteam = catalog.Match(0x6AFF57A2u, 0x1849A000u);
        Assert.NotNull(latestSteam);
        Assert.Equal("27.1.1+2511875", latestSteam.Build);
        Assert.Equal("Steam", latestSteam.Store);
    }

    [Fact]
    public void LiveSessionReadsWritesUndoesAndRedoesAgainstSyntheticRam()
    {
        var catalog = Fm27BuildCatalog.LoadDefault();
        var profile = catalog.LatestSteamOrDefault();
        var abi = catalog.Abi;

        const ulong ModBase = 0x7FF7_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, profile.ImageSize, profile.PeTimestamp);

        // Date manager
        ulong dateMgrAddr = 0x2000_0000UL;
        ram.AllocateRegion(ModBase + profile.GameDateRva, 16);
        ram.WriteUInt64(ModBase + profile.GameDateRva, dateMgrAddr);
        ram.AllocateRegion(dateMgrAddr, 0x900);
        ram.WriteUInt32(dateMgrAddr + abi.GameDateOffset, SiBinaryCodec.EncodePackedDate(new DateOnly(2026, 10, 4)));

        // Player vector with 1 player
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

        ram.AllocateRegion(playerAddr, 0x500);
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
