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

        var header = GetHeader(await TestServer.GetHtml("/Recipe/1"));

        var buttons = Regex.Matches(header, "<button[^>]*>(.*?)</button>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Review", "Manage"], buttons);
        Assert.Contains("OpenDialogById('manageDialog')", header);
    }

    [Fact]
    public async Task ShouldNotShowCompareWithOneVersion() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());

        var dialog = GetManageDialog(await TestServer.GetHtml("/Recipe/1"));

        Assert.DoesNotContain("Compare", dialog);
        Assert.Contains("formaction=\"/Create/1\"", dialog);
        Assert.Contains("OpenDialogById('deleteDialog')", dialog);
    }

    [Fact]
    public async Task ShouldCompareLatestVersionsWithMultipleVersions() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        await RecipeService.CreateRecipeVersion(Rand.Domain.Requests.CreateRecipeVersionRequest(new VersionId(1)));
        await RecipeService.CreateRecipeVersion(Rand.Domain.Requests.CreateRecipeVersionRequest(new VersionId(2)));

        var dialog = GetManageDialog(await TestServer.GetHtml("/Recipe/2"));

        Assert.Contains("formaction=\"/Compare/2/3\"", dialog);
        Assert.Contains("formaction=\"/Create/2\"", dialog);
    }

    private static async Task CreateRecipeWithIngredients(params CreateIngredientDb[] ingredients) {
        await Setup.ResetAndSetupDatabase();
        var recipe = Rand.Domain.Requests.CreateRecipeRequest();
        recipe.Ingredients = ingredients.ToList();
        Assert.NotNull(await RecipeService.CreateRecipe(recipe));
    }

    [Fact]
    public async Task ShouldListOptionalIngredientsSeparately() {
        await CreateRecipeWithIngredients(
            new CreateIngredientDb { Name = "cheese", Quantity = 1, Unit = "cups", Optional = true },
            new CreateIngredientDb { Name = "tortilla", Quantity = 2, Unit = "ounces" });

        var html = await TestServer.GetHtml("/Recipe/1");

        var sections = html.Split("<h2>Optional Ingredients</h2>");
        Assert.Equal(2, sections.Length);
        Assert.Contains("<li>tortilla - 2 ounces</li>", sections[0]);
        Assert.DoesNotContain("cheese", sections[0]);
        Assert.Contains("<li>cheese - 1 cups</li>", sections[1]);
        Assert.DoesNotContain("tortilla", sections[1]);
    }

    [Fact]
    public async Task ShouldHideOptionalHeadingWithoutOptionalIngredients() {
        await CreateRecipeWithIngredients(
            new CreateIngredientDb { Name = "tortilla", Quantity = 2, Unit = "ounces" });

        Assert.DoesNotContain("Optional Ingredients", await TestServer.GetHtml("/Recipe/1"));
    }
}