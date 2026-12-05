namespace ShinryoOrigin.Core.Domain;

public sealed class PlayerEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? CommonName { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public int HeightCm { get; set; } = 180;
    public int NationalityId { get; set; }
    public string NationalityName { get; set; } = "";
    public int ClubId { get; set; }
    public string ClubName { get; set; } = "Free Agent";
    public string CompetitionName { get; set; } = "";

    public short Ca { get; set; }
    public short Pa { get; set; }
    public short HomeRep { get; set; }
    public short CurrentRep { get; set; }
    public short WorldRep { get; set; }

    /// <summary>0..10000 match condition scale (10000 = 100.0%).</summary>
    public short Condition { get; set; } = 9800;
    /// <summary>0..10000 match sharpness scale.</summary>
    public short MatchSharpness { get; set; } = 9400;
    /// <summary>0..10000 jadedness (0 = completely fresh).</summary>
    public short Jadedness { get; set; } = 120;
    /// <summary>1..20 morale scale.</summary>
    public byte Morale { get; set; } = 17;

    public int AskingPriceEur { get; set; }
    public int WageWeeklyEur { get; set; }
    public DateOnly ContractExpiry { get; set; } = new(2029, 6, 30);
    public byte SquadNumber { get; set; }

    /// <summary>Positional ratings indexed by <see cref="PositionSlot"/> (0..20).</summary>
    public byte[] Positions { get; set; } = new byte[14];

    /// <summary>Attributes indexed by <see cref="Attr"/> (display scale 1..20).</summary>
    public byte[] Attributes { get; set; } = new byte[54];

    /// <summary>Personality traits indexed by <see cref="PersonalityTrait"/> (1..20).</summary>
    public byte[] Personality { get; set; } = new byte[8];

    public TraitFlag Traits { get; set; }
    public string? InjuryName { get; set; }
    public int InjuryDays { get; set; }
    public bool IsBanned { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(CommonName)
        ? $"{FirstName} {LastName}".Trim()
        : CommonName!;

    public int AgeAt(DateOnly referenceDate)
    {
        int age = referenceDate.Year - DateOfBirth.Year;
        if (DateOfBirth > referenceDate.AddYears(-age)) age--;
        return Math.Max(14, age);
    }

    public int GetAttr(Attr attr) => Attributes[(int)attr];

    public void SetAttr(Attr attr, byte value) => Attributes[(int)attr] = Math.Clamp(value, (byte)1, (byte)20);

    public int GetPos(PositionSlot pos) => Positions[(int)pos];

    public IReadOnlyList<TraitFlag> OwnedTraits() => EnumCatalog.AllTraits
        .Where(t => (Traits & t) == t)
        .ToArray();

    public string PrimaryPositionCode()
    {
        var codes = new List<string>();
        foreach (PositionSlot slot in Enum.GetValues<PositionSlot>())
        {
            if (Positions[(int)slot] >= 18) codes.Add(EnumCatalog.ShortPosCode(slot));
        }
        if (codes.Count > 0) return string.Join("/", codes.Take(3));

        PositionSlot best = PositionSlot.MidfielderCentral;
        byte bestVal = 0;
        for (int i = 0; i < Positions.Length; i++)
        {
            if (Positions[i] > bestVal)
            {
                bestVal = Positions[i];
                best = (PositionSlot)i;
            }
        }
        return EnumCatalog.ShortPosCode(best);
    }

    public PlayerEntity Clone() => new()
    {
        Address = Address,
        Id = Id,
        FirstName = FirstName,
        LastName = LastName,
        CommonName = CommonName,
        DateOfBirth = DateOfBirth,
        HeightCm = HeightCm,
        NationalityId = NationalityId,
        NationalityName = NationalityName,
        ClubId = ClubId,
        ClubName = ClubName,
        CompetitionName = CompetitionName,
        Ca = Ca,
        Pa = Pa,
        HomeRep = HomeRep,
        CurrentRep = CurrentRep,
        WorldRep = WorldRep,
        Condition = Condition,
        MatchSharpness = MatchSharpness,
        Jadedness = Jadedness,
        Morale = Morale,
        AskingPriceEur = AskingPriceEur,
        WageWeeklyEur = WageWeeklyEur,
        ContractExpiry = ContractExpiry,
        SquadNumber = SquadNumber,
        Positions = (byte[])Positions.Clone(),
        Attributes = (byte[])Attributes.Clone(),
        Personality = (byte[])Personality.Clone(),
        Traits = Traits,
        InjuryName = InjuryName,
        InjuryDays = InjuryDays,
        IsBanned = IsBanned,
    };
}

public sealed class ClubEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public int NationId { get; set; }
    public string NationName { get; set; } = "";
    public int CompetitionId { get; set; }
    public string CompetitionName { get; set; } = "";
    public short Reputation { get; set; }
    public long BalanceEur { get; set; }
    public long TransferBudgetEur { get; set; }
    public long WageBudgetWeeklyEur { get; set; }
    public long WageUsedWeeklyEur { get; set; }
    public byte TrainingFacilities { get; set; }
    public byte YouthFacilities { get; set; }
    public byte JuniorCoaching { get; set; }
    public byte YouthRecruitment { get; set; }
    public byte CorporateFacilities { get; set; }
    public int AverageAttendance { get; set; }
    public short YearFounded { get; set; } = 1900;
    public byte Morale { get; set; } = 15;
    public int StadiumId { get; set; }
    public string StadiumName { get; set; } = "";
    public bool IsUserControlled { get; set; }
}

public sealed class StaffEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? CommonName { get; set; }
    public string RoleTitle { get; set; } = "Coach";
    public string ClubName { get; set; } = "Free Agent";
    public string NationalityName { get; set; } = "";
    public short Ca { get; set; }
    public short Pa { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string PreferredFormation { get; set; } = "4-2-3-1";
    public byte CoachingAttacking { get; set; }
    public byte CoachingDefending { get; set; }
    public byte CoachingTactical { get; set; }
    public byte CoachingTechnical { get; set; }
    public byte WorkingWithYoungsters { get; set; }
    public byte JudgingPlayerAbility { get; set; }
    public byte JudgingPlayerPotential { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(CommonName) ? $"{FirstName} {LastName}".Trim() : CommonName!;
}

public sealed class CompetitionEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public string NationName { get; set; } = "";
    public short Reputation { get; set; }
    public byte TierLevel { get; set; } = 1;
}

public sealed class NationEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public short YouthRating { get; set; }
    public byte FifaRanking { get; set; }
    public float FifaPoints { get; set; }
    public byte GameImportance { get; set; }
    public byte EconomicFactor { get; set; }
}

public sealed class StadiumEntity
{
    public ulong Address { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ClubName { get; set; } = "";
    public int Capacity { get; set; }
    public int SeatingCapacity { get; set; }
    public int ExpansionCapacity { get; set; }
    public short PitchLength { get; set; } = 105;
    public short PitchWidth { get; set; } = 68;
}

public sealed class WorldSnapshot
{
    public DateOnly GameDate { get; set; } = new(2026, 8, 15);
    public string SourceLabel { get; set; } = "Sandbox";
    public bool IsLiveProcess { get; set; }
    public string? UserActiveTacticName { get; set; }
    public string? UserActiveFormation { get; set; }
    public string? UserActivePresetFourCc { get; set; }
    public int? UserActiveMentalityIndex { get; set; }
    public int? NextOpponentClubId { get; set; }
    public bool? NextMatchIsHome { get; set; }
    public List<PlayerEntity> Players { get; } = [];
    public List<ClubEntity> Clubs { get; } = [];
    public List<StaffEntity> Staff { get; } = [];
    public List<CompetitionEntity> Competitions { get; } = [];
    public List<NationEntity> Nations { get; } = [];
    public List<StadiumEntity> Stadiums { get; } = [];
}
