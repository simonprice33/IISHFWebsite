-- =============================================
-- IISHF Tournament Tables
-- Holds all tournament operational data.
-- TournamentKey = Umbraco content node GUID throughout.
-- Images, media, documents, member accounts stay in Umbraco.
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TournamentEvents')
CREATE TABLE TournamentEvents (
    EventRowId          INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey       UNIQUEIDENTIFIER NOT NULL,
    TournamentName      NVARCHAR(500) NOT NULL,
    SanctionNumber      NVARCHAR(100) NULL,
    EventYear           INT NOT NULL,
    Category            NVARCHAR(100) NULL,        -- "European Cups" / "Championships"
    AgeGroup            NVARCHAR(50) NULL,
    TitleEvent          NVARCHAR(100) NULL,         -- EventShotCode
    IsChampionships     BIT NOT NULL DEFAULT 0,
    EventStartDate      DATETIME2 NULL,
    EventEndDate        DATETIME2 NULL,
    DueDate             AS (DATEADD(DAY, -56, EventStartDate)) PERSISTED,  -- 8 weeks before start
    HostClub            NVARCHAR(255) NULL,
    HostContact         NVARCHAR(255) NULL,
    HostPhoneNumber     NVARCHAR(100) NULL,
    HostEmail           NVARCHAR(255) NULL,
    HostWebsite         NVARCHAR(500) NULL,
    VenueName           NVARCHAR(255) NULL,
    VenueAddress        NVARCHAR(500) NULL,
    RinkLength          DECIMAL(10,2) NULL,
    RinkWidth           DECIMAL(10,2) NULL,
    RinkFloor           NVARCHAR(100) NULL,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT UQ_TournamentEvents_Key UNIQUE (TournamentKey)
);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TournamentTeams')
CREATE TABLE TournamentTeams (
    TeamRowId                   INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey               UNIQUEIDENTIFIER NOT NULL,
    TournamentName              NVARCHAR(500) NOT NULL,
    TeamKey                     UNIQUEIDENTIFIER NOT NULL,  -- tournament team GUID
    TeamName                    NVARCHAR(255) NOT NULL,
    NmaTeamKey                  UNIQUEIDENTIFIER NULL,       -- linked NMA team GUID
    NmaTeamId                   INT NULL,
    NmaKey                      UNIQUEIDENTIFIER NULL,
    NmaName                     NVARCHAR(255) NULL,
    NmaEmail                    NVARCHAR(255) NULL,
    CountryIso3                 NVARCHAR(10) NULL,
    [Group]                     NVARCHAR(100) NULL,
    JerseyOneColour             NVARCHAR(50) NULL,
    JerseyTwoColour             NVARCHAR(50) NULL,
    TeamSignatory               NVARCHAR(255) NULL,
    IssuingCountry              NVARCHAR(100) NULL,
    TeamContactName             NVARCHAR(255) NULL,
    TeamContactEmail            NVARCHAR(255) NULL,
    -- ITC status (documents stay in Umbraco)
    ItcSubmitted                BIT NOT NULL DEFAULT 0,
    ItcSubmissionDate           DATETIME2 NULL,
    ItcSubmittedBy              NVARCHAR(255) NULL,
    NmaApprovedDate             DATETIME2 NULL,
    NmaApprover                 NVARCHAR(255) NULL,
    IishfApprovedDate           DATETIME2 NULL,
    IishfApprover               NVARCHAR(255) NULL,
    ItcApproved                 BIT NOT NULL DEFAULT 0,
    ItcRejectionReason          NVARCHAR(MAX) NULL,
    -- Team information submission
    TeamInfoSubmitted           BIT NOT NULL DEFAULT 0,
    TeamInfoSubmissionDate      DATETIME2 NULL,
    TeamInfoSubmittedBy         NVARCHAR(255) NULL,
    LastReminderSent            DATETIME2 NULL,
    CreatedAt                   DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt                   DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT UQ_TournamentTeams_Key UNIQUE (TournamentKey, TeamKey)
);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TournamentRosters')
CREATE TABLE TournamentRosters (
    RosterRowId         INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey       UNIQUEIDENTIFIER NOT NULL,
    TournamentName      NVARCHAR(500) NOT NULL,
    TeamKey             UNIQUEIDENTIFIER NOT NULL,
    TeamName            NVARCHAR(255) NOT NULL,
    RosterMemberKey     UNIQUEIDENTIFIER NOT NULL,  -- Umbraco roster node GUID
    LicenseNumber       NVARCHAR(100) NULL,
    FirstName           NVARCHAR(255) NULL,
    LastName            NVARCHAR(255) NULL,
    PlayerName          NVARCHAR(500) NULL,
    DateOfBirth         DATE NULL,
    Gender              NVARCHAR(50) NULL,
    Nationality         NVARCHAR(100) NULL,
    Iso3                NVARCHAR(10) NULL,
    Role                NVARCHAR(100) NULL,
    JerseyNumber        INT NULL,
    IsBenchOfficial     BIT NOT NULL DEFAULT 0,
    IsGuest             BIT NOT NULL DEFAULT 0,
    NmaCheck            BIT NOT NULL DEFAULT 0,
    IishfCheck          BIT NOT NULL DEFAULT 0,
    Comments            NVARCHAR(MAX) NULL,
    CreatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT UQ_TournamentRosters_Key UNIQUE (TournamentKey, TeamKey, RosterMemberKey)
);

-- Indexes
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TournamentEvents_Year')
    CREATE INDEX IX_TournamentEvents_Year ON TournamentEvents(EventYear, EventEndDate) INCLUDE (TournamentKey, TournamentName, SanctionNumber, EventStartDate, DueDate);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TournamentTeams_TournamentKey')
    CREATE INDEX IX_TournamentTeams_TournamentKey ON TournamentTeams(TournamentKey) INCLUDE (TeamKey, TeamName, NmaName, NmaEmail, TeamContactName, TeamContactEmail, TeamInfoSubmitted, TeamInfoSubmissionDate, LastReminderSent);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TournamentRosters_TournamentTeam')
    CREATE INDEX IX_TournamentRosters_TournamentTeam ON TournamentRosters(TournamentKey, TeamKey) INCLUDE (LicenseNumber, PlayerName, Role, NmaCheck, IishfCheck);
