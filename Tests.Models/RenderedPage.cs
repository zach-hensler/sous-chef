using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace PageTests;

public static class RenderedPage {
    public static async Task<string> GetHtml(string path) {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("environment", "Production"));
        using var client = factory.CreateClient();

        return await client.GetStringAsync(path, TestContext.Current.CancellationToken);
    }
}
