using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace EventTicket.Web;

public static class OpenApiExtensions
{
    private const string SchemeName = JwtBearerDefaults.AuthenticationScheme;

    /// <summary>Describes the API, including which endpoints need a JWT.</summary>
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "EventTicket API";
                document.Info.Description =
                    "Browse events, buy tickets and check them in. Prices are in AZN and times in Azerbaijan time (UTC+4).";

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "The accessToken returned by POST /api/auth/login."
                };
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                // MVC also lists text/plain and text/json, but the API only answers with JSON,
                // and with application/problem+json for errors.
                foreach (var (statusCode, response) in operation.Responses ?? [])
                {
                    response.Content?.Remove("text/plain");
                    response.Content?.Remove("text/json");

                    if (statusCode.StartsWith('4') && response.Content?.Remove("application/json", out var problem) == true)
                    {
                        response.Content["application/problem+json"] = problem;
                    }
                }

                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security =
                    [
                        new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = []
                        }
                    ];
                }

                return Task.CompletedTask;
            });
        });

    /// <summary>Serves the OpenAPI document at /openapi/v1.json and the Scalar page at /scalar.</summary>
    public static void MapApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi();
        app.MapScalarApiReference(options => options
            .WithTitle("EventTicket API")
            .AddPreferredSecuritySchemes(SchemeName)
            // These features use Scalar's own servers.
            .DisableAgent()
            .DisableMcp()
            .DisableTelemetry()
            .HideDeveloperTools()
            .HideClientButton());
    }
}
