using core.Models.DbModels;
using Helpers;
using services;
using Xunit;

namespace PageTests;

public class SearchTests {
    private static async Task<RecipeVersionDb> CreateRecipe(string name) {
        var request = Rand.Domain.Requests.CreateRecipeRequest();
        request.Recipe.Name = name;
        var created = await RecipeService.CreateRecipe(request);
        Assert.NotNull(created);
        return created;
    }

    private static Task<string> Search(string name) {
        return TestServer.GetHtml($"/Index?handler=Search&name={Uri.EscapeDataString(name)}");
    }

    [Fact]
    public async Task ShouldLinkToLatestVersionOfMatches() {
        await Setup.ResetAndSetupDatabase();
        var tacos = await CreateRecipe("Beef Tacos");
        await CreateRecipe("Apple Pie");
        var newVersion = Rand.Domain.Requests.CreateRecipeVersionRequest(tacos.VersionId);
        newVersion.Recipe.Name = "Fish Tacos";
        var latest = await RecipeService.CreateRecipeVersion(newVersion);

        var html = await Search(" taco ");

        Assert.Contains($"href=\"/Recipe/{latest}\">Fish Tacos</a>", html);
        Assert.DoesNotContain("Apple Pie", html);
    }

    [Fact]
    public async Task ShouldSayWhenNothingMatches() {
        await Setup.ResetAndSetupDatabase();
        await CreateRecipe("Apple Pie");

        Assert.Contains("No recipes found.", await Search("taco"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ShouldReturnNothingForEmptySearch(string name) {
        await Setup.ResetAndSetupDatabase();
        await CreateRecipe("Apple Pie");

        Assert.Empty(await Search(name));
    }
}
