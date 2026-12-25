using System.Security.Cryptography;
using System.Text;
using BlazorUITestDesign.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BlazorUITestDesign.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.Section));
        services.AddSingleton<JwtSigningKey>();
        services.AddSingleton<JwtTokenService>();

        // "Bearer" is the only scheme, so it is the default: [Authorize] / RequireAuthorization() read the JWT.
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // The bearer options need the signing key, which is itself a service: configure them through DI.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>, JwtSigningKey>((jwt, auth, key) =>
            {
                jwt.MapInboundClaims = false; // keep "email"/"sub" as they are, not the long XML claim names
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = auth.Value.Issuer,
                    ValidAudience = auth.Value.Audience,
                    IssuerSigningKey = key.Key,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Email,
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.NewVersionedApi("Auth")
            .MapGroup("/api/v{version:apiVersion}/auth")
            .HasApiVersion(1.0)
            .WithTags("Auth");

        group.MapPost("/login", Login)
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Sign in with the demo user and get an access token (JWT)")
            .WithDescription("The user is Auth:DemoUser from user-secrets; there is no user table. " +
                             "Send the token as 'Authorization: Bearer <token>' (Swagger: Authorize button).")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static Results<Ok<LoginResponse>, ProblemHttpResult> Login(
        LoginRequest request, IOptionsSnapshot<AuthOptions> options, JwtTokenService tokens, ILoggerFactory loggers)
    {
        var log = loggers.CreateLogger(typeof(AuthEndpoints).FullName!);
        var user = options.Value.DemoUser;

        if (string.IsNullOrWhiteSpace(user.Email) || string.IsNullOrEmpty(user.Password))
            return TypedResults.Problem("Sign-in is not set up on the API: add Auth:DemoUser:Email and Auth:DemoUser:Password to user-secrets.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return TypedResults.Problem("Email and password are required.", statusCode: StatusCodes.Status400BadRequest);

        // Both checks always run, and the password compare takes the same time wherever the first difference is.
        var emailOk = string.Equals(request.Email.Trim(), user.Email.Trim(), StringComparison.OrdinalIgnoreCase);
        var passwordOk = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(request.Password), Encoding.UTF8.GetBytes(user.Password));
        if (!(emailOk & passwordOk))
        {
            log.LogWarning("Login failed for {Email}", request.Email.Trim());
            return TypedResults.Problem("Wrong email or password.", statusCode: StatusCodes.Status401Unauthorized);
        }

        log.LogInformation("Login OK for {Email}", user.Email);
        return TypedResults.Ok(tokens.Issue(user.Email.Trim()));
    }
}
