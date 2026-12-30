using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using backend.Pictures;
using backend.Tests.Infrastructure;
using backend.Verification;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace backend.Tests;

/// <summary>
/// The OpenAPI document and Swagger UI are served in development only (D61). In the document every endpoint has a summary
/// and every request body an example that the API accepts (D112).
/// </summary>
public class ApiDocsTests(ApiFactory api) : ApiTest(api)
{
    [Fact]
    public async Task The_API_documents_are_not_served_outside_development()
    {
        Expect(await Get("/openapi/v1.json"), 404);
        Expect(await Get("/swagger/index.html"), 404);
    }

    [Fact]
    public async Task Every_endpoint_has_a_summary()
    {
        var operations = Operations(await DocumentAsync()).ToList();
        Assert.True(operations.Count > 100, $"Only {operations.Count} endpoints were found.");

        var missing = operations.Where(o => string.IsNullOrWhiteSpace((string?)o.Operation["summary"])).Select(o => o.Name).ToList();

        Assert.True(missing.Count == 0, "These endpoints have no <summary> on their action: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task Every_request_body_has_an_example()
    {
        var document = await DocumentAsync();
        var bodies = Bodies(document).ToList();
        Assert.True(bodies.Count > 60, $"Only {bodies.Count} request bodies were found.");

        // The upload of a photo has nothing but the picture, which is picked in the page
        var missing = bodies.Where(b => b.Example is null).Select(b => b.Name).Distinct().Except(["PUT /api/account/pictures/{kind}"]).ToList();

        Assert.True(missing.Count == 0, "Add an example for these request bodies in backend/Common/OpenApiSetup.cs: " + string.Join(", ", missing));
    }

    /// <summary>Swagger UI fills a form from the example of each field, not from the one of the whole form.</summary>
    [Fact]
    public async Task Each_field_of_a_form_has_its_own_example()
    {
        var forms = from operation in Operations(await DocumentAsync())
                    let form = operation.Operation["requestBody"]?["content"]?["multipart/form-data"]
                    where form is not null
                    from field in form["schema"]!["properties"]!.AsObject()
                    where field.Key is not (nameof(ApplyRequest.Proof) or nameof(PictureUploadRequest.Picture)) // picked in the page
                    select (Name: $"{operation.Name}: {field.Key}", Example: field.Value!["examples"]?[0]);

        Assert.NotEmpty(forms);
        Assert.All(forms, field => Assert.True(field.Example is not null, field.Name));
    }

    /// <summary>An example that the API refuses would only confuse: each one is read and checked as the API does it.</summary>
    [Fact]
    public async Task Every_example_is_a_body_that_the_API_accepts()
    {
        var types = Api.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items.SelectMany(g => g.Items)
            .ToDictionary(d => $"{d.HttpMethod} /{Regex.Replace(d.RelativePath!, ":[^}]+", "")}", BodyType);
        var json = new JsonSerializerOptions(Api.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // a name that the API does not know
        };
        var validator = Api.Services.GetRequiredService<IObjectModelValidator>();
        var wrong = new List<string>();
        foreach (var (name, example) in Bodies(await DocumentAsync()).Where(b => b.Example is not null).DistinctBy(b => b.Name))
        {
            var type = types[name]!;
            var values = example!.AsObject();
            var form = type.GetProperties().Where(p => p.PropertyType == typeof(IFormFile)).Select(p => p.Name).ToList(); // the picture is picked in the page
            var absent = type.GetProperties().Select(p => p.Name).Except(form).Except(values.Select(v => v.Key), StringComparer.OrdinalIgnoreCase).ToList();
            if (absent.Count > 0)
                wrong.Add($"{name}: the example leaves out {string.Join(", ", absent)}");
            try
            {
                var body = values.Deserialize(type, json)!;
                var action = new ActionContext(new DefaultHttpContext { RequestServices = Api.Services }, new RouteData(), new ActionDescriptor());
                validator.Validate(action, null, "", body);
                wrong.AddRange(action.ModelState.Where(s => s.Value!.ValidationState == ModelValidationState.Invalid && !form.Contains(s.Key))
                    .Select(s => $"{name}: {s.Key}: {s.Value!.Errors[0].ErrorMessage}"));
            }
            catch (JsonException ex)
            {
                wrong.Add($"{name}: {ex.Message}");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>Nobody can own an address that ends in ".example" (RFC 2606), so no example is about a real person or site.</summary>
    [Fact]
    public async Task The_examples_name_no_real_address()
    {
        var texts = string.Join("\n", Bodies(await DocumentAsync()).Where(b => b.Example is not null).Select(b => b.Example!.ToJsonString()));

        var hosts = Regex.Matches(texts, """(?:@|https?://)(?<host>[\w.-]+)""").Select(m => m.Groups["host"].Value).Distinct().ToList();

        Assert.NotEmpty(hosts);
        Assert.All(hosts, host => Assert.EndsWith(".example", host.Replace(".example.edu", ".example")));
    }

    private static Type? BodyType(ApiDescription action) =>
        action.ActionDescriptor.Parameters.FirstOrDefault(p => p.BindingInfo?.BindingSource is { } source
            && (source == BindingSource.Body || source == BindingSource.Form))?.ParameterType;

    /// <summary>The document as Swagger UI gets it in development.</summary>
    private async Task<JsonNode> DocumentAsync()
    {
        var document = await Api.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1").GetOpenApiDocumentAsync();
        return JsonNode.Parse(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1))!;
    }

    private static IEnumerable<(string Name, JsonObject Operation)> Operations(JsonNode document) =>
        from path in document["paths"]!.AsObject()
        from operation in path.Value!.AsObject()
        select ($"{operation.Key.ToUpperInvariant()} {path.Key}", operation.Value!.AsObject());

    /// <summary>Each content type of each request body with its example.</summary>
    private static IEnumerable<(string Name, JsonNode? Example)> Bodies(JsonNode document) =>
        from operation in Operations(document)
        where operation.Operation["requestBody"] is not null
        from content in operation.Operation["requestBody"]!["content"]!.AsObject()
        select (operation.Name, content.Value!["example"]);
}
