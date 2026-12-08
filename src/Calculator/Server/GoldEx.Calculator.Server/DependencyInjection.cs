using AspNetCore.DataProtection.SqlServer;
using GoldEx.Calculator.Server.Services;
using GoldEx.Client.Components;
using GoldEx.Client.Components.Services;
using GoldEx.Sdk.Common.Authorization;
using GoldEx.Sdk.Common.DependencyInjections.Extensions;
using GoldEx.Sdk.Server.Api.Identity;
using GoldEx.Sdk.Server.Application.Extensions;
using GoldEx.Sdk.Server.Application.Models;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Infrastructure;
using Mapster;
using MapsterMapper;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using VHDLicenseManager;

namespace GoldEx.Calculator.Server;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddServer(IConfiguration configuration)
        {
            services.InitializeDefaultCulture()
                .AddControllers(configuration)
                .AddComponents()
                .AddStorage(configuration)
                .AddDataProtectionStore(configuration)
                .AddLicense()
                .AddAuth(configuration)
                .AddServices()
                .AddSwagger()
                .AddMapster();

            return services;
        }

        internal IServiceCollection AddControllers(IConfiguration configuration)
        {
            services
                .AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                });

            return services;
        }

        internal IServiceCollection AddServices()
        {
            services.AddDistributedMemoryCache();
            services.AddMemoryCache();
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });
            services.AddUserContext();

            services.DiscoverServices();

            return services;
        }

        internal IServiceCollection AddSwagger()
        {
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen();

            return services;
        }

        internal IServiceCollection AddMapster()
        {
            var globalSettings = TypeAdapterConfig.GlobalSettings;

            globalSettings.Scan(Assembly.GetExecutingAssembly());
            services.AddSingleton(globalSettings);
            services.AddScoped<IMapper, ServiceMapper>();

            return services;
        }

        internal IServiceCollection AddComponents()
        {
            // BaseLayout renders ResponsiveDialogHost during server-side prerendering.
            // Calculator WASM registers this via AddClientComponents, but the server
            // also needs its own scoped registration for the initial render.
            services.AddScoped<ResponsiveDialogService>();

            services
                .AddRazorComponents()
                .AddInteractiveServerComponents()
                .AddInteractiveWebAssemblyComponents();

            return services;
        }

        internal IServiceCollection AddStorage(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("GoldEx");

            if (string.IsNullOrEmpty(connectionString))
                throw new Exception("GoldEx connection string is not available");

            services.AddSqlServer<GoldExDbContext>(connectionString, options =>
                {
                    options.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                    options.CommandTimeout(1800);
                },
                dbContextOptions =>
                {
                    dbContextOptions.ConfigureWarnings(w =>
                        w.Ignore(SqlServerEventId.SavepointsDisabledBecauseOfMARS));
                });

            return services;
        }

        internal IServiceCollection AddAuth(IConfiguration configuration)
        {
            services.AddSingleton<IAuthorizationPolicyProvider, AuthorizationPolicyProvider>();
            services.AddCascadingAuthenticationState();

            services.AddIdentity<AppUser, AppRole>(options => options.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
                .AddEntityFrameworkStores<GoldExDbContext>()
                .AddDefaultTokenProviders()
                .AddSignInManager<GoldExSignInManager<AppUser>>();

            services.ConfigureApplicationCookie(config =>
            {
                config.ExpireTimeSpan = TimeSpan.FromDays(90);
                config.SlidingExpiration = true;
                config.Cookie.Name = "KaratAuthCookie";
                config.LoginPath = "/Account/Login";
                config.AccessDeniedPath = "/Account/Login";

                var defaultEvents = config.Events;

                config.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = ctx =>
                    {
                        if (ctx.Request.Path.StartsWithSegments("/api"))
                        {
                            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            return Task.CompletedTask;
                        }
                        return defaultEvents.OnRedirectToLogin(ctx);
                    },
                    OnRedirectToAccessDenied = ctx =>
                    {
                        if (ctx.Request.Path.StartsWithSegments("/api"))
                        {
                            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                            return Task.CompletedTask;
                        }
                        return defaultEvents.OnRedirectToAccessDenied(ctx);
                    }
                };
            });

            services.Configure<IdentityOptions>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 4;
                options.Password.RequiredUniqueChars = 1;

                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.MaxFailedAccessAttempts = 10;
                options.Lockout.AllowedForNewUsers = true;

                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                options.User.RequireUniqueEmail = false;
            });

            services.ConfigureOptions<ConfigureSecurityStampOptions>();

            return services;
        }

        internal IServiceCollection AddDataProtectionStore(IConfiguration configuration)
        {
            services.AddDataProtection()
                .PersistKeysToSqlServer(connectionString: configuration.GetConnectionString("GoldEx"),
                    schema: "dbo",
                    table: "DataProtectionKeys")
                .SetApplicationName("GoldExSuite");

            return services;
        }

        internal IServiceCollection AddLicense()
        {
            services.AddSingleton<License>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var url = config["License:BaseUrl"];
                return new License(url);
            });

            services.AddSingleton<ProductLicense>();

            return services;
        }
    }
}