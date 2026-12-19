using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Web.Common.Security;
using Umbraco.Extensions;

namespace IISHF.Extensions
{
    /// <summary>
    /// Lets website members sign in through IISHF Security (OpenID Connect, authorization code + PKCE).
    /// Disabled unless SecuritySso:Enabled is true. Members are linked by email, or created on first sign-in.
    /// </summary>
    public class SecuritySsoComposer : IComposer
    {
        public const string SchemeName = "IISHFSecurity";

        public void Compose(IUmbracoBuilder builder)
        {
            var section = builder.Config.GetSection("SecuritySso");
            if (!section.GetValue<bool>("Enabled"))
            {
                return;
            }

            var authority = section.GetValue<string>("Authority")
                            ?? throw new InvalidOperationException("SecuritySso:Authority is required.");
            var clientId = section.GetValue<string>("ClientId") ?? "website";
            var memberType = section.GetValue<string>("DefaultMemberType") ?? "Member";
            var memberGroup = section.GetValue<string>("DefaultMemberGroup") ?? "Standard User";
            var requireHttps = section.GetValue("RequireHttpsMetadata", true);

            // Cookies are host-scoped, not port-scoped, so on localhost the member cookie would overwrite
            // Security's own Identity cookie and break SSO. A distinct name keeps them apart.
            builder.Services.PostConfigure<CookieAuthenticationOptions>(
                IdentityConstants.ApplicationScheme,
                o => o.Cookie.Name = ".IISHF.Website.Member");

            builder.AddMemberExternalLogins(logins => logins.AddMemberLogin(
                members => members.AddOpenIdConnect(
                    members.SchemeForMembers(SchemeName),
                    "IISHF Security",
                    options =>
                    {
                        options.Authority = authority;
                        options.ClientId = clientId;
                        options.RequireHttpsMetadata = requireHttps;
                        options.ResponseType = "code";
                        options.ResponseMode = "query";
                        options.UsePkce = true;
                        options.CallbackPath = "/signin-oidc-security";
                        options.SignedOutCallbackPath = "/signout-callback-oidc-security";
                        // Query response mode is a top-level GET, so Lax cookies work, including over http on localhost.
                        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                        options.NonceCookie.SameSite = SameSiteMode.Lax;
                        options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                        options.Events.OnTicketReceived = context =>
                        {
                            // Umbraco needs a display name to create a member; fall back to the email.
                            if (context.Principal?.Identity is System.Security.Claims.ClaimsIdentity identity
                                && string.IsNullOrWhiteSpace(identity.Name))
                            {
                                var email = identity.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                                            ?? identity.FindFirst("email")?.Value;
                                if (!string.IsNullOrWhiteSpace(email))
                                {
                                    identity.AddClaim(new System.Security.Claims.Claim(identity.NameClaimType, email));
                                }
                            }
                            return Task.CompletedTask;
                        };
                        options.SaveTokens = false;
                        options.GetClaimsFromUserInfoEndpoint = true;
                        options.Scope.Clear();
                        options.Scope.Add("openid");
                        options.Scope.Add("profile");
                        options.Scope.Add("email");
                        options.Scope.Add("roles");
                    }),
                providerOptions =>
                {
                    providerOptions.AutoLinkOptions = new MemberExternalSignInAutoLinkOptions(
                        autoLinkExternalAccount: true,
                        defaultIsApproved: true,
                        defaultMemberTypeAlias: memberType,
                        defaultMemberGroups: new[] { memberGroup });
                }));
        }
    }
}
