using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Http;

[Collection("DatabaseCollection")]
public class DocumentationContractTest(DatabaseFixture fixture)
{
    // Compare the public Swagger document (deployed XML files) with the ASP.NET
    // contract compiled into the same API assembly. This catches missing or stale XML.
    [Fact]
    public async Task TestSwaggerWithDeployedXmlShouldMatchCompiledOperationsAndSummaries()
    {
        const string documentName = "v1";
        await using var root = new WebApplicationFactory<Program>();
        await using var configured = new HostPolicyTest(fixture).Configure(root, true);
        await using var host = configured.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddOpenApi(documentName, options =>
            {
                options.AddOperationTransformer(CompiledTransformer<IOpenApiOperationTransformer>());
                options.AddSchemaTransformer(CompiledTransformer<IOpenApiSchemaTransformer>());
            })));
        using var client = host.CreateClient();
        using var scope = host.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>(documentName);

        var compiled = await provider.GetOpenApiDocumentAsync(CancellationToken.None);
        using var swagger = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = swagger.RootElement.GetProperty("paths");

        Assert.NotEmpty(compiled.Paths);
        Assert.Equal(compiled.Paths.Keys.Order(), paths.EnumerateObject().Select(path => path.Name).Order());
        foreach (var (route, path) in compiled.Paths)
        {
            foreach (var (method, operation) in path.Operations!)
            {
                var published = paths.GetProperty(route).GetProperty(method.ToString().ToLowerInvariant());
                Assert.False(string.IsNullOrWhiteSpace(operation.Summary), route);
                Assert.Equal(operation.Summary.Trim(), published.GetProperty("summary").GetString()!.Trim());
            }
        }
        Assert.True(swagger.RootElement.GetProperty("components").GetProperty("securitySchemes")
            .TryGetProperty("Bearer", out _));
    }

    // The compiler assigns file-local names. Discover implementations by their public contracts.
    private static T CompiledTransformer<T>()
    {
        var type = typeof(Program).Assembly.GetTypes().Single(type => typeof(T).IsAssignableFrom(type));
        return (T)Activator.CreateInstance(type)!;
    }
}
