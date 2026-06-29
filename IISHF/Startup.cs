using System.Configuration;
using IISHF.Core.Configurations;
using IISHF.Core.Hubs;
using IISHF.Core.Infrastructure;
using IISHF.Core.Infrastructure.Mail;
using IISHF.Core.Interfaces;
using IISHF.Core.Services;
using IISHF.Core.Services.Data;
using IISHF.Core.Settings;
using IISHF.ExcelToPdf.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Services;
using Umbraco.StorageProviders.AzureBlob;
using FileService = IISHF.Core.Services.FileService;
using HttpClient = IISHF.Core.Services.HttpClient;
using IMediaService = IISHF.Core.Interfaces.IMediaService;
using IUserService = IISHF.Core.Interfaces.IUserService;
using MediaService = IISHF.Core.Services.MediaService;

namespace IISHF
{
    public class Startup
    {
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;

        public Startup(IWebHostEnvironment webHostEnvironment, IConfiguration config)
        {
            _env = webHostEnvironment ?? throw new ArgumentNullException(nameof(webHostEnvironment));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(IServiceCollection services)
        {
            // Bind and register settings
            var apiKeySettings = new ApiKeySettings();
            _config.Bind("ApiKeySettings", apiKeySettings);
            services.AddSingleton(apiKeySettings);

            services.Configure<SendGridConfiguration>(_config.GetSection("SendGridConfiguration"));
            services.Configure<EmailConfiguration>(_config.GetSection("EmailSettings"));
            services.Configure<ServiceBusSettings>(_config.GetSection("ServiceBusSettings"));

            // Dependency injection for services
            services.AddScoped<IHttpClient, HttpClient>();
            services.AddScoped<IApprovals, ApprovalService>();
            services.AddScoped<ITournamentService, TournamentService>();
            services.AddScoped<IEventResultsService, EventResultsService>();
            services.AddScoped<IMediaService, MediaService>();
            services.AddScoped<IRosterService, RosterService>();
            services.AddScoped<IContactServices, ContactServices>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IInvitationService, InvitationService>();
            services.AddScoped<ITeamService, TeamService>();
            services.AddScoped<IMessageSender, ServiceBusMessagingService>();
            services.AddScoped<INMAService, NMAService>();
            services.AddScoped<IUserInvitationService, UserInvitationService>();
            services.AddScoped<Core.Interfaces.IFileService, FileService>();
            services.AddScoped<IExcelToPdf, ExcelToPdf.Services.ExcelToPdfLibreOffice>();


            services.AddTransient<IEmailService>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var provider = config.GetValue<string>("EmailProvider");

                return provider?.ToUpper() switch
                {
                    "SMTP" => ActivatorUtilities.CreateInstance<SmtpEmailService>(sp),
                    "SENDGRID" => ActivatorUtilities.CreateInstance<EmailService>(sp),
                    _ => throw new InvalidOperationException("Invalid EmailProvider setting.")
                };
            });


            // Umbraco and Azure Blob integration
            services.AddUmbraco(_env, _config)
                .AddBackOffice()
                .AddWebsite()
                .AddDeliveryApi()
                .AddComposers()
                //.AddAzureBlobMediaFileSystem()
                //.AddAzureBlobImageSharpCache()
                .Build();

            services.AddSingleton<IEmailSender, UmbracoMailSender>();


            // Persist Data Protection keys to disk so antiforgery tokens survive
            // app restarts and NSSM service recovery. Without this, every restart
            // invalidates existing browser sessions causing 500 errors on page load.
            services.AddDataProtection()
                .PersistKeysToFileSystem(new System.IO.DirectoryInfo(@"C:\Sites\iishf.com\DataProtection-Keys"))
                .SetApplicationName("IISHF");

            // ── Tournament Data Service ─────────────────────────────────────────────
            // Always registered — controllers dual-write to both Umbraco and SQL.
            // Images, media, documents, member accounts remain in Umbraco only.
            services.AddScoped<SqlTournamentDataService>();

            // ── Event Data Store ────────────────────────────────────────────────────
            // Feature-flagged: false = Umbraco pipeline, true = custom SQL tables
            // SqlEventDataService is always registered so the migration service can use it
            services.AddScoped<SqlEventDataService>();
            services.AddScoped<IEventDataMigrationService, EventDataMigrationService>();

            var useCustomTables = _config.GetValue<bool>("EventDataStore:UseCustomTables");
            if (useCustomTables)
            {
                services.AddScoped<IEventDataService, SqlEventDataService>();
            }
            else
            {
                services.AddScoped<IEventDataService, UmbracoEventDataService>();
            }

            // Background task queue — offloads high-frequency write operations
            // (score updates, rankings, placements) off request threads during events.
            // Singleton queue + hosted service processes items serially to avoid DB lock contention.
            services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
            services.AddHostedService<QueuedHostedService>();

            // MVC and SignalR
            services.AddControllersWithViews();
            services.AddSignalR();
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // Exception handling and HTTPS
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseHttpsRedirection();

            // Forwarded headers — required when running behind nginx
            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                                   Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
                KnownProxies = { System.Net.IPAddress.Parse("127.0.0.1") }
            });

            // Static files and routing
            app.UseStaticFiles();
            app.UseRouting();

            // Umbraco & SignalR endpoints
            app.UseUmbraco()
                .WithMiddleware(u =>
                {
                    u.UseBackOffice();
                    u.UseWebsite();
                })
                .WithEndpoints(u =>
                {
                    u.UseInstallerEndpoints();
                    u.UseBackOfficeEndpoints();
                    u.UseWebsiteEndpoints();

                    // API controllers
                    u.EndpointRouteBuilder.MapControllers();

                    // Azure SignalR Hub
                    u.EndpointRouteBuilder.MapHub<DataHub>("/dataHub");
                });
        }
    }
}
