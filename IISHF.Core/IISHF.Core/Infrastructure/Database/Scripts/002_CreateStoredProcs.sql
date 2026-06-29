-- =============================================
-- IISHF Event Data Stored Procedures
-- All procs require @TournamentKey — this is the
-- Umbraco content node GUID and is the sole partition
-- key. It is impossible to read or write across events.
-- =============================================

-- =============================================
-- EventGames
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertEventGame
    @TournamentKey  UNIQUEIDENTIFIER,
    @TournamentName NVARCHAR(500),
    @GameNumber     INT,
    @HomeTeam       NVARCHAR(255),
    @AwayTeam       NVARCHAR(255),
    @HomeScore      INT = NULL,
    @AwayScore      INT = NULL,
    @ScheduledAt    DATETIME2 = NULL,
    @GroupName      NVARCHAR(100) = NULL,
    @Remarks        NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    MERGE EventGames AS target
    USING (SELECT @TournamentKey AS TournamentKey, @GameNumber AS GameNumber) AS source
        ON target.TournamentKey = source.TournamentKey AND target.GameNumber = source.GameNumber
    WHEN MATCHED THEN
        UPDATE SET
            TournamentName = @TournamentName,
            HomeTeam    = @HomeTeam,
            AwayTeam    = @AwayTeam,
            HomeScore   = ISNULL(@HomeScore, target.HomeScore),
            AwayScore   = ISNULL(@AwayScore, target.AwayScore),
            ScheduledAt = ISNULL(@ScheduledAt, target.ScheduledAt),
            GroupName   = ISNULL(@GroupName, target.GroupName),
            Remarks     = ISNULL(@Remarks, target.Remarks),
            UpdatedAt   = GETUTCDATE()
    WHEN NOT MATCHED THEN
        INSERT (TournamentKey, TournamentName, GameNumber, HomeTeam, AwayTeam, HomeScore, AwayScore, ScheduledAt, GroupName, Remarks)
        VALUES (@TournamentKey, @TournamentName, @GameNumber, @HomeTeam, @AwayTeam, @HomeScore, @AwayScore, @ScheduledAt, @GroupName, @Remarks);
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateGameScore
    @TournamentKey  UNIQUEIDENTIFIER,
    @GameNumber     INT,
    @HomeScore      INT,
    @AwayScore      INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE EventGames
    SET HomeScore = @HomeScore,
        AwayScore = @AwayScore,
        UpdatedAt = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND GameNumber = @GameNumber;
END

GO
CREATE OR ALTER PROCEDURE usp_GetEventGames
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT GameId, TournamentKey, TournamentName, GameNumber, HomeTeam, AwayTeam,
           HomeScore, AwayScore, ScheduledAt, GroupName, Remarks, UpdatedAt
    FROM EventGames
    WHERE TournamentKey = @TournamentKey
    ORDER BY GameNumber;
END

-- =============================================
-- GroupRankings
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertGroupRanking
    @TournamentKey  UNIQUEIDENTIFIER,
    @TournamentName NVARCHAR(500),
    @TeamName       NVARCHAR(255),
    @GroupName      NVARCHAR(100),
    @Games          INT,
    @Won            INT,
    @Lost           INT,
    @Tied           INT,
    @GoalsFor       INT,
    @GoalsAgainst   INT,
    @Difference     INT,
    @Points         DECIMAL(10,2),
    @TiedWeight     DECIMAL(10,4) = NULL,
    @GroupPlacement INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Resolve group name from TournamentTeams when caller sends null
    IF @GroupName IS NULL OR @GroupName = ''
        SELECT TOP 1 @GroupName = [Group]
        FROM TournamentTeams
        WHERE TournamentKey = @TournamentKey
          AND TeamName = @TeamName
          AND [Group] IS NOT NULL;

    MERGE GroupRankings AS target
    USING (SELECT @TournamentKey AS TournamentKey, @TeamName AS TeamName) AS source
        ON target.TournamentKey = source.TournamentKey AND target.TeamName = source.TeamName
    WHEN MATCHED THEN
        UPDATE SET
            TournamentName  = @TournamentName,
            GroupName       = ISNULL(@GroupName, target.GroupName),
            Games           = @Games,
            Won             = @Won,
            Lost            = @Lost,
            Tied            = @Tied,
            GoalsFor        = @GoalsFor,
            GoalsAgainst    = @GoalsAgainst,
            Difference      = @Difference,
            Points          = @Points,
            TiedWeight      = @TiedWeight,
            GroupPlacement  = @GroupPlacement,
            UpdatedAt       = GETUTCDATE()
    WHEN NOT MATCHED THEN
        INSERT (TournamentKey, TournamentName, TeamName, GroupName, Games, Won, Lost, Tied, GoalsFor, GoalsAgainst, Difference, Points, TiedWeight, GroupPlacement)
        VALUES (@TournamentKey, @TournamentName, @TeamName, @GroupName, @Games, @Won, @Lost, @Tied, @GoalsFor, @GoalsAgainst, @Difference, @Points, @TiedWeight, @GroupPlacement);
END

GO
CREATE OR ALTER PROCEDURE usp_GetGroupRankings
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT RankingId, TournamentKey, TournamentName, TeamName, GroupName, Games, Won, Lost, Tied,
           GoalsFor, GoalsAgainst, Difference, Points, TiedWeight, GroupPlacement, UpdatedAt
    FROM GroupRankings
    WHERE TournamentKey = @TournamentKey
    ORDER BY GroupName, GroupPlacement, Points DESC;
END

-- =============================================
-- PlayerStatistics
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertPlayerStatistic
    @TournamentKey  UNIQUEIDENTIFIER,
    @TournamentName NVARCHAR(500),
    @LicenseNumber  NVARCHAR(100),
    @PlayerName     NVARCHAR(255),
    @TeamName       NVARCHAR(255),
    @Goals          INT,
    @Assists        INT,
    @Penalties      DECIMAL(10,2),
    @GamesPlayed    INT
AS
BEGIN
    SET NOCOUNT ON;

    -- Fall back to TournamentRosters when the caller sends no name.
    -- Searches across all tournaments by license number and falls back to
    -- FirstName + LastName if PlayerName column is also null.
    DECLARE @ResolvedName NVARCHAR(255) = NULLIF(LTRIM(RTRIM(@PlayerName)), '');
    IF @ResolvedName IS NULL
        SELECT TOP 1
            @ResolvedName = NULLIF(LTRIM(RTRIM(
                ISNULL(NULLIF(LTRIM(RTRIM(PlayerName)), ''),
                    LTRIM(RTRIM(ISNULL(FirstName, '') + ' ' + ISNULL(LastName, '')))
                )
            )), '')
        FROM TournamentRosters
        WHERE TournamentKey   = @TournamentKey
          AND LicenseNumber   = LTRIM(RTRIM(@LicenseNumber))
          AND IsBenchOfficial = 0
          AND (PlayerName IS NOT NULL OR FirstName IS NOT NULL OR LastName IS NOT NULL);

    MERGE PlayerStatistics AS target
    USING (SELECT @TournamentKey AS TournamentKey, @LicenseNumber AS LicenseNumber) AS source
        ON target.TournamentKey = source.TournamentKey AND target.LicenseNumber = source.LicenseNumber
    WHEN MATCHED THEN
        UPDATE SET
            TournamentName = @TournamentName,
            PlayerName  = ISNULL(@ResolvedName, target.PlayerName),
            TeamName    = @TeamName,
            Goals       = @Goals,
            Assists     = @Assists,
            Penalties   = @Penalties,
            GamesPlayed = @GamesPlayed,
            UpdatedAt   = GETUTCDATE()
    WHEN NOT MATCHED THEN
        INSERT (TournamentKey, TournamentName, LicenseNumber, PlayerName, TeamName, Goals, Assists, Penalties, GamesPlayed)
        VALUES (@TournamentKey, @TournamentName, @LicenseNumber, @ResolvedName, @TeamName, @Goals, @Assists, @Penalties, @GamesPlayed);
END

GO
CREATE OR ALTER PROCEDURE usp_GetPlayerStatistics
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        ps.StatId,
        ps.TournamentKey,
        ps.TournamentName,
        ps.LicenseNumber,
        CASE
            WHEN ps.PlayerName IS NULL OR ps.PlayerName = ''
            THEN tr.PlayerName
            ELSE ps.PlayerName
        END AS PlayerName,
        ps.TeamName,
        ps.Goals,
        ps.Assists,
        ps.Penalties,
        ps.GamesPlayed,
        ps.UpdatedAt
    FROM PlayerStatistics ps
    LEFT JOIN TournamentRosters tr
        ON  tr.TournamentKey  = ps.TournamentKey
        AND tr.LicenseNumber  = ps.LicenseNumber
        AND tr.IsBenchOfficial = 0
    WHERE ps.TournamentKey = @TournamentKey
    ORDER BY ps.Goals DESC, ps.Assists DESC;
END

-- =============================================
-- FinalPlacements
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertFinalPlacement
    @TournamentKey  UNIQUEIDENTIFIER,
    @TournamentName NVARCHAR(500),
    @TeamName       NVARCHAR(255),
    @FinalRanking   INT,
    @Iso3           NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NULLIF(LTRIM(RTRIM(@TeamName)), '') IS NULL RETURN;

    MERGE FinalPlacements AS target
    USING (SELECT @TournamentKey AS TournamentKey, @FinalRanking AS FinalRanking) AS source
        ON target.TournamentKey = source.TournamentKey AND target.FinalRanking = source.FinalRanking
    WHEN MATCHED THEN
        UPDATE SET
            TournamentName = @TournamentName,
            TeamName     = @TeamName,
            Iso3         = @Iso3,
            UpdatedAt    = GETUTCDATE()
    WHEN NOT MATCHED THEN
        INSERT (TournamentKey, TournamentName, TeamName, FinalRanking, Iso3)
        VALUES (@TournamentKey, @TournamentName, @TeamName, @FinalRanking, @Iso3);
END

GO
CREATE OR ALTER PROCEDURE usp_GetFinalPlacements
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PlacementId, TournamentKey, TournamentName, TeamName, FinalRanking, Iso3, UpdatedAt
    FROM FinalPlacements
    WHERE TournamentKey = @TournamentKey
    ORDER BY FinalRanking;
END

-- =============================================
-- Migration log
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_LogMigration
    @TournamentKey   UNIQUEIDENTIFIER,
    @TournamentName  NVARCHAR(500),
    @GamesCount      INT,
    @RankingsCount   INT,
    @StatisticsCount INT,
    @PlacementsCount INT,
    @Status          NVARCHAR(50),
    @ErrorMessage    NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    MERGE EventDataMigrationLog AS target
    USING (SELECT @TournamentKey AS TournamentKey) AS source
        ON target.TournamentKey = source.TournamentKey
    WHEN MATCHED THEN
        UPDATE SET
            MigratedAt      = GETUTCDATE(),
            TournamentName  = @TournamentName,
            GamesCount      = @GamesCount,
            RankingsCount   = @RankingsCount,
            StatisticsCount = @StatisticsCount,
            PlacementsCount = @PlacementsCount,
            Status          = @Status,
            ErrorMessage    = @ErrorMessage
    WHEN NOT MATCHED THEN
        INSERT (TournamentKey, TournamentName, GamesCount, RankingsCount, StatisticsCount, PlacementsCount, Status, ErrorMessage)
        VALUES (@TournamentKey, @TournamentName, @GamesCount, @RankingsCount, @StatisticsCount, @PlacementsCount, @Status, @ErrorMessage);
END
