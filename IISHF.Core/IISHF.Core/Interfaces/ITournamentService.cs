using IISHF.Core.Models;
using Microsoft.AspNetCore.Http;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace IISHF.Core.Interfaces
{
    public interface ITournamentService
    {
        int? CreateEvent(TournamentModel model);

        IContent CreateEventTeam(Team model, IPublishedContent tournament);

        Task<IContent>? AddGameSheetToGame(IFormFile file, string name, IPublishedContent game);


        IPublishedContent? GetTournament(int id);

        IPublishedContent? GetTournament(bool isChampionships, string titleEvent, string eventYear);

        IPublishedContent? FindTournament(int year, string titleEvent);

        IPublishedContent? GetTournamentTeamByName(string teamName, IPublishedContent tournament);

        IPublishedContent? GetTournamentTeamById(int id, IPublishedContent tournament);

        IPublishedContent? GetTournamentTeamByKey(Guid key, IPublishedContent tournament);

        Task UpdateGameWithResults(UpdateTeamScores model, IPublishedContent tournament);

        Task CreateEventGame(CreateScheduleGames model, IPublishedContent tournament);

        Task UpdateEventGame(CreateScheduleGames model, IPublishedContent tournament);

        Task UpdateTeamProperties(string propertyValue, string fieldName, IPublishedContent team);

        Task SetTeamInformationSubmissionDate(IPublishedContent team);

        Task ResetTeamInformationSubmission(IPublishedContent team);

        Task SetTeamItcSubmissionDateFromTeam(IPublishedContent team);

        Task SetSelectTeamCreator(IPublishedContent team);

        Task SetTeamItcNmaApprovalDate(IPublishedContent team);

        Task SetTeamItcIISHFApprovalDate(IPublishedContent team);

        Task SubmitTeamInformationToHost(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team);

        Task NotifyNmaApprover(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team);

        Task NotifyIISHFApprover(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team);

        Task UnsubmitItc(IPublishedContent team);

        Task CopyItc(IPublishedContent team, bool rejected = false);

        Task SetNmaCheckValue(IEnumerable<RosterApproval> rosterMembers, bool isNma);

        Task<RejectedRosterMembersModel> GetRejectedRosterMembers(int[] playerIds);

        Task ResetNmaApproval(IPublishedContent team);

        Task SetItcRejectionReason(IPublishedContent team);

        byte[] GenerateItcAsPdfFile(byte[] itcBytes);

        Task<byte[]> GenerateItcAsExcelFile(IPublishedContent team, IPublishedContent tournament);

        Task<ScheduleAndResultsViewModel> GetScheduleAndResults(int year, string titleEvent, int limit, int offset, bool todayOnly = false);

        Task SetTeamsInGroup(GroupInformation model, IPublishedContent tournament);

        Task LinkNmaTeamToTournamentTeam(IPublishedContent tournament, int teamId, int tournamentTeamId);

        Task NotifyTeamOfRejection(IPublishedContent team, IPublishedContent namTeam);

        IEnumerable<LiveFeedViewModel> GetLiveFeeds(IPublishedContent tournament);

        Task<GroupRankingsViewModel> GetGroupRankingsViewModel(int year, string titleEvent, string group);

        Task<FinalPlacementsViewModel> GetFinalPlacementsViewModel(int year, string titleEvent);

        Task<PlayerStatisticsViewModel> GetPlayerStatisticsViewModel(int year, string titleEvent, int limit);

        PermissionLetters? GetPermissionDocumentsViewModel(int tournamentId, int teamId);

        ITCEventInformationViewModel? GetEventInformationViewModel(int id);
    }
}
