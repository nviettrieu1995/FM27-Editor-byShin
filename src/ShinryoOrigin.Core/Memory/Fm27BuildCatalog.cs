using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Core.Memory;

public sealed record Fm27BuildProfile(
    string Build,
    string Store,
    string ModuleName,
    uint PeTimestamp,
    uint ImageSize,
    uint GameDateRva,
    uint GameDateVtableRva,
    uint PlayerListRva,
    uint PlayerListBeginOffset,
    uint PlayerListEndOffset,
    IReadOnlyList<uint> PlayerVtableRvas,
    uint ClubVtableRva,
    uint ClubFinanceVtableRva,
    uint NationListRva,
    uint NationListOffset,
    uint CompetitionListRva,
    uint CompetitionListOffset,
    uint StadiumListRva,
    uint StadiumListOffset,
    uint StaffListRva,
    uint PersonTableRva = 0,
    uint ClubTableRva = 0,
    uint CompTableRva = 0,
    uint NationTableRva = 0,
    uint StadiumTableRva = 0,
    uint TeamTableRva = 0,
    uint TableVectorPtrOffset = 0,
    uint DirectGameDateRva = 0,
    IReadOnlyDictionary<uint, uint>? PlayerSubobjectOffsets = null,
    uint NonPlayerVtableRva = 0,
    uint NonPlayerSubobjectOffset = 0,
    uint HumanVtableRva = 0,
    uint TeamVtableRva = 0,
    uint NationVtableRva = 0,
    uint CompVtableRva = 0,
    uint StadiumVtableRva = 0,
    uint ContractVtableRva = 0,
    uint TacticsManagerRva = 0,
    uint PreparedTacticsVtableRva = 0,
    uint PlayFixtureManagerRva = 0,
    uint FixtureVtableRva = 0);

public sealed record Fm27Win64Abi(
    uint GameDateOffset,
    int PlayerAttributeScale,
    uint PlayerId,
    uint PlayerFirstName,
    uint PlayerLastName,
    uint PlayerCommonName,
    uint PlayerDob,
    uint PlayerHeight,
    uint PlayerCa,
    uint PlayerPa,
    uint PlayerHomeRep,
    uint PlayerCurRep,
    uint PlayerWorldRep,
    uint PlayerCondition,
    uint PlayerSharpness,
    uint PlayerJadedness,
    uint PlayerMorale,
    uint PlayerAskingPrice,
    uint PlayerPreferredMoves,
    uint PlayerNationPtr,
    uint PlayerContractPtr,
    uint PlayerTeamPtr,
    IReadOnlyDictionary<Attr, uint> PlayerAttributeOffsets,
    IReadOnlyDictionary<PositionSlot, uint> PlayerPositionOffsets,
    IReadOnlyDictionary<PersonalityTrait, uint> PlayerPersonalityOffsets,
    uint ContractOwner,
    uint ContractTeam,
    uint ContractTeamClub,
    uint ContractWage,
    uint ContractExpiryDate,
    uint ContractSquadNumber,
    uint TeamReputation,
    uint ClubId,
    uint ClubName,
    uint ClubShortName,
    uint ClubNationPtr,
    uint ClubYearFounded,
    uint ClubTraining,
    uint ClubYouthFacilities,
    uint ClubYouthCoaching,
    uint ClubYouthRecruitment,
    uint ClubMorale,
    uint ClubCorporateFacilities,
    uint ClubAverageAttendance,
    uint ClubFinancePtr,
    uint ClubBalance,
    uint ClubTransferBudget,
    uint ClubWageBudget,
    uint ClubWageUsed,
    uint NationId,
    uint NationName,
    uint NationShortName,
    uint CompetitionId,
    uint CompetitionName,
    uint CompetitionShortName,
    uint CompetitionReputation,
    uint StadiumId,
    uint StadiumName,
    uint StadiumCapacity,
    uint StaffId,
    uint StaffFirstName,
    uint StaffLastName,
    uint StaffCommonName,
    uint StaffCa,
    uint StaffPa,
    uint StaffDob,
    uint PlayerClubPtr = 0,
    uint PersonSubobjectIdOffset = 0,
    uint TeamClubOffset = 0,
    uint TeamCompOffset = 0,
    uint ClubStadiumPtr = 0,
    uint ClubReputation = 0,
    uint StadiumSeatingCapacity = 0,
    uint StadiumExpansionCapacity = 0,
    uint StadiumClubPtr = 0,
    uint CompNationPtr = 0,
    uint StaffCaOffset = 0,
    uint StaffPaOffset = 0,
    uint NationYouthRating = 0);

public sealed class Fm27BuildCatalog
{
    public Fm27Win64Abi Abi { get; }
    public IReadOnlyList<Fm27BuildProfile> Builds { get; }

    Fm27BuildCatalog(Fm27Win64Abi abi, IReadOnlyList<Fm27BuildProfile> builds)
    {
        Abi = abi;
        Builds = builds;
    }

    public static Fm27BuildCatalog LoadDefault(string? userProfilePathOverride = null)
    {
        string userProfile = string.IsNullOrWhiteSpace(userProfilePathOverride)
            ? OriginPaths.File("user-memory-profile.json")
            : userProfilePathOverride;
        if (File.Exists(userProfile))
            return Parse(File.ReadAllText(userProfile));

        string diskPath = Path.Combine(AppContext.BaseDirectory, "data", "profile-schema.example.json");
        if (File.Exists(diskPath))
            return Parse(File.ReadAllText(diskPath));

        string macBundlePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "data", "profile-schema.example.json"));
        if (File.Exists(macBundlePath))
            return Parse(File.ReadAllText(macBundlePath));

        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ShinryoOrigin.Core.data.profile-schema.example.json")
            ?? throw new FileNotFoundException("Embedded profile-schema.example.json not found.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public Fm27BuildProfile? Match(uint peTimestamp, uint imageSize, string? moduleName = null)
    {
        var exact = Builds.FirstOrDefault(b => b.PeTimestamp == peTimestamp && b.ImageSize == imageSize);
        if (exact is not null) return exact;

        // On mobile USB transports (/proc/maps file-backed span vs ELF PT_LOAD p_memsz with .bss),
        // ImageSize can differ for the exact same ELF Build-ID / Mach-O UUID fingerprint.
        if (peTimestamp != 0)
        {
            if (!string.IsNullOrWhiteSpace(moduleName))
            {
                var byTsAndMod = Builds.FirstOrDefault(b =>
                    b.PeTimestamp == peTimestamp &&
                    string.Equals(b.ModuleName, moduleName, StringComparison.OrdinalIgnoreCase));
                if (byTsAndMod is not null) return byTsAndMod;
            }
            var byTs = Builds.FirstOrDefault(b => b.PeTimestamp == peTimestamp);
            if (byTs is not null) return byTs;
        }
        return null;
    }

    public Fm27BuildProfile? LatestSteamOrDefault() =>
        Builds.LastOrDefault(b => b.Store.Equals("Steam", StringComparison.OrdinalIgnoreCase)) ?? Builds.LastOrDefault();

    static uint Hex(JsonNode? node)
    {
        string? raw = node?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        raw = raw.Trim();
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return uint.Parse(raw[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return uint.Parse(raw, CultureInfo.InvariantCulture);
    }

    static uint LastStep(JsonNode? node)
    {
        string raw = node?.GetValue<string>() ?? "0";
        string last = raw.Split("->", StringSplitOptions.TrimEntries)[^1];
        return last.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? uint.Parse(last[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : uint.Parse(last, CultureInfo.InvariantCulture);
    }

    public static Fm27BuildCatalog Parse(string json)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        var abiNode = root["win64Abi"]!.AsObject();
        var pNode = abiNode["player"]!.AsObject();
        var cNode = abiNode["contract"]!.AsObject();
        var tNode = abiNode["team"]!.AsObject();
        var clNode = abiNode["club"]!.AsObject();
        var nNode = abiNode["nation"]!.AsObject();
        var cpNode = abiNode["competition"]!.AsObject();
        var stNode = abiNode["stadium"]!.AsObject();
        var sfNode = abiNode["staff"]!.AsObject();

        var attrOffsets = new Dictionary<Attr, uint>();
        foreach (var kv in pNode["attributes"]!.AsObject())
        {
            if (Enum.TryParse<Attr>(kv.Key, out var attr))
                attrOffsets[attr] = Hex(kv.Value);
        }

        var posOffsets = new Dictionary<PositionSlot, uint>();
        foreach (var kv in pNode["positions"]!.AsObject())
        {
            if (Enum.TryParse<PositionSlot>(kv.Key, out var pos))
                posOffsets[pos] = Hex(kv.Value);
        }

        var persOffsets = new Dictionary<PersonalityTrait, uint>();
        foreach (var kv in pNode["personality"]!.AsObject())
        {
            if (Enum.TryParse<PersonalityTrait>(kv.Key, out var trait))
                persOffsets[trait] = Hex(kv.Value);
        }

        var abi = new Fm27Win64Abi(
            GameDateOffset: Hex(abiNode["gameDateOffset"]),
            PlayerAttributeScale: pNode["attributeScale"]!.GetValue<int>(),
            PlayerId: Hex(pNode["id"]),
            PlayerFirstName: Hex(pNode["firstName"]),
            PlayerLastName: Hex(pNode["lastName"]),
            PlayerCommonName: Hex(pNode["commonName"]),
            PlayerDob: Hex(pNode["dateOfBirth"]),
            PlayerHeight: Hex(pNode["height"]),
            PlayerCa: Hex(pNode["ca"]),
            PlayerPa: Hex(pNode["pa"]),
            PlayerHomeRep: Hex(pNode["homeRep"]),
            PlayerCurRep: Hex(pNode["curRep"]),
            PlayerWorldRep: Hex(pNode["worldRep"]),
            PlayerCondition: Hex(pNode["condition"]),
            PlayerSharpness: Hex(pNode["sharpness"]),
            PlayerJadedness: Hex(pNode["jadedness"]),
            PlayerMorale: Hex(pNode["morale"]),
            PlayerAskingPrice: Hex(pNode["askingPrice"]),
            PlayerPreferredMoves: Hex(pNode["preferredMoves"]),
            PlayerNationPtr: Hex(pNode["nationPtr"]),
            PlayerContractPtr: Hex(pNode["contractPtr"]),
            PlayerTeamPtr: Hex(pNode["teamPtr"]),
            PlayerAttributeOffsets: attrOffsets,
            PlayerPositionOffsets: posOffsets,
            PlayerPersonalityOffsets: persOffsets,
            ContractOwner: Hex(cNode["owner"]),
            ContractTeam: Hex(cNode["team"]),
            ContractTeamClub: Hex(cNode["teamClub"]),
            ContractWage: Hex(cNode["wage"]),
            ContractExpiryDate: Hex(cNode["expiryDate"]),
            ContractSquadNumber: Hex(cNode["squadNumber"]),
            TeamReputation: Hex(tNode["reputation"]),
            ClubId: Hex(clNode["id"]),
            ClubName: Hex(clNode["name"]),
            ClubShortName: Hex(clNode["shortName"]),
            ClubNationPtr: Hex(clNode["nationPtr"]),
            ClubYearFounded: LastStep(clNode["yearFounded"]),
            ClubTraining: LastStep(clNode["training"]),
            ClubYouthFacilities: LastStep(clNode["youthFacilities"]),
            ClubYouthCoaching: LastStep(clNode["youthCoaching"]),
            ClubYouthRecruitment: LastStep(clNode["youthRecruitment"]),
            ClubMorale: LastStep(clNode["morale"]),
            ClubCorporateFacilities: LastStep(clNode["corporateFacilities"]),
            ClubAverageAttendance: LastStep(clNode["averageAttendance"]),
            ClubFinancePtr: Hex(clNode["financePtr"]),
            ClubBalance: Hex(clNode["balance"]),
            ClubTransferBudget: Hex(clNode["transferBudget"]),
            ClubWageBudget: Hex(clNode["wageBudget"]),
            ClubWageUsed: Hex(clNode["wageUsed"]),
            NationId: Hex(nNode["id"]),
            NationName: Hex(nNode["name"]),
            NationShortName: Hex(nNode["shortName"]),
            CompetitionId: Hex(cpNode["id"]),
            CompetitionName: Hex(cpNode["name"]),
            CompetitionShortName: Hex(cpNode["shortName"]),
            CompetitionReputation: Hex(cpNode["reputation"]),
            StadiumId: Hex(stNode["id"]),
            StadiumName: Hex(stNode["name"]),
            StadiumCapacity: Hex(stNode["capacity"]),
            StaffId: Hex(sfNode["id"]),
            StaffFirstName: Hex(sfNode["firstName"]),
            StaffLastName: Hex(sfNode["lastName"]),
            StaffCommonName: Hex(sfNode["commonName"]),
            StaffCa: Hex(sfNode["ca"]),
            StaffPa: Hex(sfNode["pa"]),
            StaffDob: Hex(sfNode["dateOfBirth"]),
            PlayerClubPtr: Hex(pNode["clubPtr"]),
            PersonSubobjectIdOffset: Hex(pNode["subobjectId"]),
            TeamClubOffset: Hex(tNode["clubPtr"]),
            TeamCompOffset: Hex(tNode["compPtr"]),
            ClubStadiumPtr: Hex(clNode["stadiumPtr"]),
            ClubReputation: Hex(clNode["reputation"]),
            StadiumSeatingCapacity: Hex(stNode["seatingCapacity"]),
            StadiumExpansionCapacity: Hex(stNode["expansionCapacity"]),
            StadiumClubPtr: Hex(stNode["clubPtr"]),
            CompNationPtr: Hex(cpNode["nationPtr"]),
            StaffCaOffset: Hex(sfNode["caOffset"]),
            StaffPaOffset: Hex(sfNode["paOffset"]),
            NationYouthRating: Hex(nNode["youthRating"]));

        var builds = new List<Fm27BuildProfile>();
        foreach (var b in root["builds"]!.AsArray().OfType<JsonObject>())
        {
            var vtables = (b["playerVtables"] as JsonArray ?? []).Select(Hex).ToArray();
            var subOffs = new Dictionary<uint, uint>();
            if (b["playerSubobjectOffsets"] is JsonObject subObj)
            {
                foreach (var kv in subObj)
                {
                    if (HexStr(kv.Key, out uint vtRva))
                        subOffs[vtRva] = Hex(kv.Value);
                }
            }
            builds.Add(new Fm27BuildProfile(
                Build: b["build"]?.GetValue<string>() ?? "",
                Store: b["store"]?.GetValue<string>() ?? "Steam",
                ModuleName: b["moduleName"]?.GetValue<string>() ?? "game_plugin.dll",
                PeTimestamp: Hex(b["peTimestamp"]),
                ImageSize: Hex(b["imageSize"]),
                GameDateRva: Hex(b["gameDateRva"]),
                GameDateVtableRva: Hex(b["gameDateVtableRva"]),
                PlayerListRva: Hex(b["playerListRva"]),
                PlayerListBeginOffset: Hex(b["playerListBegin"]),
                PlayerListEndOffset: Hex(b["playerListEnd"]),
                PlayerVtableRvas: vtables,
                ClubVtableRva: Hex(b["clubVtableRva"]),
                ClubFinanceVtableRva: Hex(b["clubFinanceVtableRva"]),
                NationListRva: Hex(b["nationListRva"]),
                NationListOffset: Hex(b["nationListOffset"]),
                CompetitionListRva: Hex(b["competitionListRva"]),
                CompetitionListOffset: Hex(b["competitionListOffset"]),
                StadiumListRva: Hex(b["stadiumListRva"]),
                StadiumListOffset: Hex(b["stadiumListOffset"]),
                StaffListRva: Hex(b["staffListRva"]),
                PersonTableRva: Hex(b["personTableRva"]),
                ClubTableRva: Hex(b["clubTableRva"]),
                CompTableRva: Hex(b["compTableRva"]),
                NationTableRva: Hex(b["nationTableRva"]),
                StadiumTableRva: Hex(b["stadiumTableRva"]),
                TeamTableRva: Hex(b["teamTableRva"]),
                TableVectorPtrOffset: Hex(b["tableVectorPtrOffset"]),
                DirectGameDateRva: Hex(b["directGameDateRva"]),
                PlayerSubobjectOffsets: subOffs,
                NonPlayerVtableRva: Hex(b["nonPlayerVtableRva"]),
                NonPlayerSubobjectOffset: Hex(b["nonPlayerSubobjectOffset"]),
                HumanVtableRva: Hex(b["humanVtableRva"]),
                TeamVtableRva: Hex(b["teamVtableRva"]),
                NationVtableRva: Hex(b["nationVtableRva"]),
                CompVtableRva: Hex(b["compVtableRva"]),
                StadiumVtableRva: Hex(b["stadiumVtableRva"]),
                ContractVtableRva: Hex(b["contractVtableRva"]),
                TacticsManagerRva: Hex(b["tacticsManagerRva"]),
                PreparedTacticsVtableRva: Hex(b["preparedTacticsVtableRva"]),
                PlayFixtureManagerRva: Hex(b["playFixtureManagerRva"]),
                FixtureVtableRva: Hex(b["fixtureVtableRva"])));
        }
        return new Fm27BuildCatalog(abi, builds);
    }

    internal static bool TryParseHex(string? raw, out uint value) => HexStr(raw, out value);

    static bool HexStr(string? raw, out uint value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        raw = raw.Trim();
        return raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? uint.TryParse(raw[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)
            : uint.TryParse(raw, CultureInfo.InvariantCulture, out value);
    }
}
