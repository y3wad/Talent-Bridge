using System.Text.Json.Nodes;
using backend.Auth;
using backend.Challenges;
using backend.Evaluations;
using backend.Notifications;
using backend.Organizations;
using backend.Students;
using backend.Submissions;
using backend.Support;
using backend.Teams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace backend.Common;

/// <summary>
/// The OpenAPI document (D61): served at /openapi/v1.json with Swagger UI at /swagger, in development only. Endpoints
/// that need a signed-in account carry the JWT bearer scheme, so Swagger UI's Authorize button sends the access token.
/// </summary>
public static class OpenApiSetup
{
    public const string BearerScheme = "Bearer";

    public static IServiceCollection AddTalentBridgeOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<DocumentInfo>();
            options.AddOperationTransformer<BearerOnSecuredOperations>();
            options.AddSchemaTransformer<RequestExamples>();
        });

    /// <summary>Title, description and the bearer scheme.</summary>
    private sealed class DocumentInfo : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
        {
            document.Info.Title = "TalentBridge API";
            document.Info.Description =
                "Challenges, teams, submissions, evaluations, student verification and support for TalentBridge. " +
                "Sign in with POST /api/auth/login, then press Authorize and paste the access token. " +
                "The live support hub is at /hubs/support (SignalR; the token goes in the access_token query parameter).";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "The access token from POST /api/auth/login or /api/auth/refresh."
            };
            return Task.CompletedTask;
        }
    }

    /// <summary>Example bodies for the main requests, so "Try it out" starts from a valid one.</summary>
    private sealed class RequestExamples : IOpenApiSchemaTransformer
    {
        private static readonly Dictionary<Type, string> Examples = new()
        {
            [typeof(LoginRequest)] = """{"email":"rep@acme.example","password":"Your-Passw0rd"}""",
            [typeof(RegisterStudentRequest)] =
                """{"email":"lina.haddad@north.example.edu","password":"Your-Passw0rd","fullName":"Lina Haddad","organizationId":1,"emailProof":"<emailProof from /api/auth/email-code/confirm>","majorId":null}""",
            [typeof(EmailCodeRequest)] = """{"email":"lina.haddad@north.example.edu","universityId":1,"language":"en"}""",
            [typeof(ConfirmEmailCodeRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456"}""",
            [typeof(PasswordResetRequest)] = """{"email":"lina.haddad@north.example.edu","language":"en"}""",
            [typeof(ConfirmPasswordResetRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456","newPassword":"Your-New-Passw0rd"}""",
            [typeof(TwoFactorResetRequest)] = """{"language":"en"}""",
            [typeof(ConfirmTwoFactorResetRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456","language":"en"}""",
            [typeof(CancelTwoFactorResetRequest)] = """{"token":"<token from the link in the email>"}""",
            [typeof(ChallengeRequest)] = """
                {"title":"Inventory dashboard",
                 "description":"Build a web dashboard that shows the stock of our three warehouses in real time, warns the team when an item runs low, and lets managers export weekly reports. The current spreadsheets are updated by hand and often wrong, so the team needs one reliable place to see what is in stock and what to order.",
                 "goals":"Give warehouse managers one reliable view of stock levels so they can order on time and avoid shortages.",
                 "objectives":["Show live stock levels for each warehouse","Warn the team before an item runs out"],
                 "deliverables":["Working web dashboard","Source code with setup guide"],
                 "evaluationCriteria":["Accuracy of stock figures","Ease of use for managers"],
                 "visibility":"Public","targetUniversityId":null,"deadline":"2027-03-01T00:00:00Z",
                 "skills":["Web development","Databases"],"difficulty":null,"estimatedHours":40,
                 "minTeamSize":2,"maxTeamSize":4,"collegeId":null}
                """,
            [typeof(StudentSkillsRequest)] = """{"skills":["Python","Data analysis","Teamwork"]}""",
            [typeof(ReadNotificationsRequest)] = """{"upToId":128}""",
            [typeof(CreateTeamRequest)] = """{"name":"Byte Me"}""",
            [typeof(SubmitRequest)] = """{"teamId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","solutionUrl":"https://github.com/byte-me/inventory-dashboard"}""",
            [typeof(EvaluateRequest)] = """{"score":85,"whatWorkedWell":"Clear dashboard and accurate figures.","whatToImprove":"Add tests for the export."}""",
            [typeof(OpenThreadRequest)] = """{"subject":"Cannot edit our challenge","body":"The edit form says the deadline is invalid.","representativeId":null,"reportedStudentEmail":null,"collegeId":null,"universityWide":false}""",
            [typeof(SendMessageRequest)] = """{"body":"Thanks, that fixed it."}""",
            [typeof(CreateOrganizationRequest)] = """{"name":"North University","type":"University","city":"Amman","isPartner":true,"emailDomain":"north.example.edu"}""",
            [typeof(CreateRepresentativeRequest)] = """{"email":"rep@north.example.edu","password":"Your-Passw0rd","name":"Omar Saleh","isLead":false,"collegeId":1}""",
            [typeof(CreateEvaluatorRequest)] = """{"email":"evaluator@acme.example","password":"Your-Passw0rd","name":"Sara Khalil","collegeId":null}"""
        };

        public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
        {
            if (Examples.TryGetValue(context.JsonTypeInfo.Type, out var example))
                (schema.Examples ??= []).Add(JsonNode.Parse(example)!);
            return Task.CompletedTask;
        }
    }

    /// <summary>Endpoints with [Authorize] (and no [AllowAnonymous]) need the bearer token and can answer 401 or 403.</summary>
    private sealed class BearerOnSecuredOperations : IOpenApiOperationTransformer
    {
        public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any())
                return Task.CompletedTask;

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
            });
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Not signed in, or the account is disabled." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "The account's role may not do this." });
            return Task.CompletedTask;
        }
    }
}
