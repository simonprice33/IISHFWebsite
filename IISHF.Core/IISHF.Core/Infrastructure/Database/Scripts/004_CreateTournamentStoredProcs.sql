-- =============================================
-- IISHF Tournament Stored Procedures
-- =============================================

-- =============================================
-- TournamentEvents
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertTournamentEvent
    @TournamentKey   UNIQUEIDENTIFIER,
    @TournamentName  NVARCHAR(500),
    @SanctionNumber  NVARCHAR(100) = NULL,
    @EventYear       INT,
    @Category        NVARCHAR(100) = NULL,
    @AgeGroup        NVARCHAR(50) = NULL,
    @TitleEvent      NVARCHAR(100) = NULL,
    @IsChampionships BIT = 0,
    @EventStartDate  DATETIME2 = NULL,
    @EventEndDate    DATETIME2 = NULL,
    @HostClub        NVARCHAR(255) = NULL,
    @HostContact     NVARCHAR(255) = NULL,
    @HostPhoneNumber NVARCHAR(100) = NULL,
    @HostEmail       NVARCHAR(255) = NULL,
    @HostWebsite     NVARCHAR(500) = NULL,
    @VenueName       NVARCHAR(255) = NULL,
    @VenueAddress    NVARCHAR(500) = NULL,
    @RinkLength      DECIMAL(10,2) = NULL,
    @RinkWidth       DECIMAL(10,2) = NULL,
    @RinkFloor       NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    MERGE TournamentEvents AS target
    USING (SELECT @TournamentKey AS TournamentKey) AS source ON target.TournamentKey = source.TournamentKey
    WHEN MATCHED THEN UPDATE SET
        TournamentName  = @TournamentName,
        SanctionNumber  = @SanctionNumber,
        EventYear       = @EventYear,
        Category        = @Category,
        AgeGroup        = @AgeGroup,
        TitleEvent      = @TitleEvent,
        IsChampionships = @IsChampionships,
        EventStartDate  = @EventStartDate,
        EventEndDate    = @EventEndDate,
        HostClub        = @HostClub,
        HostContact     = @HostContact,
        HostPhoneNumber = @HostPhoneNumber,
        HostEmail       = @HostEmail,
        HostWebsite     = @HostWebsite,
        VenueName       = @VenueName,
        VenueAddress    = @VenueAddress,
        RinkLength      = @RinkLength,
        RinkWidth       = @RinkWidth,
        RinkFloor       = @RinkFloor,
        UpdatedAt       = GETUTCDATE()
    WHEN NOT MATCHED THEN INSERT
        (TournamentKey, TournamentName, SanctionNumber, EventYear, Category, AgeGroup, TitleEvent,
         IsChampionships, EventStartDate, EventEndDate, HostClub, HostContact, HostPhoneNumber,
         HostEmail, HostWebsite, VenueName, VenueAddress, RinkLength, RinkWidth, RinkFloor)
    VALUES
        (@TournamentKey, @TournamentName, @SanctionNumber, @EventYear, @Category, @AgeGroup, @TitleEvent,
         @IsChampionships, @EventStartDate, @EventEndDate, @HostClub, @HostContact, @HostPhoneNumber,
         @HostEmail, @HostWebsite, @VenueName, @VenueAddress, @RinkLength, @RinkWidth, @RinkFloor);
END

GO
CREATE OR ALTER PROCEDURE usp_GetTournamentEvent
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM TournamentEvents WHERE TournamentKey = @TournamentKey;
END

GO
CREATE OR ALTER PROCEDURE usp_GetTournamentsByYear
    @EventYear INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM TournamentEvents
    WHERE EventYear = @EventYear
    ORDER BY Category, TournamentName;
END

-- =============================================
-- TournamentTeams
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertTournamentTeam
    @TournamentKey   UNIQUEIDENTIFIER,
    @TournamentName  NVARCHAR(500),
    @TeamKey         UNIQUEIDENTIFIER,
    @TeamName        NVARCHAR(255),
    @NmaTeamKey      UNIQUEIDENTIFIER = NULL,
    @NmaTeamId       INT = NULL,
    @NmaKey          UNIQUEIDENTIFIER = NULL,
    @NmaName         NVARCHAR(255) = NULL,
    @NmaEmail        NVARCHAR(255) = NULL,
    @CountryIso3     NVARCHAR(10) = NULL,
    @Group           NVARCHAR(100) = NULL,
    @JerseyOneColour NVARCHAR(50) = NULL,
    @JerseyTwoColour NVARCHAR(50) = NULL,
    @TeamSignatory   NVARCHAR(255) = NULL,
    @IssuingCountry  NVARCHAR(100) = NULL,
    @TeamContactName  NVARCHAR(255) = NULL,
    @TeamContactEmail NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    MERGE TournamentTeams AS target
    USING (SELECT @TournamentKey AS TournamentKey, @TeamKey AS TeamKey) AS source
        ON target.TournamentKey = source.TournamentKey AND target.TeamKey = source.TeamKey
    WHEN MATCHED THEN UPDATE SET
        TournamentName   = @TournamentName,
        TeamName         = @TeamName,
        NmaTeamKey       = @NmaTeamKey,
        NmaTeamId        = @NmaTeamId,
        NmaKey           = @NmaKey,
        NmaName          = @NmaName,
        NmaEmail         = @NmaEmail,
        CountryIso3      = @CountryIso3,
        [Group]          = @Group,
        JerseyOneColour  = @JerseyOneColour,
        JerseyTwoColour  = @JerseyTwoColour,
        TeamSignatory    = @TeamSignatory,
        IssuingCountry   = @IssuingCountry,
        TeamContactName  = @TeamContactName,
        TeamContactEmail = @TeamContactEmail,
        UpdatedAt        = GETUTCDATE()
    WHEN NOT MATCHED THEN INSERT
        (TournamentKey, TournamentName, TeamKey, TeamName, NmaTeamKey, NmaTeamId, NmaKey,
         NmaName, NmaEmail, CountryIso3, [Group], JerseyOneColour, JerseyTwoColour,
         TeamSignatory, IssuingCountry, TeamContactName, TeamContactEmail)
    VALUES
        (@TournamentKey, @TournamentName, @TeamKey, @TeamName, @NmaTeamKey, @NmaTeamId, @NmaKey,
         @NmaName, @NmaEmail, @CountryIso3, @Group, @JerseyOneColour, @JerseyTwoColour,
         @TeamSignatory, @IssuingCountry, @TeamContactName, @TeamContactEmail);
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamItcStatus
    @TournamentKey    UNIQUEIDENTIFIER,
    @TeamKey          UNIQUEIDENTIFIER,
    @ItcSubmitted     BIT,
    @ItcSubmissionDate DATETIME2 = NULL,
    @ItcSubmittedBy   NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        ItcSubmitted     = @ItcSubmitted,
        ItcSubmissionDate = @ItcSubmissionDate,
        ItcSubmittedBy   = @ItcSubmittedBy,
        UpdatedAt        = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamNmaApproval
    @TournamentKey  UNIQUEIDENTIFIER,
    @TeamKey        UNIQUEIDENTIFIER,
    @ApprovedDate   DATETIME2 = NULL,
    @Approver       NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        NmaApprovedDate = @ApprovedDate,
        NmaApprover     = @Approver,
        UpdatedAt       = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamIishfApproval
    @TournamentKey  UNIQUEIDENTIFIER,
    @TeamKey        UNIQUEIDENTIFIER,
    @ApprovedDate   DATETIME2 = NULL,
    @Approver       NVARCHAR(255) = NULL,
    @ItcApproved    BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        IishfApprovedDate = @ApprovedDate,
        IishfApprover     = @Approver,
        ItcApproved       = @ItcApproved,
        UpdatedAt         = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamItcRejection
    @TournamentKey     UNIQUEIDENTIFIER,
    @TeamKey           UNIQUEIDENTIFIER,
    @RejectionReason   NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        ItcRejectionReason = @RejectionReason,
        ItcSubmitted       = 0,
        ItcSubmissionDate  = NULL,
        ItcSubmittedBy     = NULL,
        NmaApprovedDate    = NULL,
        NmaApprover        = NULL,
        ItcApproved        = 0,
        UpdatedAt          = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamSubmissionStatus
    @TournamentKey        UNIQUEIDENTIFIER,
    @TeamKey              UNIQUEIDENTIFIER,
    @TeamInfoSubmitted    BIT,
    @SubmissionDate       DATETIME2 = NULL,
    @SubmittedBy          NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        TeamInfoSubmitted      = @TeamInfoSubmitted,
        TeamInfoSubmissionDate = @SubmissionDate,
        TeamInfoSubmittedBy    = @SubmittedBy,
        UpdatedAt              = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateTeamLastReminderSent
    @TournamentKey  UNIQUEIDENTIFIER,
    @TeamKey        UNIQUEIDENTIFIER,
    @ReminderDate   DATETIME2
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        LastReminderSent = @ReminderDate,
        UpdatedAt        = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_ResetTeamSubmissionStatus
    @TournamentKey UNIQUEIDENTIFIER,
    @TeamKey       UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        TeamInfoSubmitted      = 0,
        TeamInfoSubmissionDate = NULL,
        TeamInfoSubmittedBy    = NULL,
        UpdatedAt              = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_ResetTeamItcStatus
    @TournamentKey UNIQUEIDENTIFIER,
    @TeamKey       UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentTeams SET
        ItcSubmitted      = 0,
        ItcSubmissionDate = NULL,
        ItcSubmittedBy    = NULL,
        NmaApprovedDate   = NULL,
        NmaApprover       = NULL,
        IishfApprovedDate = NULL,
        IishfApprover     = NULL,
        ItcApproved       = 0,
        UpdatedAt         = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

GO
CREATE OR ALTER PROCEDURE usp_GetTournamentTeams
    @TournamentKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM TournamentTeams
    WHERE TournamentKey = @TournamentKey
    ORDER BY TeamName;
END

GO
CREATE OR ALTER PROCEDURE usp_DeleteTournamentTeam
    @TournamentKey UNIQUEIDENTIFIER,
    @TeamKey       UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM TournamentTeams
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;

    DELETE FROM TournamentRosters
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey;
END

-- =============================================
-- TournamentRosters
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_UpsertRosterMember
    @TournamentKey    UNIQUEIDENTIFIER,
    @TournamentName   NVARCHAR(500),
    @TeamKey          UNIQUEIDENTIFIER,
    @TeamName         NVARCHAR(255),
    @RosterMemberKey  UNIQUEIDENTIFIER,
    @LicenseNumber    NVARCHAR(100) = NULL,
    @FirstName        NVARCHAR(255) = NULL,
    @LastName         NVARCHAR(255) = NULL,
    @PlayerName       NVARCHAR(500) = NULL,
    @DateOfBirth      DATE = NULL,
    @Gender           NVARCHAR(50) = NULL,
    @Nationality      NVARCHAR(100) = NULL,
    @Iso3             NVARCHAR(10) = NULL,
    @Role             NVARCHAR(100) = NULL,
    @JerseyNumber     INT = NULL,
    @IsBenchOfficial  BIT = 0,
    @IsGuest          BIT = 0,
    @NmaCheck         BIT = 0,
    @IishfCheck       BIT = 0,
    @Comments         NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    MERGE TournamentRosters AS target
    USING (SELECT @TournamentKey AS TournamentKey, @TeamKey AS TeamKey, @RosterMemberKey AS RosterMemberKey) AS source
        ON target.TournamentKey = source.TournamentKey
        AND target.TeamKey = source.TeamKey
        AND target.RosterMemberKey = source.RosterMemberKey
    WHEN MATCHED THEN UPDATE SET
        TournamentName  = @TournamentName,
        TeamName        = @TeamName,
        LicenseNumber   = @LicenseNumber,
        FirstName       = @FirstName,
        LastName        = @LastName,
        PlayerName      = @PlayerName,
        DateOfBirth     = @DateOfBirth,
        Gender          = @Gender,
        Nationality     = @Nationality,
        Iso3            = @Iso3,
        Role            = @Role,
        JerseyNumber    = @JerseyNumber,
        IsBenchOfficial = @IsBenchOfficial,
        IsGuest         = @IsGuest,
        NmaCheck        = @NmaCheck,
        IishfCheck      = @IishfCheck,
        Comments        = @Comments,
        UpdatedAt       = GETUTCDATE()
    WHEN NOT MATCHED THEN INSERT
        (TournamentKey, TournamentName, TeamKey, TeamName, RosterMemberKey, LicenseNumber,
         FirstName, LastName, PlayerName, DateOfBirth, Gender, Nationality, Iso3,
         Role, JerseyNumber, IsBenchOfficial, IsGuest, NmaCheck, IishfCheck, Comments)
    VALUES
        (@TournamentKey, @TournamentName, @TeamKey, @TeamName, @RosterMemberKey, @LicenseNumber,
         @FirstName, @LastName, @PlayerName, @DateOfBirth, @Gender, @Nationality, @Iso3,
         @Role, @JerseyNumber, @IsBenchOfficial, @IsGuest, @NmaCheck, @IishfCheck, @Comments);
END

GO
CREATE OR ALTER PROCEDURE usp_GetRosterMembers
    @TournamentKey UNIQUEIDENTIFIER,
    @TeamKey       UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM TournamentRosters
    WHERE TournamentKey = @TournamentKey AND TeamKey = @TeamKey
    ORDER BY PlayerName;
END

GO
CREATE OR ALTER PROCEDURE usp_DeleteRosterMember
    @RosterMemberKey UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM TournamentRosters WHERE RosterMemberKey = @RosterMemberKey;
END

GO
CREATE OR ALTER PROCEDURE usp_UpdateRosterNmaChecks
    @TournamentKey UNIQUEIDENTIFIER,
    @TeamKey       UNIQUEIDENTIFIER,
    @LicenseNumber NVARCHAR(100),
    @NmaCheck      BIT,
    @IishfCheck    BIT,
    @Comments      NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE TournamentRosters SET
        NmaCheck    = @NmaCheck,
        IishfCheck  = @IishfCheck,
        Comments    = @Comments,
        UpdatedAt   = GETUTCDATE()
    WHERE TournamentKey = @TournamentKey
      AND TeamKey = @TeamKey
      AND LicenseNumber = @LicenseNumber;
END

-- =============================================
-- Dashboard query — replaces the N+1 in
-- CurrentYearTeamInformationSubmissionStatus
-- =============================================

GO
CREATE OR ALTER PROCEDURE usp_GetCurrentYearSubmissionStatus
    @EventYear INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        te.TournamentKey,
        te.TournamentName,
        te.SanctionNumber,
        te.EventStartDate,
        te.EventEndDate,
        te.DueDate,
        te.Category,
        tt.TeamKey,
        tt.TeamName,
        tt.NmaName,
        tt.NmaEmail,
        tt.TeamContactName,
        tt.TeamContactEmail,
        tt.TeamInfoSubmitted,
        tt.TeamInfoSubmissionDate,
        tt.LastReminderSent,
        tt.ItcSubmitted,
        tt.ItcSubmissionDate,
        tt.ItcApproved,
        tt.NmaApprovedDate,
        tt.IishfApprovedDate
    FROM TournamentEvents te
    INNER JOIN TournamentTeams tt ON te.TournamentKey = tt.TournamentKey
    WHERE te.EventYear = @EventYear
      AND (te.EventEndDate IS NULL OR te.EventEndDate >= GETUTCDATE())
    ORDER BY te.TournamentName, tt.TeamName;
END
