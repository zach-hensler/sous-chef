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

    [Fact]
    public async Task ShouldListOptionalIngredientsLast() {
        await Setup.ResetAndSetupDatabase();
        var recipe = Rand.Domain.Requests.CreateRecipeRequest();
        recipe.Ingredients = [
            new CreateIngredientDb { Name = "cheese", Quantity = 1, Unit = "cups", Optional = true },
            new CreateIngredientDb { Name = "tortilla", Quantity = 2, Unit = "ounces" }
        ];
        await RecipeService.CreateRecipe(recipe);

        var html = await TestServer.GetHtml("/Recipe/1");

        var ingredients = Regex.Matches(html, "<li>(.* - .*)</li>").Select(m => m.Groups[1].Value);
        Assert.Equal(["tortilla - 2 ounces", "cheese (optional) - 1 cups"], ingredients);
    }

    [Fact]
    public async Task ShouldShowStepsInOrder() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var recipe = Rand.Domain.Requests.CreateRecipeRequest();
        recipe.Steps = [];
        await RecipeService.CreateRecipe(recipe);

        // saved out of order, and with enough steps that sorting as text would put "10" before "2"
        var stepNumbers = Enumerable.Range(1, 11).ToList();
        foreach (var stepNumber in Enumerable.Reverse(stepNumbers)) {
            var step = new CreateStepDb { Name = $"step {stepNumber}", Instruction = "instruction" };
            await Common.RecipeSteps.Create(step, stepNumber, new VersionId(1), conn);
        }

        var html = await TestServer.GetHtml("/Recipe/1");

        var steps = Regex.Matches(html, "<b>(step .*)</b>").Select(m => m.Groups[1].Value);
        Assert.Equal(stepNumbers.Select(n => $"step {n}"), steps);
    }

    [Fact]
    public async Task ShouldExportToPdfFromManageDialog() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());

        var dialog = GetManageDialog(await TestServer.GetHtml("/Recipe/1"));

        var firstButton = Regex.Match(dialog, "<button.*?</button>", RegexOptions.Singleline).Value;
        Assert.Contains("Export (PDF)", firstButton);
        Assert.Contains("window.print()", firstButton);
    }

    [Fact]
    public async Task ShouldLeaveButtonsAndCommentsOutOfPrint() {
        await Setup.ResetAndSetupDatabase();
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());

        var html = await TestServer.GetHtml("/Recipe/1");

        Assert.Contains("<div class=\"header-action-wrapper no-print\">", html);
        Assert.Matches("<div class=\"no-print\">\\s*<h2 id=\"comments\">", html);
    }

    [Theory]
    [InlineData("Crispy and quick", true)]
    [InlineData(null, false)]
    public async Task ShouldOnlyPrintDescriptionWhenThereIsOne(string? description, bool expected) {
        await Setup.ResetAndSetupDatabase();
        var recipe = Rand.Domain.Requests.CreateRecipeRequest();
        recipe = recipe with { Recipe = recipe.Recipe with { Description = description } };
        await RecipeService.CreateRecipe(recipe);

        var html = await TestServer.GetHtml("/Recipe/1");

        Assert.Equal(expected, html.Contains($"<p class=\"print-only\">{description}</p>"));
        Assert.Equal(expected, html.Contains("print-only"));
    }
}
