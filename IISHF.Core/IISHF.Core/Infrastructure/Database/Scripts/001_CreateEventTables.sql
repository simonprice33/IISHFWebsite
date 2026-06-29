-- =============================================
-- IISHF Custom Event Tables
-- Run once against the production database
--
-- TournamentKey is the Umbraco content node GUID (IPublishedContent.Key).
-- This is stable across edits and preserved by uSync. It is the sole
-- partition key for all tables — every read and write must supply it,
-- making cross-event data contamination physically impossible at the
-- SQL level via the composite UNIQUE constraints.
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EventGames')
CREATE TABLE EventGames (
    GameId          INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey   UNIQUEIDENTIFIER NOT NULL,   -- Umbraco content node GUID
    TournamentName  NVARCHAR(500) NOT NULL,       -- human-readable, for diagnostics
    GameNumber      INT NOT NULL,
    HomeTeam        NVARCHAR(255) NULL,
    AwayTeam        NVARCHAR(255) NULL,
    HomeScore       INT NULL,
    AwayScore       INT NULL,
    ScheduledAt     DATETIME2 NULL,
    GroupName       NVARCHAR(100) NULL,
    Remarks         NVARCHAR(500) NULL,
    CreatedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    -- Composite unique: same game number can exist in many tournaments, never cross-contaminate
    CONSTRAINT UQ_EventGames_Tournament_Game UNIQUE (TournamentKey, GameNumber)
);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GroupRankings')
CREATE TABLE GroupRankings (
    RankingId       INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey   UNIQUEIDENTIFIER NOT NULL,
    TournamentName  NVARCHAR(500) NOT NULL,
    TeamName        NVARCHAR(255) NOT NULL,
    GroupName       NVARCHAR(100) NULL,
    Games           INT NOT NULL DEFAULT 0,
    Won             INT NOT NULL DEFAULT 0,
    Lost            INT NOT NULL DEFAULT 0,
    Tied            INT NOT NULL DEFAULT 0,
    GoalsFor        INT NOT NULL DEFAULT 0,
    GoalsAgainst    INT NOT NULL DEFAULT 0,
    Difference      INT NOT NULL DEFAULT 0,
    Points          INT NOT NULL DEFAULT 0,
    TiedWeight      DECIMAL(10,4) NULL,
    GroupPlacement  INT NULL,
    UpdatedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    -- Same team name (e.g. "Germany") can appear in many tournaments
    CONSTRAINT UQ_GroupRankings_Tournament_Team UNIQUE (TournamentKey, TeamName)
);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PlayerStatistics')
CREATE TABLE PlayerStatistics (
    StatId          INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey   UNIQUEIDENTIFIER NOT NULL,
    TournamentName  NVARCHAR(500) NOT NULL,
    LicenseNumber   NVARCHAR(100) NOT NULL,
    PlayerName      NVARCHAR(255) NULL,
    TeamName        NVARCHAR(255) NULL,
    Goals           INT NOT NULL DEFAULT 0,
    Assists         INT NOT NULL DEFAULT 0,
    Penalties       DECIMAL(10,2) NOT NULL DEFAULT 0,
    GamesPlayed     INT NOT NULL DEFAULT 0,
    UpdatedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    -- Same player (license) can play in many tournaments
    CONSTRAINT UQ_PlayerStats_Tournament_License UNIQUE (TournamentKey, LicenseNumber)
);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'FinalPlacements')
CREATE TABLE FinalPlacements (
    PlacementId     INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey   UNIQUEIDENTIFIER NOT NULL,
    TournamentName  NVARCHAR(500) NOT NULL,
    TeamName        NVARCHAR(255) NOT NULL,
    FinalRanking    INT NOT NULL,
    Iso3            NVARCHAR(10) NULL,
    UpdatedAt       DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT UQ_FinalPlacements_Tournament_Team UNIQUE (TournamentKey, TeamName)
);

-- Covering indexes — all queries filter by TournamentKey first
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EventGames_TournamentKey')
    CREATE INDEX IX_EventGames_TournamentKey ON EventGames(TournamentKey) INCLUDE (GameNumber, HomeTeam, AwayTeam, HomeScore, AwayScore, ScheduledAt);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_GroupRankings_TournamentKey')
    CREATE INDEX IX_GroupRankings_TournamentKey ON GroupRankings(TournamentKey) INCLUDE (TeamName, GroupName, Points, GroupPlacement);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_PlayerStatistics_TournamentKey')
    CREATE INDEX IX_PlayerStatistics_TournamentKey ON PlayerStatistics(TournamentKey) INCLUDE (LicenseNumber, PlayerName, TeamName, Goals, Assists);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_FinalPlacements_TournamentKey')
    CREATE INDEX IX_FinalPlacements_TournamentKey ON FinalPlacements(TournamentKey) INCLUDE (TeamName, FinalRanking);

-- Migration tracking
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EventDataMigrationLog')
CREATE TABLE EventDataMigrationLog (
    LogId           INT IDENTITY(1,1) PRIMARY KEY,
    TournamentKey   UNIQUEIDENTIFIER NOT NULL,
    TournamentName  NVARCHAR(500) NULL,
    MigratedAt      DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    GamesCount      INT NOT NULL DEFAULT 0,
    RankingsCount   INT NOT NULL DEFAULT 0,
    StatisticsCount INT NOT NULL DEFAULT 0,
    PlacementsCount INT NOT NULL DEFAULT 0,
    Status          NVARCHAR(50) NOT NULL DEFAULT 'Pending',
    ErrorMessage    NVARCHAR(MAX) NULL,
    CONSTRAINT UQ_MigrationLog_TournamentKey UNIQUE (TournamentKey)
);
