using System.Text.RegularExpressions;
using core.Data;
using core.Models;
using core.Models.DbModels;
using Helpers;
using services;
using view.Pages;
using Xunit;

namespace PageTests;

public class RecipeModelTests: Sequential {
    [Fact]
    public async Task ShouldGetPageWithOneVersion() {
        await using var conn = await Setup.ResetAndGetDatabase();

        var recipe = await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        Assert.NotNull(recipe);
        
        var latest = await Common.Version.GetLatest(recipe.RecipeId, conn);
        var model = new RecipeModel();

        await model.OnGet(latest.VersionId.Value);
        Assert.NotNull(model.Details);
        Assert.Single(model.Versions);
    }

    [Fact]
    public async Task ShouldGetPageWhenMultipleVersionsExist() {
        await using var conn = await Setup.ResetAndGetDatabase();

        var originalRecipe = Rand.Domain.Requests.CreateRecipeRequest();
        var recipe = await RecipeService.CreateRecipe(originalRecipe);
        Assert.NotNull(recipe);
        
        var versionId1 = new VersionId(1); //we know this because fresh db
        var versionId2 = await RecipeService.CreateRecipeVersion(new CreateRecipeVersionRequest {
            PreviousVersionId = versionId1,
            Recipe = originalRecipe.Recipe,
            Steps = originalRecipe.Steps,
            Ingredients = originalRecipe.Ingredients,
            Message = Rand.Primitive.String()
        });
        Assert.NotNull(versionId2);
        
        var versionId3 = await RecipeService.CreateRecipeVersion(new CreateRecipeVersionRequest {
            PreviousVersionId = versionId1,
            Recipe = originalRecipe.Recipe,
            Steps = originalRecipe.Steps,
            Ingredients = originalRecipe.Ingredients,
            Message = Rand.Primitive.String()
        });
        Assert.NotNull(versionId3);
        
        var versionId4 = await RecipeService.CreateRecipeVersion(new CreateRecipeVersionRequest {
            PreviousVersionId = versionId1,
            Recipe = originalRecipe.Recipe,
            Steps = originalRecipe.Steps,
            Ingredients = originalRecipe.Ingredients,
            Message = Rand.Primitive.String()
        });
        Assert.NotNull(versionId4);

        var latest = await Common.Version.GetLatest(recipe!.RecipeId, conn);

        var model = new RecipeModel();
        await model.OnGet(versionId3!.Value);
        Assert.NotNull(model.Details);
        Assert.NotEqual(model.Details.Version.Message, latest.Message);
        Assert.Equal(4, model.Versions.Count);
    }

    private static string GetHeader(string html) {
        return Regex.Match(html, "<div class=\"header-wrapper\">.*?</div>", RegexOptions.Singleline).Value;
    }

    private static string GetManageDialog(string html) {
        return Regex.Match(html, "<dialog id=\"manageDialog\">.*?</dialog>", RegexOptions.Singleline).Value;
    }

    [Fact]
    public async Task ShouldOnlyShowReviewAndManageInHeader() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());

        var header = GetHeader(await RenderedPage.GetHtml("/Recipe/1"));

        var buttons = Regex.Matches(header, "<button[^>]*>(.*?)</button>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Review", "Manage"], buttons);
        Assert.Contains("OpenDialogById('manageDialog')", header);
    }

    [Fact]
    public async Task ShouldNotShowCompareWithOneVersion() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());

        var dialog = GetManageDialog(await RenderedPage.GetHtml("/Recipe/1"));

        Assert.DoesNotContain("Compare", dialog);
        Assert.Contains("href=\"/Create/1\"", dialog);
        Assert.Contains("OpenDialogById('deleteDialog')", dialog);
    }

    [Fact]
    public async Task ShouldCompareLatestVersionsWithMultipleVersions() {
        await Setup.ResetAndSetupDatabase();
        var recipe = Rand.Domain.Requests.CreateRecipeRequest();
        await RecipeService.CreateRecipe(recipe);
        await RecipeService.CreateRecipeVersion(new CreateRecipeVersionRequest {
            PreviousVersionId = new VersionId(1),
            Recipe = recipe.Recipe,
            Steps = recipe.Steps,
            Ingredients = recipe.Ingredients,
            Message = Rand.Primitive.String()
        });

        var dialog = GetManageDialog(await RenderedPage.GetHtml("/Recipe/2"));

        Assert.Contains("href=\"/Compare/1/2\"", dialog);
        Assert.Contains("href=\"/Create/2\"", dialog);
    }
}