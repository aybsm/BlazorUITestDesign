using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;

namespace BlazorUITestDesign.Api.Infrastructure;

/// <summary>
/// Tells the OpenAPI document that the API uses bearer tokens, so Swagger UI shows the Authorize button and
/// a padlock on the endpoints that need a token (and none on the login endpoint).
/// </summary>
public static class OpenApiBearer
{
    private const string SchemeId = "Bearer";

    public static OpenApiOptions AddBearerSecurity(this OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, context, ct) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes[SchemeId] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Paste the accessToken from POST /api/v1/auth/login (without the word Bearer).",
            };
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, ct) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            var needsToken = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
            if (needsToken)
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = SchemeId } }] = [],
                });
                operation.Responses.TryAdd("401", new OpenApiResponse { Description = "No token, or the token is expired or invalid." });
            }
            return Task.CompletedTask;
        });

        return options;
    }
}
