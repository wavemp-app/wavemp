using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Subsonic.Extensions;
using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Areas.Subsonic;
using WaveMP.Service.Dtos;
using WaveMP.Service.Filters;
using WaveMP.Service.Hubs;
using WaveMP.Service.Keys;
using WaveMP.Service.Logs;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Problems;
using WaveMP.Service.Proxies;
using WaveMP.Service.RateLimits;
using WaveMP.Service.Signatures;
using WaveMP.Service.Tokens;
using WaveMP.Service.Validators;
using IPNetwork = System.Net.IPNetwork;

namespace WaveMP.Service.Extensions;

public static class ServiceCollectionExtensions
{
    private const string DtoSuffix = "Dto";
    private const string PageSuffix = "Page";

    // Schemas of all Problem Details types of the document.
    private static readonly string[] _problemSchemaIds =
    [
        nameof(ProblemDetails),
        RemoveDtoSuffix(nameof(ValidationProblemDto))!,
        RemoveDtoSuffix(nameof(ThemeProblemDto))!,
    ];

    /// <summary>
    /// Configures JSON for minimal APIs and controllers alike: numbers are only read as JSON numbers (so the OpenAPI
    /// document describes them as plain integers) and enums are only read and written as strings, like the OpenAPI
    /// document describes them. Enum DTOs declare <see cref="Converters.StrictStringEnumConverter{TEnum}"/> themselves;
    /// the global converter covers every other enum.
    /// </summary>
    /// <remarks>
    /// Request bodies of the controllers ignore the C# keyword <c>required</c>: a missing member stays at its default
    /// and its data annotation (<c>[Required]</c>) reports it as <c>required</c> under its own field. The serializer
    /// would only reject the body as a whole. The OpenAPI document still describes these members as required.
    /// </remarks>
    public static IServiceCollection AddWaveMpJson(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options => ConfigureSerializer(options.SerializerOptions));
        services.Configure<JsonOptions>(options =>
        {
            ConfigureSerializer(options.JsonSerializerOptions);
            options.JsonSerializerOptions.TypeInfoResolver =
                (options.JsonSerializerOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
                .WithAddedModifier(LeaveRequiredMembersToValidation);
        });
        return services;
    }

    /// <summary>
    /// Registers the controllers. Validation errors are written as <see cref="ValidationProblemDto"/>: every error has
    /// a machine-readable <see cref="ValidationErrorCodeDto"/> instead of a text, and its field is the JSON name of the
    /// member, e.g. <c>name</c> instead of the C# property <c>Name</c>, so clients can assign every error to its field.
    /// </summary>
    public static IServiceCollection AddWaveMpControllers(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
                // Before the provider of the framework, which then skips the data annotations.
                options.ModelValidatorProviders.Insert(0, new CodedModelValidatorProvider());
                ValidationProblems.UseCodes(options.ModelBindingMessageProvider);
                options.Filters.Add<ValidationProblemResultFilter>();
            })
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ValidationProblems.CreateResponse);
        return services;
    }

    /// <summary>
    /// Registers Problem Details (RFC 9457). Every Problem Details response carries a machine-readable
    /// <see cref="ProblemCodeDto"/> in its member <c>code</c>, by default derived from the status code. Expected
    /// exceptions are answered by their handlers (see <see cref="UserNotFoundExceptionHandler"/> and
    /// <see cref="BadHttpRequestExceptionHandler"/>), all others with 500.
    /// </summary>
    public static IServiceCollection AddWaveMpProblemDetails(this IServiceCollection services)
    {
        services.AddExceptionHandler<UserNotFoundExceptionHandler>();
        services.AddExceptionHandler<BadHttpRequestExceptionHandler>();
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            IDictionary<string, object?> extensions = context.ProblemDetails.Extensions;
            if (!extensions.ContainsKey(ProblemCodes.ExtensionName))
            {
                int statusCode = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
                extensions[ProblemCodes.ExtensionName] = ProblemCodes.ForStatusCode(statusCode);
            }
        });

        return services;
    }

    /// <summary>
    /// Registers the rate limits per profile (see <see cref="RateLimitPolicies"/>): each profile, told apart by the
    /// subject of its session or API key, has its own count per policy, and a request over the limit is answered by
    /// <see cref="RateLimitRejection"/>. The limiter runs after the authorization, so only signed-in profiles are
    /// counted.
    /// </summary>
    public static IServiceCollection AddWaveMpRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(RateLimitPolicies.MediaServerConnections, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.User.FindFirstValue(WaveMpClaimTypes.Subject) ?? string.Empty,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = RateLimitPolicies.MediaServerConnectionsPerWindow,
                        Window = RateLimitPolicies.Window,
                        QueueLimit = 0,
                    }));
            options.AddPolicy(RateLimitPolicies.ServicePlaylistPreviews, context =>
                RateLimitPartition.GetConcurrencyLimiter(
                    context.User.FindFirstValue(WaveMpClaimTypes.Subject) ?? string.Empty,
                    _ => new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 }));
            options.OnRejected = RateLimitRejection.WriteAsync;
        });

        return services;
    }

    /// <summary>
    /// Registers the reverse proxies in front of WaveMP (<see cref="ReverseProxyOptions"/>, validated when the options
    /// are first resolved): a request from a trusted proxy takes the address of its client from
    /// <c>X-Forwarded-For</c>, through a chain of trusted proxies as well; every other request keeps the address it
    /// came from. Only the address is taken over, not the scheme or the host, so the addresses the server builds stay
    /// as they are. The address tells the clients apart, e.g. for the limit of wrong API keys
    /// (<see cref="ApiKeyFailureLimiter"/>).
    /// </summary>
    public static IServiceCollection AddWaveMpReverseProxy(this IServiceCollection services)
    {
        services.AddOptions<ReverseProxyOptions>()
            .BindConfiguration(ReverseProxyOptions.SectionName)
            .Validate(
                options => TrustedProxyNetworks.TryParse(options.TrustedProxies, out _),
                TrustedProxyNetworks.InvalidMessage);
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ReverseProxyOptions>>((options, proxies) =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
                // Every trusted proxy of a chain hands on the address it got; the first one that is not trusted is
                // the client, so addresses a client wrote into the header itself are never taken over.
                options.ForwardLimit = null;
                if (TrustedProxyNetworks.TryParse(proxies.Value.TrustedProxies, out IReadOnlyList<IPNetwork>? trusted))
                {
                    foreach (IPNetwork network in trusted)
                    {
                        options.KnownIPNetworks.Add(network);
                    }
                }
            });
        return services;
    }

    /// <summary>
    /// Registers the token-based authentication: every request with a valid session token (JWT, see
    /// <see cref="JwtTokenIssuer"/>) is authenticated while its session is active, and every request with a personal
    /// API key in the header <see cref="ApiKeyDefaults.HeaderName"/> (see <see cref="ApiKeyAuthenticationHandler"/>)
    /// while the key is not revoked, limited to the permissions of the key on every endpoint of the controllers
    /// (<see cref="ApiKeyPermissionRequirement"/>). The policy <see cref="AuthorizationPolicies.Admin"/> is for admin
    /// endpoints and the policy <see cref="AuthorizationPolicies.Media"/> for media endpoints, which also accept signed
    /// media URLs (see <see cref="MediaSignatureAuthenticationHandler"/>), together with the CORS policy of these
    /// endpoints. The signing key is loaded on start by <see cref="SigningKeyStore.InitializeAsync"/>. Wrong API keys
    /// are limited per client (see <see cref="ApiKeyFailureLimiter"/> and <see cref="ApiKeyFailureLimitMiddleware"/>).
    /// </summary>
    public static IServiceCollection AddWaveMpAuthentication(this IServiceCollection services)
    {
        services.AddSingleton<SigningKeyStore>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services.AddScoped<SessionPrincipalValidator>();
        services.AddScoped<MediaUrlFactory>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ApiKeyFailureLimiter>();
        services.AddHostedService<ApiKeyFailureSummary>();

        services.AddAuthentication(ApiKeyDefaults.SelectorScheme)
            .AddPolicyScheme(
                ApiKeyDefaults.SelectorScheme,
                displayName: null,
                options => options.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(ApiKeyDefaults.HeaderName)
                        ? ApiKeyDefaults.AuthenticationScheme
                        : JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddJwtBearer(DeviceHubDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                ApiKeyDefaults.AuthenticationScheme,
                configureOptions: null)
            .AddScheme<AuthenticationSchemeOptions, MediaSignatureAuthenticationHandler>(
                MediaSignatureDefaults.AuthenticationScheme,
                configureOptions: null);
        // Session tokens are only read from the header Authorization, never from a query string.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<SigningKeyStore>((options, keys) => ConfigureJwtBearer(
                options,
                keys,
                TokenDefaults.Audience,
                TimeSpan.FromMinutes(1)));
        // Tickets of the real-time connection of the devices: only on its path, from the query parameter (browsers
        // cannot send headers on WebSockets and Server-Sent Events) or the header. Their own audience keeps them out
        // of every other endpoint, and the audience of the session tokens keeps those out of the query string.
        services.AddOptions<JwtBearerOptions>(DeviceHubDefaults.AuthenticationScheme)
            .Configure<SigningKeyStore>((options, keys) =>
            {
                ConfigureJwtBearer(
                    options,
                    keys,
                    TokenDefaults.DeviceHubAudience,
                    TokenDefaults.DeviceHubTicketClockSkew);
                options.Events.OnMessageReceived = ReadDeviceHubTicket;
            });

        // Every endpoint of the controllers has the default policy (see WaveMpApplication), so requests with an API
        // key are limited to the permissions of the key everywhere.
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(ApiKeyPermissionRequirement.Instance)
                .Build())
            .AddPolicy(AuthorizationPolicies.Admin, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(AuthorizationPolicies.ImportFiles, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(WaveMpClaimTypes.Permission, nameof(ProfilePermission.ImportFiles)))
            .AddPolicy(AuthorizationPolicies.Media, policy => policy
                .AddAuthenticationSchemes(
                    JwtBearerDefaults.AuthenticationScheme,
                    ApiKeyDefaults.AuthenticationScheme,
                    MediaSignatureDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(ApiKeyPermissionRequirement.Instance))
            .AddPolicy(AuthorizationPolicies.DeviceHub, policy => policy
                .AddAuthenticationSchemes(
                    JwtBearerDefaults.AuthenticationScheme,
                    DeviceHubDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        // Casting devices load HLS streams and covers from the origin of their receiver (see SignedMediaAttribute).
        services.AddCors(options => options.AddPolicy(MediaSignatureDefaults.CorsPolicy, policy => policy
            .AllowAnyOrigin()
            .WithMethods(HttpMethods.Get, HttpMethods.Head)
            .WithHeaders(HeaderNames.Range)
            .WithExposedHeaders(
                HeaderNames.AcceptRanges,
                HeaderNames.ContentLength,
                HeaderNames.ContentRange,
                HeaderNames.ContentType)));

        return services;
    }

    /// <summary>
    /// Registers the real-time connection of the devices (<see cref="DeviceHub"/>, asyncapi.yaml): ASP.NET Core
    /// SignalR with the JSON protocol and the same strict JSON as the API (numbers only as JSON numbers, enums only as
    /// strings), messages of clients up to <see cref="DeviceHubDefaults.MaximumReceiveMessageSize"/>, one call of a
    /// connection at a time, no details of errors for clients, calls whose connection closes end without an error
    /// (<see cref="DeviceHubAbortFilter"/>), the check of the session before every call
    /// (<see cref="DeviceHubSessionFilter"/>), the notifiers of the coordinator of the devices and of the imports, and
    /// the sweep that closes the connections of ended sessions (<see cref="DeviceHubSweeper"/>). Needs
    /// <c>AddWaveMpDevices</c>. The request log of the host never logs the query strings that carry the tickets (see
    /// <see cref="RequestUrlLogFilter"/>).
    /// </summary>
    public static IServiceCollection AddWaveMpDeviceHub(this IServiceCollection services)
    {
        services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = DeviceHubDefaults.MaximumReceiveMessageSize;
                options.MaximumParallelInvocationsPerClient = 1;
                options.EnableDetailedErrors = false;
                options.KeepAliveInterval = DeviceHubDefaults.KeepAliveInterval;
                options.ClientTimeoutInterval = DeviceHubDefaults.ClientTimeoutInterval;
            })
            .AddJsonProtocol(options => ConfigureSerializer(options.PayloadSerializerOptions))
            .AddHubOptions<DeviceHub>(options =>
            {
                // The first filter wraps the others.
                options.AddFilter<DeviceHubAbortFilter>();
                options.AddFilter<DeviceHubSessionFilter>();
            });
        services.AddSingleton<DeviceHubAbortFilter>();
        services.AddSingleton<DeviceHubSessionFilter>();
        services.AddSingleton<DeviceHubConnections>();
        services.AddSingleton<DeviceHubSessionCloser>();
        services.Replace(ServiceDescriptor.Singleton<IDeviceNotifier, DeviceHubNotifier>());
        services.Replace(ServiceDescriptor.Singleton<IImportNotifier, DeviceHubImportNotifier>());
        services.AddHostedService<DeviceHubSweeper>();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IPostConfigureOptions<LoggerFilterOptions>, RequestUrlLogFilter>());

        return services;
    }

    /// <summary>
    /// Registers the Subsonic API for Subsonic apps (see <see cref="Areas.Subsonic.Controllers.SubsonicController"/>)
    /// with its CORS policy <see cref="SubsonicDefaults.CorsPolicy"/>: web-based Subsonic apps call it from their own
    /// origin and sign in with parameters, not with cookies.
    /// </summary>
    public static IServiceCollection AddWaveMpSubsonicApi(this IServiceCollection services)
    {
        services.AddWaveMpSubsonic();
        services.AddCors(options => options.AddPolicy(SubsonicDefaults.CorsPolicy, policy => policy
            .AllowAnyOrigin()
            .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Head)
            .AllowAnyHeader()
            .WithExposedHeaders(
                HeaderNames.AcceptRanges,
                HeaderNames.ContentLength,
                HeaderNames.ContentRange,
                HeaderNames.ContentType)));
        return services;
    }

    /// <summary>
    /// Registers ASP.NET Core Data Protection (used by the authentication of the framework and for secrets that must
    /// survive a restart) with its keys in the folder <c>keys</c> of the data folder, see
    /// <see cref="DataProtectionKeys"/>. The keys are stored unencrypted on purpose (<see cref="NullXmlEncryptor"/>):
    /// Linux has no key protection of the operating system like DPAPI on Windows, and a certificate to encrypt them
    /// would have to lie next to them. Without a home folder of the user that runs WaveMP, the defaults of the
    /// framework would keep the keys in memory only and warn at every start. The folder is prepared on start by
    /// <see cref="DataProtectionKeys.PrepareFolder"/>.
    /// </summary>
    public static IServiceCollection AddWaveMpDataProtection(this IServiceCollection services)
    {
        services.AddDataProtection()
            .SetApplicationName(DataProtectionKeys.ApplicationName);
        // Like PersistKeysToFileSystem, but with the data folder from the configuration of the host, which the
        // integration tests only set when the host is built.
        services.AddOptions<KeyManagementOptions>()
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
            {
                string folder = DataProtectionKeys.ResolveFolder(
                    configuration,
                    provider.GetService<IHostEnvironment>());
                options.XmlRepository = new FileSystemXmlRepository(
                    new DirectoryInfo(folder),
                    provider.GetRequiredService<ILoggerFactory>());
                options.XmlEncryptor = new NullXmlEncryptor(provider);
            });
        // The null encryptor warns that it does not encrypt every time it stores a key. That is the decision above,
        // so only its errors are logged. Its category logs nothing else, unlike the key manager, whose other
        // warnings stay.
        services.AddLogging(logging => logging.AddFilter(typeof(NullXmlEncryptor).FullName, LogLevel.Error));

        return services;
    }

    /// <summary>
    /// Registers the OpenAPI document <c>v1</c>, served at <c>/openapi/v1.json</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options =>
        {
            // Clients see "Health" instead of "HealthDto" and "ProfilePage" for a PageDto of profiles.
            options.CreateSchemaReferenceId = CreateSchemaReferenceId;

            // Corrects the request bodies, which the XML comment generator describes with the last parameter.
            options.AddOperationTransformer(
                new RequestBodyDescriptionTransformer(XmlDocumentation.Load(typeof(Program).Assembly)));
            // Wrapped XML comment lines become spaces, so the document is the same on every build platform.
            options.AddOperationTransformer<XmlCommentLineBreakTransformer>();
            options.AddSchemaTransformer<XmlCommentLineBreakTransformer>();
            options.AddSchemaTransformer<StringEnumSchemaTransformer>();
            options.AddDocumentTransformer(AddProblemCodeAsync);
            options.AddDocumentTransformer<BinaryContentSchemaTransformer>();
            options.AddOperationTransformer<BinaryRequestBodyTransformer>();
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddDocumentTransformer<ApiKeySecuritySchemeTransformer>();
            options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
            options.AddDocumentTransformer<MediaSignatureSecuritySchemeTransformer>();
            // After the bearer requirement, which it replaces with the alternatives of media endpoints.
            options.AddOperationTransformer<SignedMediaUrlTransformer>();
            options.AddOperationTransformer<LocationHeaderTransformer>();
            options.AddOperationTransformer<RetryAfterHeaderTransformer>();

            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "WaveMP API";
                document.Info.Version = "v1";
                document.Info.Description = "REST API of WaveMP, a nostalgic media player.";
                return Task.CompletedTask;
            });
        });

        return services;
    }

    private static void ConfigureJwtBearer(
        JwtBearerOptions options,
        SigningKeyStore keys,
        string audience,
        TimeSpan clockSkew)
    {
        // Keeps the claim names of the token (sub, sid) instead of mapping them to long URIs.
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = TokenDefaults.Issuer,
            ValidAudience = audience,
            ValidAlgorithms = [TokenDefaults.Algorithm],
            IssuerSigningKeyResolver = (_, _, _, _) => [keys.Key],
            NameClaimType = WaveMpClaimTypes.Subject,
            RoleClaimType = WaveMpClaimTypes.Role,
            ClockSkew = clockSkew,
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context => context.HttpContext.RequestServices
                .GetRequiredService<SessionPrincipalValidator>()
                .ValidateAsync(context),
        };
    }

    /// <summary>
    /// Takes a ticket of the real-time connection of the devices from the query parameter <c>access_token</c>; without
    /// it, the handler reads the header Authorization. Requests to other paths are not authenticated by this scheme.
    /// </summary>
    private static Task ReadDeviceHubTicket(MessageReceivedContext context)
    {
        HttpRequest request = context.HttpContext.Request;
        if (!request.Path.StartsWithSegments(DeviceHubDefaults.Path, StringComparison.OrdinalIgnoreCase))
        {
            context.NoResult();
        }
        else if (request.Query[DeviceHubDefaults.AccessTokenQueryParameter] is [{ Length: > 0 } ticket])
        {
            context.Token = ticket;
        }

        return Task.CompletedTask;
    }

    private static void ConfigureSerializer(JsonSerializerOptions options)
    {
        options.NumberHandling = JsonNumberHandling.Strict;
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    }

    private static void LeaveRequiredMembersToValidation(JsonTypeInfo typeInfo)
    {
        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            property.IsRequired = false;
        }
    }

    private static string? CreateSchemaReferenceId(JsonTypeInfo typeInfo)
    {
        Type type = typeInfo.Type;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PageDto<>))
        {
            return RemoveDtoSuffix(type.GetGenericArguments()[0].Name) + PageSuffix;
        }

        return RemoveDtoSuffix(OpenApiOptions.CreateDefaultSchemaReferenceId(typeInfo));
    }

    private static string? RemoveDtoSuffix(string? id)
    {
        return id is not null && id.EndsWith(DtoSuffix, StringComparison.Ordinal) && id.Length > DtoSuffix.Length
            ? id[..^DtoSuffix.Length]
            : id;
    }

    /// <summary>
    /// Adds the required member <c>code</c> to the Problem Details schemas, referencing the named enum schema of
    /// <see cref="ProblemCodeDto"/>. Runs on the finished document, so the reference is kept as <c>$ref</c>.
    /// </summary>
    private static async Task AddProblemCodeAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        IDictionary<string, IOpenApiSchema>? schemas = document.Components?.Schemas;
        if (schemas is null)
        {
            return;
        }

        OpenApiSchema[] problemSchemas = [.. _problemSchemaIds
            .Select(id => schemas.TryGetValue(id, out IOpenApiSchema? schema) ? schema : null)
            .OfType<OpenApiSchema>()];
        if (problemSchemas.Length == 0)
        {
            return;
        }

        string codeSchemaId = RemoveDtoSuffix(nameof(ProblemCodeDto))!;
        if (!schemas.ContainsKey(codeSchemaId))
        {
            OpenApiSchema codeSchema = await context.GetOrCreateSchemaAsync(
                typeof(ProblemCodeDto),
                cancellationToken: cancellationToken);
            document.AddComponent(codeSchemaId, codeSchema);
        }

        foreach (OpenApiSchema schema in problemSchemas)
        {
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties[ProblemCodes.ExtensionName] = new OpenApiSchemaReference(codeSchemaId, document);
            schema.Required ??= new HashSet<string>();
            schema.Required.Add(ProblemCodes.ExtensionName);
        }
    }
}
