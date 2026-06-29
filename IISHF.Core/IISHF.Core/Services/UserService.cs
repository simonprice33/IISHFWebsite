using System.Text.Json;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using IMediaService = IISHF.Core.Interfaces.IMediaService;
using Member = IISHF.Core.Models.Member;

namespace IISHF.Core.Services
{
    public class UserService : Interfaces.IUserService
    {
        private readonly IUmbracoContextAccessor _umbracoContextAccessor;
        private readonly IUmbracoDatabaseFactory _databaseFactory;
        private readonly ServiceContext _services;
        private readonly AppCaches _appCaches;
        private readonly IProfilingLogger _profilingLogger;
        private readonly IPublishedUrlProvider _publishedUrlProvider;
        private readonly IPublishedContentQuery _contentQuery;
        private readonly IContentService _contentService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMemberManager _memberManager;
        private readonly IEmailService _emailService;
        private readonly ILogger<UserService> _logger;
        private readonly IMediaService _iishfMediaService;

        public UserService(IUmbracoContextAccessor umbracoContextAccessor,
            IUmbracoDatabaseFactory databaseFactory,
            ServiceContext services,
            AppCaches appCaches,
            IProfilingLogger profilingLogger,
            IPublishedUrlProvider publishedUrlProvider,
            IPublishedContentQuery contentQuery,
            IContentService contentService,
            IHttpContextAccessor httpContextAccessor,
            IMemberManager memberManager,
            IEmailService emailService,
            ILogger<UserService> logger,
            IMediaService iishfMediaService
            )
        {
            _umbracoContextAccessor = umbracoContextAccessor;
            _databaseFactory = databaseFactory;
            _services = services;
            _appCaches = appCaches;
            _profilingLogger = profilingLogger;
            _publishedUrlProvider = publishedUrlProvider;
            _contentQuery = contentQuery;
            _contentService = contentService;
            _httpContextAccessor = httpContextAccessor;
            _memberManager = memberManager;
            _emailService = emailService;
            _logger = logger;
            _iishfMediaService = iishfMediaService;
        }

        public async Task<IMember> RegisterUser(RegisterViewModel model)
        {
            var identityUser =
                MemberIdentityUser.CreateNew(model.EmailAddress, model.EmailAddress, "Member", true, $"{model.FirstName} {model.LastName}");
            await _memberManager.CreateAsync(identityUser, model.Password);

            var newMember = _services.MemberService.GetById(int.Parse(identityUser.Id));
            _services.MemberService.AssignRole(newMember.Id, "Standard User");

            var token = Guid.NewGuid();
            newMember.SetValue("emailVerificationToken", token);

            // Apply invitation values — SetMemberInvitationValues does its own Save
            var invitation = _contentQuery.Content(model.InvitationKey);
            if (invitation != null)
            {
                SetMemberInvitationValues(model, invitation, newMember);
            }
            else
            {
                // No invitation — save the token manually
                _services.MemberService.Save(newMember);
            }

            var template = _iishfMediaService.GetMediaTemplate("MemberRegistration");
            var templateUri = _iishfMediaService.GetTemplateUrl(template);

            await _emailService.SendRegistrationConfirmation(new Member()
            {
                Name = $"{model.FirstName} {model.LastName}",
                EmailAddress = model.EmailAddress,
                Token = token,
                TokenUrl = new Uri($"{_httpContextAccessor.HttpContext.Request.Scheme}://{_httpContextAccessor.HttpContext.Request.Host}/verify?token={token}")
            }, templateUri, "IISHF Membership registration");

            // Final save to record that the verification email was sent
            newMember.SetValue("verificationEmailSentDate", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
            _services.MemberService.Save(newMember);

            return newMember;
        }

        public Task ApplyInvitationToExistingMember(IMember member, RegisterViewModel model)
        {
            var invitation = _contentQuery.Content(model.InvitationKey);
            if (invitation != null)
            {
                SetMemberInvitationValues(model, invitation, member);
            }
            return Task.CompletedTask;
        }

        private void SetMemberInvitationValues(RegisterViewModel model, IPublishedContent? invitation, IMember newMember)
        {
            // Set all member properties first — caller does a single Save at the end
            newMember.SetValue("isNMA", invitation.Value<bool>("isNma"));
            newMember.SetValue("isIISHF", invitation.Value<bool>("isIISHF"));
            newMember.SetValue("isClubContact", invitation.Value<bool>("isClubContact"));
            newMember.SetValue("nationalMemberAssosiciation", invitation.Value<string>("nma"));

            var roles = invitation.Children;

            if (invitation.Value<bool>("isClubContact"))
            {
                var club = _contentQuery.Content(invitation.Value<Guid>("clubKey"));
                var clubContent = _contentService.GetById(club.Id);
                clubContent.SetValue("primaryClubContactEmail", invitation.Value<string>("emailAddress"));
                clubContent.SetValue("primaryClubContact", invitation.Value<string>("inviteeName"));
                _contentService.SaveAndPublish(clubContent);

                // Set clubName on member — saved once by caller
                newMember.SetValue("clubName", club.Name);
            }

            if (invitation.Value<bool>("teamAdministrator"))
            {
                var ageGroups = new List<string>();
                var teamsToSave = new List<IContent>();

                foreach (var team in invitation.Children().Where(x => x.ContentType.Alias == "memberInvitationTeam"))
                {
                    var invitationTeam = _contentQuery.Content(team.Value<Guid>("teamKey"));
                    var teamContent = _contentService.GetById(invitationTeam.Id);
                    teamContent.SetValue("teamContactEmail", invitation.Value<string>("emailAddress"));
                    teamContent.SetValue("teamContactName", invitation.Value<string>("inviteeName"));
                    teamsToSave.Add(teamContent);

                    var ageGroup = invitationTeam.Parent.Name;
                    if (ageGroup != null && ageGroup.Contains("Women", StringComparison.InvariantCultureIgnoreCase))
                        ageGroup = "Women";

                    ageGroups.Add(ageGroup);
                }

                foreach (var team in teamsToSave)
                    _contentService.SaveAndPublish(team);

                newMember.SetValue("ageGroup", JsonSerializer.Serialize(ageGroups));
                newMember.SetValue("teamAdministrator", true);

                var club = _contentQuery.Content(invitation.Value<Guid>("clubKey"));
                newMember.SetValue("clubName", club.Name);
            }

            if (invitation.Value<bool>("isIISHF"))
            {
                var nma = _contentQuery.Content(invitation.Value<Guid>("nmaKey"));
                newMember.SetValue("nationalMemberAssosiciation", nma.Name);
            }

            if (invitation.Value<bool>("isNma"))
            {
                var nma = _contentQuery.Content(invitation.Value<Guid>("nmaKey"));
                var nmaContact = _contentService.Create($"{model.FirstName} {model.LastName}", nma.Id, "nMAContact");
                nmaContact.SetValue("contactName", $"{model.FirstName} {model.LastName}");
                nmaContact.SetValue("nMAContactEmail", model.EmailAddress);
                var contactRoles = invitation.Children().Where(x => x.ContentType.Alias == "memberInvitionNmaRole");
                nmaContact.SetValue("nmaContactRole", string.Join(", ", contactRoles.Select(x => x.Name).ToList()));

                if (roles.Any())
                {
                    var nmaItcApprover = roles.SingleOrDefault(x => x.Name == "ITC Approver")?.Name ?? string.Empty;
                    newMember.SetValue("nMAITCApprover", !string.IsNullOrWhiteSpace(nmaItcApprover));
                }

                _contentService.SaveAndPublish(nmaContact);
            }

            // Single save for all member property changes — caller may do an additional
            // save for verificationEmailSentDate after email is sent
            _services.MemberService.Save(newMember);
        }

        public Guid GetVerificationKey(IMember member, Guid token, bool redirectToPasswordReset)
        {
            var verified = member.GetValue<bool>("emailVerified");
            if (verified)
            {
                var exception = new MemberAccessException("Verification code has already been validated.");
                _logger.LogError(exception, "Member {memberId} with verification code {verificationCode} has already been validated", member.Id, token);
                throw exception;
            }

            member.SetValue("emailVerified", true);
            member.SetValue("emailVerificationDate", DateTime.UtcNow);
            _services.MemberService.Save(member);

            var rootContent = _contentQuery.ContentAtRoot().ToList();

            var loginContent = rootContent
                .FirstOrDefault(x => x.Name == "Home")!.Children()?
                .FirstOrDefault(x => x.Name == "Login");

            return loginContent.Key;
        }

        public IMember GetMembersByPropertyValue(string token, string property)
        {
            return _services.MemberService.GetMembersByPropertyValue(property, token).SingleOrDefault();
        }

        public async Task<IdentityResult> UpdatePassword(string email, string password)
        {
            var memberIdentity = await _memberManager.FindByEmailAsync(email);
            var resetToken = await _memberManager.GeneratePasswordResetTokenAsync(memberIdentity);
            var result = await _memberManager.ResetPasswordAsync(memberIdentity, resetToken, password);

            return result;
        }
    }
}
