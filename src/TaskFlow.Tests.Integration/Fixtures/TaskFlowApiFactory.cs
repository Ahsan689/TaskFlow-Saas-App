using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace TaskFlow.Tests.Integration.Fixtures;

/// <summary>
/// Hosts the real API in memory for endpoint tests, pointed at the shared SQL
/// Server test container.
///
/// <para>
/// Configuration is injected via <b>environment variables</b> set before the host
/// builds. With the minimal-hosting model, <c>Program</c> reads configuration
/// (connection string, JWT key) eagerly during service registration — before
/// <c>WebApplicationFactory.ConfigureAppConfiguration</c> would run — so only
/// sources already present in <c>WebApplication.CreateBuilder</c> (such as
/// environment variables) are seen in time. They are consistent across the run:
/// every test class shares one container, hence one connection string.
/// </para>
/// </summary>
internal sealed class TaskFlowApiFactory : WebApplicationFactory<Program>
{
    public TaskFlowApiFactory(string connectionString)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", connectionString);
        Environment.SetEnvironmentVariable("Jwt__SigningKey",
            "integration-tests-signing-key-which-is-long-enough-0123456789");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "TaskFlow");
        Environment.SetEnvironmentVariable("Jwt__Audience", "TaskFlow");
        // Effectively unlimited: a test run makes many auth calls from one client.
        Environment.SetEnvironmentVariable("RateLimiting__GlobalPermitLimit", "1000000");
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitLimit", "1000000");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}
