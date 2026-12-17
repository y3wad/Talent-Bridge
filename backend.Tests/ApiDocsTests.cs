using backend.Tests.Infrastructure;

namespace backend.Tests;

/// <summary>The OpenAPI document and Swagger UI are served in development only (D61).</summary>
public class ApiDocsTests(ApiFactory api) : ApiTest(api)
{
    [Fact]
    public async Task The_API_documents_are_not_served_outside_development()
    {
        Expect(await Get("/openapi/v1.json"), 404);
        Expect(await Get("/swagger/index.html"), 404);
    }
}
