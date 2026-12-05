using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Core.Memory;

/// <summary>
/// Deterministic offline FM27 sandbox world generator (Serie A + European heavyweights, ~480 realistic players)
/// so every feature (Squad Builder, Tactics Rating, Data Hub, Scouting, Profile Editor) works immediately without live FM27.
/// </summary>
public static class SandboxWorldGenerator
{
    sealed record ClubBlueprint(
        int Id,
        string Name,
        string ShortName,
        string Competition,
        string Nation,
        int TierStrength,
        long BalanceEur,
        long BudgetEur,
        int Attendance,
        short YearFounded,
        string StadiumName,
        int Capacity,
        bool IsUser = false);

    public static WorldSnapshot Create()
    {
        var world = new WorldSnapshot
        {
            GameDate = new DateOnly(2026, 9, 12),
            SourceLabel = "Sandbox Mode (Serie A & Europe Demo)",
            IsLiveProcess = false,
        };

        var blueprints = new ClubBlueprint[]
        {
            new(1099, "Milan", "ACM", "Serie A", "Italy", 90, 95_000_000, 62_000_000, 72500, 1899, "San Siro", 75817, IsUser: true),
            new(1135, "Inter", "INT", "Serie A", "Italy", 89, 88_000_000, 54_000_000, 72800, 1908, "Giuseppe Meazza", 75817),
            new(1150, "Napoli", "NAP", "Serie A", "Italy", 85, 72_000_000, 48_000_000, 51200, 1926, "Diego Armando Maradona", 54726),
            new(1139, "Juventus", "JUV", "Serie A", "Italy", 86, 84_000_000, 50_000_000, 40500, 1897, "Allianz Stadium", 41507),
            new(91105, "Atalanta", "ATA", "Serie A", "Italy", 84, 64_000_000, 38_000_000, 22800, 1907, "Gewiss Stadium", 24950),
            new(91106, "AS Roma", "ROM", "Serie A", "Italy", 82, 52_000_000, 32_000_000, 62400, 1927, "Stadio Olimpico", 70634),
            new(91107, "Lazio", "LAZ", "Serie A", "Italy", 80, 41_000_000, 25_000_000, 46200, 1900, "Stadio Olimpico", 70634),
            new(91108, "Fiorentina", "FIO", "Serie A", "Italy", 79, 46_000_000, 28_000_000, 34200, 1926, "Artemio Franchi", 43147),
            new(91109, "Bologna", "BOL", "Serie A", "Italy", 77, 36_000_000, 22_000_000, 28400, 1909, "Renato Dall'Ara", 36462),
            new(91110, "Torino", "TOR", "Serie A", "Italy", 74, 29_000_000, 16_000_000, 23900, 1906, "Olimpico Grande Torino", 28177),
            new(91111, "Como", "COM", "Serie A", "Italy", 73, 44_000_000, 30_000_000, 13200, 1907, "Giuseppe Sinigaglia", 13602),
            new(91112, "Udinese", "UDI", "Serie A", "Italy", 71, 24_000_000, 14_000_000, 21500, 1896, "Bluenergy Stadium", 25144),
            new(91113, "Genoa", "GEN", "Serie A", "Italy", 70, 21_000_000, 12_000_000, 31400, 1893, "Luigi Ferraris", 33205),
            new(91114, "Sassuolo", "SAS", "Serie A", "Italy", 71, 26_000_000, 15_000_000, 16200, 1920, "Mapei Stadium", 21525),
            new(91115, "Cagliari", "CAG", "Serie A", "Italy", 68, 17_000_000, 10_000_000, 15900, 1920, "Unipol Domus", 16416),
            new(91116, "Parma", "PAR", "Serie A", "Italy", 70, 22_000_000, 14_000_000, 19600, 1913, "Ennio Tardini", 22352),
            // European benchmark clubs
            new(1736, "Real Madrid", "RMA", "LaLiga", "Spain", 94, 210_000_000, 140_000_000, 79500, 1902, "Santiago Bernabéu", 83186),
            new(680, "Man Utd", "MUN", "Premier League", "England", 84, 130_000_000, 82_000_000, 73800, 1878, "Old Trafford", 74310),
            new(602, "Arsenal", "ARS", "Premier League", "England", 91, 165_000_000, 110_000_000, 60200, 1886, "Emirates Stadium", 60704),
            new(679, "Man City", "MCI", "Premier League", "England", 93, 240_000_000, 155_000_000, 53200, 1880, "Etihad Stadium", 53400),
        };

        var nations = new (int Id, string Name, string Code, short Youth, byte Rank, float Pts)[]
        {
            (1, "Italy", "ITA", 142, 9, 1742f),
            (2, "France", "FRA", 156, 2, 1859f),
            (3, "England", "ENG", 148, 4, 1815f),
            (4, "Spain", "ESP", 152, 3, 1848f),
            (5, "Brazil", "BRA", 163, 5, 1789f),
            (6, "Argentina", "ARG", 158, 1, 1884f),
            (7, "Portugal", "POR", 144, 6, 1762f),
            (8, "Netherlands", "NED", 140, 7, 1751f),
            (9, "Germany", "GER", 147, 10, 1720f),
            (10, "Belgium", "BEL", 136, 8, 1745f),
            (11, "United States", "USA", 118, 14, 1658f),
            (12, "Serbia", "SRB", 134, 24, 1550f),
        };
        foreach (var n in nations)
        {
            world.Nations.Add(new NationEntity
            {
                Id = n.Id, Name = n.Name, ShortName = n.Code, YouthRating = n.Youth,
                FifaRanking = n.Rank, FifaPoints = n.Pts, GameImportance = 18, EconomicFactor = 16,
            });
        }

        world.Competitions.Add(new CompetitionEntity { Id = 1, Name = "Serie A", ShortName = "SA", NationName = "Italy", Reputation = 9100, TierLevel = 1 });
        world.Competitions.Add(new CompetitionEntity { Id = 2, Name = "Premier League", ShortName = "PL", NationName = "England", Reputation = 9600, TierLevel = 1 });
        world.Competitions.Add(new CompetitionEntity { Id = 3, Name = "LaLiga", ShortName = "LL", NationName = "Spain", Reputation = 9400, TierLevel = 1 });

        int playerIdSeq = 50000;
        int staffIdSeq = 80000;

        foreach (var b in blueprints)
        {
            world.Stadiums.Add(new StadiumEntity
            {
                Id = b.Id + 9000,
                Name = b.StadiumName,
                ClubName = b.Name,
                Capacity = b.Capacity,
                SeatingCapacity = b.Capacity,
                ExpansionCapacity = (int)(b.Capacity * 1.15),
            });
            world.Clubs.Add(new ClubEntity
            {
                Id = b.Id,
                Name = b.Name,
                ShortName = b.ShortName,
                CompetitionName = b.Competition,
                NationName = b.Nation,
                Reputation = (short)(b.TierStrength * 100),
                BalanceEur = b.BalanceEur,
                TransferBudgetEur = b.BudgetEur,
                SeasonTransferBudgetEur = (long)(b.BudgetEur * 1.15),
                NextSeasonTransferBudgetEur = (long)(b.BudgetEur * 0.90),
                TransferRevenueRetainedPct = (byte)(b.TierStrength >= 85 ? 95 : 85),
                WageBudgetWeeklyEur = (long)(b.TierStrength * 34_000),
                WageUsedWeeklyEur = (long)(b.TierStrength * 27_500),
                CommittedWageWeeklyEur = (long)(b.TierStrength * 29_200),
                MatchdayTicketPriceEur = (float)Math.Round(18.0 + b.TierStrength * 0.25, 2),
                SeasonTicketPriceEur = (float)Math.Round(260.0 + b.TierStrength * 3.5, 2),
                TrainingFacilities = (byte)Math.Clamp(b.TierStrength / 5, 11, 20),
                YouthFacilities = (byte)Math.Clamp((b.TierStrength - 4) / 5, 10, 20),
                JuniorCoaching = (byte)Math.Clamp((b.TierStrength - 6) / 5, 10, 19),
                YouthRecruitment = (byte)Math.Clamp((b.TierStrength - 5) / 5, 10, 20),
                CorporateFacilities = (byte)Math.Clamp((b.TierStrength - 3) / 5, 10, 20),
                YouthImportance = (byte)Math.Clamp(b.TierStrength / 6, 10, 18),
                ClubStatusCode = 1,
                AverageAttendance = b.Attendance,
                SeasonTicketHolders = (int)(b.Capacity * 0.62),
                YearFounded = b.YearFounded,
                Morale = 17,
                StadiumId = b.Id + 9000,
                StadiumName = b.StadiumName,
                StadiumCapacity = b.Capacity,
                StadiumSeating = b.Capacity,
                IsUserControlled = b.IsUser,
            });
        }

        // Seed signature star profiles so Candidate Comparison & Tactics Rating shine out of the box
        AddSignaturePlayers(world, ref playerIdSeq);

        // Fill balanced 23-man rosters for every club
        var templatePositions = new PositionSlot[]
        {
            PositionSlot.Goalkeeper, PositionSlot.Goalkeeper,
            PositionSlot.DefenderCentral, PositionSlot.DefenderCentral, PositionSlot.DefenderCentral, PositionSlot.DefenderCentral,
            PositionSlot.DefenderLeft, PositionSlot.WingBackLeft, PositionSlot.DefenderRight, PositionSlot.WingBackRight,
            PositionSlot.DefensiveMidfielder, PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderCentral, PositionSlot.MidfielderCentral, PositionSlot.MidfielderCentral,
            PositionSlot.AttackingMidCentral, PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidLeft,
            PositionSlot.AttackingMidRight, PositionSlot.AttackingMidRight,
            PositionSlot.Striker, PositionSlot.Striker, PositionSlot.Striker,
        };

        string[] firstPool = ["Lorenzo", "Matteo", "Alessandro", "Federico", "Nicolo", "Tommaso", "Gabriele", "Davide", "Luca", "Pietro", "Marco", "Riccardo", "Julian", "Lucas", "Mateo", "Hugo", "Enzo", "Leo", "Noah", "Liam", "Thiago", "Rafael"];
        string[] lastPool = ["Rossi", "Bianchi", "Conti", "Moretti", "Esposito", "Romano", "Ricci", "Marino", "Greco", "Bruno", "Gallo", "Costa", "Fontana", "Ferri", "Pellegrini", "Rinaldi", "Lombardi", "Barbieri", "De Luca", "Gatti", "Colombo", "Mancini"];

        foreach (var b in blueprints)
        {
            int existingCount = world.Players.Count(p => p.ClubId == b.Id);
            var rng = new Random(b.Id * 7919);
            for (int i = existingCount; i < templatePositions.Length; i++)
            {
                var pos = templatePositions[i];
                bool isWonderkid = i % 6 == 5;
                int age = isWonderkid ? 17 + (i % 4) : 21 + (i % 10);
                int caOffset = i < 11 ? 4 : -6;
                int ca = Math.Clamp((b.TierStrength * 2 - 20) + caOffset + rng.Next(-6, 8), 112, 186);
                int pa = isWonderkid ? Math.Clamp(ca + rng.Next(18, 36), ca, 194) : Math.Clamp(ca + rng.Next(0, 12), ca, 192);
                string fn = firstPool[(b.Id + i * 3) % firstPool.Length];
                string ln = lastPool[(b.Id * 5 + i * 7) % lastPool.Length];
                var nat = nations[(b.Id + i) % nations.Length];
                world.Players.Add(CreateGeneratedPlayer(
                    ++playerIdSeq, fn, ln, null,
                    new DateOnly(2026 - age, 1 + (i % 11), 4 + (i % 20)),
                    b.Id, b.Name, b.Competition,
                    nat.Id, nat.Name,
                    pos, (short)ca, (short)pa,
                    TraitFlag.None, rng));
            }

            world.Staff.Add(new StaffEntity
            {
                Id = ++staffIdSeq,
                FirstName = b.IsUser ? "Ryo" : "Marco",
                LastName = b.IsUser ? "Shin" : $"{b.ShortName} Manager",
                RoleTitle = "Head Coach",
                ClubName = b.Name,
                NationalityName = b.Nation,
                Ca = (short)Math.Clamp(b.TierStrength * 2 - 12, 130, 190),
                Pa = (short)Math.Clamp(b.TierStrength * 2 - 4, 145, 195),
                DateOfBirth = new DateOnly(1979, 4, 15),
                PreferredFormation = b.Id % 2 == 0 ? "4-2-3-1" : "3-4-3",
                CoachingAttacking = (byte)Math.Clamp(b.TierStrength / 5, 12, 20),
                CoachingDefending = (byte)Math.Clamp(b.TierStrength / 5, 12, 20),
                CoachingTactical = (byte)Math.Clamp(b.TierStrength / 5, 13, 20),
                CoachingTechnical = (byte)Math.Clamp(b.TierStrength / 5, 12, 20),
                WorkingWithYoungsters = 16,
                JudgingPlayerAbility = 17,
                JudgingPlayerPotential = 18,
            });
        }

        return world;
    }

    static void AddSignaturePlayers(WorldSnapshot world, ref int idSeq)
    {
        var rng = new Random(20260912);
        // AC Milan Core XI
        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Christian", "Pulisic", null, new(1998, 9, 18), 1099, "Milan", "Serie A", 11, "United States", PositionSlot.Striker, 174, 178,
            TraitFlag.RunsWithBallThroughCentre | TraitFlag.GetsIntoOppositionArea | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.PlacesShots, rng,
            overrides: new() { [Attr.Dribbling] = 17, [Attr.Finishing] = 18, [Attr.FirstTouch] = 18, [Attr.Technique] = 17, [Attr.Composure] = 16, [Attr.OffTheBall] = 17, [Attr.Acceleration] = 18, [Attr.Pace] = 17 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Adrien", "Rabiot", null, new(1995, 4, 3), 1099, "Milan", "Serie A", 2, "France", PositionSlot.MidfielderCentral, 172, 176,
            TraitFlag.ArrivesLateInOppositionArea | TraitFlag.DictatesTempo | TraitFlag.PlaysShortSimplePasses, rng,
            overrides: new() { [Attr.Passing] = 17, [Attr.Vision] = 16, [Attr.FirstTouch] = 17, [Attr.Tackling] = 16, [Attr.Decisions] = 17, [Attr.Stamina] = 18, [Attr.WorkRate] = 17, [Attr.Strength] = 16 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Conor", "Gallagher", null, new(2000, 2, 6), 1099, "Milan", "Serie A", 3, "England", PositionSlot.MidfielderCentral, 166, 174,
            TraitFlag.GetsForwardWheneverPossible | TraitFlag.ArrivesLateInOppositionArea | TraitFlag.DivesIntoTackles, rng,
            overrides: new() { [Attr.WorkRate] = 19, [Attr.Stamina] = 19, [Attr.Tackling] = 16, [Attr.Passing] = 15, [Attr.Determination] = 18, [Attr.Aggression] = 17, [Attr.Bravery] = 18 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Strahinja", "Pavlović", null, new(2001, 5, 24), 1099, "Milan", "Serie A", 12, "Serbia", PositionSlot.DefenderCentral, 168, 178,
            TraitFlag.MarksOpponentTightly | TraitFlag.BringsBallOutOfDefence | TraitFlag.DivesIntoTackles, rng,
            overrides: new() { [Attr.Tackling] = 17, [Attr.Marking] = 16, [Attr.Heading] = 17, [Attr.JumpingReach] = 18, [Attr.Strength] = 18, [Attr.Bravery] = 18, [Attr.Pace] = 15 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Koni", "De Winter", null, new(2002, 6, 12), 1099, "Milan", "Serie A", 10, "Belgium", PositionSlot.DefenderCentral, 162, 176,
            TraitFlag.PlaysShortSimplePasses | TraitFlag.DoesNotDiveIntoTackles, rng,
            overrides: new() { [Attr.Marking] = 16, [Attr.Tackling] = 16, [Attr.Positioning] = 16, [Attr.Passing] = 15, [Attr.JumpingReach] = 16, [Attr.Composure] = 15 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Mike", "Penders", null, new(2005, 7, 31), 1099, "Milan", "Serie A", 10, "Belgium", PositionSlot.Goalkeeper, 164, 186,
            TraitFlag.PlaysShortSimplePasses | TraitFlag.AvoidsUsingWeakerFoot, rng,
            overrides: new() { [Attr.Reflexes] = 18, [Attr.Handling] = 17, [Attr.OneOnOnes] = 17, [Attr.AerialReach] = 18, [Attr.CommandOfArea] = 16, [Attr.Kicking] = 16 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Alphadjo", "Cissé", null, new(2006, 10, 22), 1099, "Milan", "Serie A", 1, "Italy", PositionSlot.AttackingMidLeft, 152, 184,
            TraitFlag.CutsInsideFromLeftWing | TraitFlag.RunsWithBallOften | TraitFlag.LikesToBeatOpponentRepeatedly, rng,
            overrides: new() { [Attr.Dribbling] = 17, [Attr.Acceleration] = 18, [Attr.Pace] = 17, [Attr.Agility] = 17, [Attr.Flair] = 16, [Attr.Finishing] = 15 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Davide", "Bartesaghi", null, new(2005, 12, 29), 1099, "Milan", "Serie A", 1, "Italy", PositionSlot.WingBackLeft, 154, 180,
            TraitFlag.GetsForwardWheneverPossible | TraitFlag.RunsWithBallDownLeft, rng,
            overrides: new() { [Attr.Crossing] = 16, [Attr.Tackling] = 15, [Attr.Stamina] = 16, [Attr.Pace] = 16, [Attr.WorkRate] = 16 }));

        // Real Madrid benchmark candidate (Kylian Mbappé) for Comparison showcase
        world.Players.Add(CreateGeneratedPlayer(85139014, "Kylian", "Mbappé", null, new(1998, 12, 20), 1736, "Real Madrid", "LaLiga", 2, "France", PositionSlot.Striker, 195, 197,
            TraitFlag.RunsWithBallOften | TraitFlag.CutsInsideFromLeftWing | TraitFlag.PlacesShots | TraitFlag.LikesToRoundKeeper | TraitFlag.TriesFirstTimeShots, rng,
            overrides: new() { [Attr.Pace] = 20, [Attr.Acceleration] = 20, [Attr.Finishing] = 19, [Attr.Dribbling] = 19, [Attr.FirstTouch] = 18, [Attr.Technique] = 18, [Attr.Composure] = 18, [Attr.OffTheBall] = 19, [Attr.Flair] = 18 }));

        // Man City / Arsenal superstars
        world.Players.Add(CreateGeneratedPlayer(29179241, "Erling", "Haaland", null, new(2000, 7, 21), 679, "Man City", "Premier League", 3, "England", PositionSlot.Striker, 194, 196,
            TraitFlag.GetsIntoOppositionArea | TraitFlag.ShootsWithPower | TraitFlag.TriesFirstTimeShots | TraitFlag.MovesIntoChannels, rng,
            overrides: new() { [Attr.Finishing] = 20, [Attr.OffTheBall] = 19, [Attr.Strength] = 19, [Attr.Pace] = 19, [Attr.Acceleration] = 18, [Attr.JumpingReach] = 18, [Attr.Composure] = 18, [Attr.Heading] = 17 }));

        world.Players.Add(CreateGeneratedPlayer(++idSeq, "Bukayo", "Saka", null, new(2001, 9, 5), 602, "Arsenal", "Premier League", 3, "England", PositionSlot.AttackingMidRight, 184, 189,
            TraitFlag.CutsInsideFromRightWing | TraitFlag.PlaysOneTwos | TraitFlag.PlacesShots, rng,
            overrides: new() { [Attr.Dribbling] = 18, [Attr.Crossing] = 17, [Attr.FirstTouch] = 17, [Attr.Technique] = 18, [Attr.Decisions] = 17, [Attr.WorkRate] = 17, [Attr.Acceleration] = 18 }));
    }

    static PlayerEntity CreateGeneratedPlayer(
        int id, string first, string last, string? common, DateOnly dob,
        int clubId, string clubName, string compName, int nationId, string nationName,
        PositionSlot primaryPos, short ca, short pa, TraitFlag traits, Random rng,
        Dictionary<Attr, byte>? overrides = null)
    {
        var p = new PlayerEntity
        {
            Id = id,
            FirstName = first,
            LastName = last,
            CommonName = common,
            DateOfBirth = dob,
            HeightCm = primaryPos == PositionSlot.Goalkeeper ? 191 : (primaryPos == PositionSlot.DefenderCentral ? 188 : 179),
            NationalityId = nationId,
            NationalityName = nationName,
            ClubId = clubId,
            ClubName = clubName,
            CompetitionName = compName,
            Ca = ca,
            Pa = pa,
            HomeRep = (short)(ca * 48),
            CurrentRep = (short)(ca * 47),
            WorldRep = (short)(ca * 45),
            Condition = (short)(9400 + rng.Next(0, 600)),
            MatchSharpness = (short)(9000 + rng.Next(0, 950)),
            Jadedness = (short)rng.Next(0, 220),
            Morale = (byte)rng.Next(15, 20),
            AskingPriceEur = (int)(Math.Pow(Math.Max(1, ca - 95), 2.35) * 4200),
            WageWeeklyEur = (int)(Math.Pow(Math.Max(1, ca - 90), 1.95) * 28),
            ContractStarted = new DateOnly(2025, 7, 1),
            ContractExpiry = new DateOnly(2027 + (id % 5), 6, 30),
            DateJoinedClub = new DateOnly(2023 + (id % 3), 7, 13),
            ContractTypeCode = 1,
            PlayingTimeCode = primaryPos == PositionSlot.Goalkeeper
                ? (ushort)(ca >= 165 ? 0x0F : 0x10)
                : (ushort)(ca >= 170 ? 0x02 : ca >= 158 ? 0x03 : ca >= 145 ? 0x04 : 0x09),
            SquadNumber = (byte)(1 + (id % 35)),
            ContractClauses = primaryPos == PositionSlot.Goalkeeper
                ?
                [
                    new ContractClause { TypeCode = 0x20, AmountEur = 6000 },
                    new ContractClause { TypeCode = 0x22, AmountEur = 9500 },
                    new ContractClause { TypeCode = 0x26, AmountEur = 2200 },
                    new ContractClause { TypeCode = 0x03, Param = 10 },
                ]
                :
                [
                    new ContractClause { TypeCode = 0x20, AmountEur = 8500 },
                    new ContractClause { TypeCode = 0x21, AmountEur = 12000 },
                    new ContractClause { TypeCode = 0x26, AmountEur = 3200 },
                    new ContractClause { TypeCode = 0x03, Param = 10 },
                ],
            Traits = traits == TraitFlag.None ? PickNaturalTraits(primaryPos, rng) : traits,
        };

        p.Positions[(int)primaryPos] = 20;
        if (primaryPos == PositionSlot.WingBackLeft) p.Positions[(int)PositionSlot.DefenderLeft] = 18;
        if (primaryPos == PositionSlot.DefenderLeft) p.Positions[(int)PositionSlot.WingBackLeft] = 17;
        if (primaryPos == PositionSlot.WingBackRight) p.Positions[(int)PositionSlot.DefenderRight] = 18;
        if (primaryPos == PositionSlot.DefenderRight) p.Positions[(int)PositionSlot.WingBackRight] = 17;
        if (primaryPos == PositionSlot.AttackingMidLeft) p.Positions[(int)PositionSlot.MidfielderLeft] = 17;
        if (primaryPos == PositionSlot.AttackingMidRight) p.Positions[(int)PositionSlot.MidfielderRight] = 17;
        if (primaryPos == PositionSlot.MidfielderCentral) { p.Positions[(int)PositionSlot.DefensiveMidfielder] = 16; p.Positions[(int)PositionSlot.AttackingMidCentral] = 15; }
        for (int i = 0; i < p.Positions.Length; i++)
            if (p.Positions[i] == 0) p.Positions[i] = 1;

        double baseAttr = Math.Clamp(6.5 + (ca - 100) * 0.115, 6.0, 17.8);
        foreach (Attr a in Enum.GetValues<Attr>())
        {
            double boost = AttributeAffinity(primaryPos, a);
            int val = (int)Math.Round(baseAttr + boost + rng.Next(-2, 3));
            p.Attributes[(int)a] = (byte)Math.Clamp(val, 4, 20);
        }
        p.Attributes[(int)Attr.RightFoot] = 18;
        p.Attributes[(int)Attr.LeftFoot] = (byte)rng.Next(9, 17);

        for (int i = 0; i < p.Personality.Length; i++)
            p.Personality[i] = (byte)(i == (int)PersonalityTrait.Controversy ? rng.Next(4, 12) : rng.Next(12, 19));

        if (overrides is not null)
        {
            foreach (var (attr, val) in overrides)
                p.SetAttr(attr, val);
        }
        return p;
    }

    static double AttributeAffinity(PositionSlot pos, Attr a) => pos switch
    {
        PositionSlot.Goalkeeper => a is Attr.Reflexes or Attr.Handling or Attr.OneOnOnes or Attr.AerialReach or Attr.CommandOfArea or Attr.Communication or Attr.Kicking or Attr.Throwing or Attr.Positioning or Attr.Agility or Attr.Concentration ? 3.2 : -3.5,
        PositionSlot.DefenderCentral => a is Attr.Tackling or Attr.Marking or Attr.Heading or Attr.JumpingReach or Attr.Positioning or Attr.Strength or Attr.Concentration or Attr.Bravery or Attr.Composure ? 2.6 : -0.6,
        PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft or PositionSlot.WingBackRight => a is Attr.Pace or Attr.Acceleration or Attr.Stamina or Attr.Crossing or Attr.Tackling or Attr.WorkRate or Attr.Positioning ? 2.3 : -0.4,
        PositionSlot.DefensiveMidfielder => a is Attr.Tackling or Attr.Positioning or Attr.Anticipation or Attr.Passing or Attr.Decisions or Attr.WorkRate or Attr.Stamina or Attr.Composure ? 2.4 : -0.5,
        PositionSlot.MidfielderCentral => a is Attr.Passing or Attr.Vision or Attr.FirstTouch or Attr.Decisions or Attr.Composure or Attr.Stamina or Attr.WorkRate or Attr.Teamwork ? 2.4 : -0.3,
        PositionSlot.AttackingMidCentral => a is Attr.Vision or Attr.Passing or Attr.Technique or Attr.FirstTouch or Attr.Dribbling or Attr.Flair or Attr.Decisions or Attr.OffTheBall ? 2.6 : -0.4,
        PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidRight or PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight => a is Attr.Pace or Attr.Acceleration or Attr.Dribbling or Attr.Crossing or Attr.Technique or Attr.OffTheBall or Attr.Agility or Attr.Flair ? 2.6 : -0.5,
        PositionSlot.Striker => a is Attr.Finishing or Attr.OffTheBall or Attr.Composure or Attr.Acceleration or Attr.Pace or Attr.Dribbling or Attr.FirstTouch or Attr.Anticipation ? 2.8 : -0.7,
        _ => 0,
    };

    static TraitFlag PickNaturalTraits(PositionSlot pos, Random rng)
    {
        TraitFlag[] pool = pos switch
        {
            PositionSlot.Goalkeeper => [TraitFlag.PlaysShortSimplePasses, TraitFlag.AvoidsUsingWeakerFoot],
            PositionSlot.DefenderCentral => [TraitFlag.MarksOpponentTightly, TraitFlag.BringsBallOutOfDefence, TraitFlag.DoesNotDiveIntoTackles, TraitFlag.PlaysShortSimplePasses],
            PositionSlot.WingBackLeft or PositionSlot.DefenderLeft => [TraitFlag.GetsForwardWheneverPossible, TraitFlag.RunsWithBallDownLeft, TraitFlag.HugsLine],
            PositionSlot.WingBackRight or PositionSlot.DefenderRight => [TraitFlag.GetsForwardWheneverPossible, TraitFlag.RunsWithBallDownRight, TraitFlag.HugsLine],
            PositionSlot.DefensiveMidfielder => [TraitFlag.DictatesTempo, TraitFlag.PlaysShortSimplePasses, TraitFlag.DoesNotDiveIntoTackles, TraitFlag.SwitchesBallToOtherFlank],
            PositionSlot.MidfielderCentral => [TraitFlag.PlaysOneTwos, TraitFlag.DictatesTempo, TraitFlag.TriesKillerBallsOften, TraitFlag.ArrivesLateInOppositionArea],
            PositionSlot.AttackingMidCentral => [TraitFlag.TriesKillerBallsOften, TraitFlag.ComesDeepToGetBall, TraitFlag.PlaysOneTwos, TraitFlag.ShootsFromDistance],
            PositionSlot.AttackingMidLeft => [TraitFlag.CutsInsideFromLeftWing, TraitFlag.RunsWithBallOften, TraitFlag.LikesToBeatOpponentRepeatedly],
            PositionSlot.AttackingMidRight => [TraitFlag.CutsInsideFromRightWing, TraitFlag.RunsWithBallOften, TraitFlag.PlacesShots],
            PositionSlot.Striker => [TraitFlag.GetsIntoOppositionArea, TraitFlag.MovesIntoChannels, TraitFlag.PlacesShots, TraitFlag.TriesFirstTimeShots],
            _ => [TraitFlag.PlaysShortSimplePasses],
        };
        TraitFlag result = pool[rng.Next(pool.Length)];
        if (rng.Next(2) == 0 && pool.Length > 1)
            result |= pool[rng.Next(pool.Length)];
        return result;
    }
}
