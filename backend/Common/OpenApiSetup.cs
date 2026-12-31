using System.Text.Json.Nodes;
using backend.Auth;
using backend.Challenges;
using backend.Evaluations;
using backend.JobOffers;
using backend.Notifications;
using backend.Organizations;
using backend.Students;
using backend.Submissions;
using backend.Support;
using backend.Teams;
using backend.Verification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace backend.Common;

/// <summary>
/// The OpenAPI document (D61): served at /openapi/v1.json with Swagger UI at /swagger, in development only. Endpoints
/// that need a signed-in account carry the JWT bearer scheme, so Swagger UI's Authorize button sends the access token.
/// Every endpoint has a summary (the XML comment on its action) and every request body an example (D112); ApiDocsTests
/// fails when one is missing.
/// </summary>
public static class OpenApiSetup
{
    public const string BearerScheme = "Bearer";

    public static IServiceCollection AddTalentBridgeOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<DocumentInfo>();
            options.AddOperationTransformer<BearerOnSecuredOperations>();
            options.AddOperationTransformer<RequestExamples>();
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
                "The live support hub is at /hubs/support (SignalR; the token goes in the access_token query parameter). " +
                "Every new password needs at least 8 characters with a capital letter, a small letter and a number; its letters are English, " +
                "it is not one of the most common passwords, and it does not contain the name or the email address of its owner.";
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

    /// <summary>
    /// An example for every request body, so "Try it out" starts from a valid one. Only invented people, and addresses that
    /// end in ".example", which nobody can own.
    /// </summary>
    private sealed class RequestExamples : IOpenApiOperationTransformer
    {
        private static readonly Dictionary<Type, string> Examples = new()
        {
            // Signing in and the own account
            [typeof(LoginRequest)] = """{"email":"rep@acme.example","password":"Your-Passw0rd"}""",
            [typeof(RegisterStudentRequest)] =
                """{"email":"lina.haddad@north.example.edu","password":"Your-Passw0rd","fullName":"Lina Haddad","organizationId":1,"emailProof":"<emailProof from /api/auth/email-code/confirm>","majorId":null}""",
            [typeof(EmailCodeRequest)] = """{"email":"lina.haddad@north.example.edu","universityId":1,"language":"en"}""",
            [typeof(ConfirmEmailCodeRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456"}""",
            [typeof(PasswordResetRequest)] = """{"email":"lina.haddad@north.example.edu","language":"en"}""",
            [typeof(RefreshRequest)] = """{"refreshToken":"<refreshToken from the sign-in>"}""",
            [typeof(ChangePasswordRequest)] = """{"currentPassword":"Your-Passw0rd","newPassword":"Your-New-Passw0rd","code":null}""",
            [typeof(ConfirmPasswordResetRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456","newPassword":"Your-New-Passw0rd"}""",
            [typeof(TwoFactorSetupRequest)] = """{"password":"Your-Passw0rd"}""",
            [typeof(TwoFactorCodeRequest)] = """{"code":"123456"}""",
            [typeof(TwoFactorVerifyRequest)] = """{"code":"123456","recoveryCode":null}""",
            [typeof(TwoFactorDisableRequest)] = """{"password":"Your-Passw0rd","code":"123456"}""",
            [typeof(TwoFactorResetRequest)] = """{"language":"en"}""",
            [typeof(ConfirmTwoFactorResetRequest)] = """{"attemptId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","code":"123456","language":"en"}""",
            [typeof(CancelTwoFactorResetRequest)] = """{"token":"<token from the link in the email>"}""",
            [typeof(ReadNotificationsRequest)] = """{"upToId":128}""",

            // Challenges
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
            [typeof(SetCategoriesRequest)] = """{"categoryIds":[1,4]}""",
            [typeof(ManualReviewRequest)] = """{"approve":false,"reasons":"The goals do not say what the students should build."}""",
            [typeof(AcceptCollaborationRequest)] = """{"revision":1}""",
            [typeof(DeclineCollaborationRequest)] = """{"revision":1,"reason":"The deadline falls into our exam weeks. A date in March would suit our students."}""",
            [typeof(CategoryRequest)] = """{"name":"Environmental Engineering"}""",

            // Students, teams and submissions
            [typeof(StudentSkillsRequest)] = """{"skills":["Python","Data analysis","Teamwork"]}""",
            [typeof(SetMajorRequest)] = """{"majorId":7}""",
            [typeof(CreateTeamRequest)] = """{"name":"Byte Me"}""",
            [typeof(RenameTeamRequest)] = """{"name":"Byte Us"}""",
            [typeof(InviteRequest)] = """{"email":"omar.nasser@north.example.edu"}""",
            [typeof(SubmitRequest)] = """{"teamId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","solutionUrl":"https://code.example/byte-me/inventory-dashboard"}""",
            [typeof(UpdateSubmissionRequest)] = """{"solutionUrl":"https://code.example/byte-me/inventory-dashboard/v1.1"}""",

            // Evaluations, rewards and job offers
            [typeof(EvaluateRequest)] = """{"score":85,"whatWorkedWell":"Clear dashboard and accurate figures.","whatToImprove":"Add tests for the export."}""",
            [typeof(RejectRequest)] = """{"feedback":"The export does not work with our file format yet."}""",
            [typeof(RejectionFeedbackRequest)] = """{"feedback":"The export does not work with our file format yet. The dashboard itself is clear."}""",
            [typeof(SelectWinnerRequest)] = """{"rewards":[{"type":"Cash","description":"First prize for the team","amount":500},{"type":"Internship","description":"Three months in our software team","amount":null}]}""",
            [typeof(RewardRequest)] = """{"type":"Cash","description":"First prize for the team","amount":500}""",
            [typeof(SendJobOfferRequest)] = """{"title":"Junior web developer","recipientEmails":["lina.haddad@north.example.edu"],"submissionId":12,"rewardId":null}""",
            [typeof(RespondJobOfferRequest)] = """{"accept":true}""",

            // Support
            [typeof(OpenThreadRequest)] = """{"subject":"Cannot edit our challenge","body":"The edit form says the deadline is invalid.","representativeId":null,"reportedStudentEmail":null,"collegeId":null,"universityWide":false}""",
            [typeof(SendMessageRequest)] = """{"body":"Thanks, that fixed it."}""",
            [typeof(AssignThreadRequest)] = """{"adminId":2}""",
            [typeof(MoveThreadRequest)] = """{"collegeId":3}""",

            // Organizations, their people, colleges and majors
            [typeof(CreateOrganizationRequest)] = """{"name":"North University","type":"University","city":"Amman","isPartner":true,"emailDomain":"north.example.edu"}""",
            [typeof(UpdateOrganizationRequest)] = """{"name":"North University","city":"Irbid","isPartner":true,"emailDomain":"north.example.edu"}""",
            [typeof(CreateRepresentativeRequest)] = """{"email":"rep@north.example.edu","password":"Your-Passw0rd","name":"Omar Saleh","isLead":false,"collegeId":1}""",
            [typeof(CreateEvaluatorRequest)] = """{"email":"evaluator@acme.example","password":"Your-Passw0rd","name":"Sara Khalil","collegeId":null}""",
            [typeof(RenameRepresentativeRequest)] = """{"name":"Omar Saleh"}""",
            [typeof(RenameEvaluatorRequest)] = """{"name":"Sara Khalil"}""",
            [typeof(SetRepresentativeCollegeRequest)] = """{"collegeId":1}""",
            [typeof(SetActiveRequest)] = """{"isActive":false}""",
            [typeof(AppointLeadRequest)] = """{"representativeId":5,"formerLeadCollegeId":1,"removeFormerLead":false}""",
            [typeof(CollegeNameRequest)] = """{"name":"College of Engineering"}""",
            [typeof(MajorRequest)] = """{"name":"Software Engineering","categoryId":2}""",
            [typeof(ChangeStudentMajorRequest)] = """{"majorId":7}""",
            [typeof(RequestMajorTransferRequest)] = """{"studentEmail":"lina.haddad@north.example.edu","toMajorId":9,"note":"She changes to Data Science this term."}""",
            [typeof(TransferNoteRequest)] = """{"note":"Please ask again when the term has ended."}""",

            // Admins and ID applications
            [typeof(CreateStaffRequest)] = """{"email":"huda.admin@talentbridge.example","password":"Your-Passw0rd","name":"Huda Karim","jobTitle":"Student support"}""",
            [typeof(UpdateStaffRequest)] = """{"name":"Huda Karim","jobTitle":"Head of student support"}""",
            [typeof(ReviewRequest)] = """{"approve":true,"note":null,"universityId":1,"majorId":7}""",
            // This one is a form; its picture is picked in "Try it out"
            [typeof(ApplyRequest)] =
                """{"Email":"yara.odeh@mail.example","EmailProof":"<emailProof from /api/auth/email-code/confirm>","Password":"Your-Passw0rd","FullName":"Yara Odeh","UniversityId":2,"NewUniversityName":"","MajorId":11,"Language":"en"}"""
        };

        public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
        {
            foreach (var parameter in context.Description.ActionDescriptor.Parameters)
                if (Examples.TryGetValue(parameter.ParameterType, out var example))
                    foreach (var body in operation.RequestBody?.Content?.Values ?? [])
                    {
                        body.Example = JsonNode.Parse(example);
                        // In a form, Swagger UI fills each field from the field's own example
                        foreach (var (name, value) in parameter.BindingInfo?.BindingSource == BindingSource.Form ? body.Example!.AsObject() : [])
                            if (body.Schema?.Properties?.TryGetValue(name, out var field) == true && field is OpenApiSchema own)
                                own.Examples = [value!.DeepClone()];
                    }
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
