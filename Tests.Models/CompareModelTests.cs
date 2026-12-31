using core.Models.DbModels;
using Helpers;
using services;
using view.Pages;
using Xunit;

namespace PageTests;

public class CompareModelTests {
    private CompareModel GetModel() {
        return new CompareModel {
            PageContext = Setup.GetPageContext(),
            MetadataProvider = Setup.MetadataProvider()
        };
    }
    [Theory]
    [InlineData(new string[] {}, new string[] {})]
    [InlineData(new[] {"123"}, new string[] {})]
    [InlineData(new[] {"123", "345"}, new string[] {})]
    [InlineData(new string[] {}, new[] {"abc"})]
    [InlineData(new string[] {}, new[] {"abc", "def"})]
    [InlineData(new[] {"123"}, new[] {"abc", "def"})]
    [InlineData(new[] {"123", "345"}, new[] {"abc"})]
    [InlineData(new[] {"123", "345"}, new[] {"abc", "def"})]
    public async Task ShouldListAllComments(string[] oldComments, string[] newComments) {
        await using var conn = await Setup.ResetAndGetDatabase();

        var originalRecipe = await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        Assert.NotNull(originalRecipe);

        foreach (var comment in oldComments) {
            var db = Rand.Domain.Db.RecipeCommentDb(originalRecipe.VersionId).ToCreateCommentDb();
            db.Comment = comment;
            await VersionService.AddComment(db);
        }

        var newVersion = await RecipeService.CreateRecipeVersion(
            Rand.Domain.Requests.CreateRecipeVersionRequest(originalRecipe.VersionId));
        Assert.NotNull(newVersion);
        
        foreach (var comment in newComments) {
            var db = Rand.Domain.Db.RecipeCommentDb(newVersion).ToCreateCommentDb();
            db.Comment = comment;
            await VersionService.AddComment(db);
        }

        var model = GetModel();
        await model.OnGet(originalRecipe.VersionId.Value, newVersion.Value);
        
        Assert.Equal(Math.Max(oldComments.Length, newComments.Length), model.CommentComparisons.Count);
        foreach (var comment in oldComments) {
            Assert.Contains(model.CommentComparisons, c => c.Item1Line2 == comment);
        }
        foreach (var comment in newComments) {
            Assert.Contains(model.CommentComparisons, c => c.Item2Line2 == comment);
        }
    }

    [Theory]
    // no change
    [InlineData(new string[] {}, new string[] {})]
    [InlineData(new[] {"onion"}, new[] {"onion"})]
    [InlineData(new[] {"onion", "pasta", "tomato"}, new[] {"pasta", "onion", "tomato"})]
    // add
    [InlineData(new string[] {}, new[] {"onion"})]
    [InlineData(new string[] {}, new[] {"onion", "pasta"})]
    [InlineData(new[] {"onion"}, new[] {"apple", "pasta", "onion"})]
    //remove
    [InlineData(new[] {"onion"}, new string[] {})]
    [InlineData(new[] {"onion", "pasta"}, new string[] {})]
    [InlineData(new[] {"onion", "apple", "pasta"}, new[] {"onion"})]
    // add + remove
    [InlineData(new[] {"onion"}, new[] {"apple", "pasta"})]
    [InlineData(new[] {"apple", "pasta"}, new[] {"onion"})]
    public async Task ShouldCompareIngredients(string[] oldIngredients, string[] newIngredients) {
        await using var conn = await Setup.ResetAndGetDatabase();

        var createRecipe = Rand.Domain.Requests.CreateRecipeRequest();
        createRecipe.Ingredients =
            oldIngredients.Select(i => new CreateIngredientDb {
                    Name = i,
                    Quantity = 1,
                    Unit = "cup"
                })
                .ToList();
        var originalRecipe = await RecipeService.CreateRecipe(createRecipe);
        Assert.NotNull(originalRecipe);

        var createNewVersion = Rand.Domain.Requests.CreateRecipeVersionRequest(originalRecipe.VersionId);
        createNewVersion.Ingredients =
            newIngredients.Select(i => new CreateIngredientDb {
                    Name = i,
                    Quantity = 1,
                    Unit = "cup"
                })
                .ToList();
        var newVersion = await RecipeService.CreateRecipeVersion(createNewVersion);
        Assert.NotNull(newVersion);
        
        var model = GetModel();
        await model.OnGet(originalRecipe.VersionId.Value, newVersion.Value);
        
        // confirms that everything is in the comparison list
        foreach (var ingredient in oldIngredients) {
            Assert.Contains(model.IngredientComparisons, i => i.Item1Line1 == Format(ingredient));
        }
        foreach (var ingredient in newIngredients) {
            Assert.Contains(model.IngredientComparisons, i => i.Item2Line1 == Format(ingredient));
        }

        // confirms that the comparison list types are correct
        foreach (var item in model.IngredientComparisons) {
            CompareHelpers.ComparisonType expectedType;
            if (item.Item1Line1 == null) {
                expectedType = CompareHelpers.ComparisonType.Added;
            }
            else if (item.Item2Line1 == null) {
                expectedType = CompareHelpers.ComparisonType.Deleted;
            }
            else {
                expectedType = CompareHelpers.ComparisonType.Same;
            }
            Assert.Equal(expectedType, item.Type);
        }

        return;

        string Format(string name) => $"{name} 1 cup";
    }

    [Theory]
    // no change
    [InlineData(new string[] {}, new string[] {})]
    [InlineData(new[] {"Prep Veggies", "Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce", "Cook Pasta"})]
    // add
    [InlineData(new string[] {}, new [] {"Prep Veggies"})]
    [InlineData(new[] {"Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce", "Cook Pasta"})] // start
    [InlineData(new[] {"Prep Veggies", "Make Sauce"}, new [] {"Prep Veggies", "Make Sauce", "Cook Pasta"})] // end
    [InlineData(new[] {"Prep Veggies", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce", "Cook Pasta"})] // middle
    [InlineData(new [] {"Make Sauce"}, new [] {"Prep Veggies", "Make Sauce", "Cook Pasta"})] // multi
    // remove
    [InlineData(new [] {"Prep Veggies"}, new string[] {})]
    [InlineData(new[] {"Prep Veggies", "Make Sauce", "Cook Pasta"}, new [] {"Make Sauce", "Cook Pasta"})] // start
    [InlineData(new[] {"Prep Veggies", "Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce"})] // end
    [InlineData(new[] {"Prep Veggies", "Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies", "Cook Pasta"})] // middle
    [InlineData(new[] {"Prep Veggies", "Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies"})] // multi
    // add + remove
    [InlineData(new[] {"Prep Veggies", "Make Sauce"}, new [] {"Make Sauce", "Cook Pasta"})]
    [InlineData(new[] {"Make Sauce", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce"})]
    [InlineData(new[] {"Prep Veggies", "Cook Pasta"}, new [] {"Prep Veggies", "Make Sauce"})]
    public async Task ShouldCompareSteps(string[] oldSteps, string[] newSteps) {
        var comparisons = await CompareSteps(ToSteps(oldSteps), ToSteps(newSteps));

        // confirms that everything is in the comparison list
        foreach (var step in oldSteps) {
            Assert.Contains(comparisons, s => s.Item1Line1?.Contains(step) ?? false);
        }
        foreach (var step in newSteps) {
            Assert.Contains(comparisons, s => s.Item2Line1?.Contains(step) ?? false);
        }

        // confirms that the comparison list types are correct
        foreach (var item in comparisons) {
            CompareHelpers.ComparisonType expectedType;
            if (item.Item1Line1 == null) {
                expectedType = CompareHelpers.ComparisonType.Added;
            }
            else if (item.Item2Line1 == null) {
                expectedType = CompareHelpers.ComparisonType.Deleted;
            }
            else {
                expectedType = CompareHelpers.ComparisonType.Same;
            }
            Assert.Equal(expectedType, item.Type);
        }

        return;

        List<CreateStepDb> ToSteps(string[] names) => names
            .Select(n => new CreateStepDb { Name = n, Instruction = $"{n} instructions" })
            .ToList();
    }

    [Theory]
    // unchanged
    [InlineData(1f, "cup", 1f, "cup", CompareHelpers.ComparisonType.Same)]
    [InlineData(1f, null, 1f, "", CompareHelpers.ComparisonType.Same)]
    // quantity
    [InlineData(1f, "cup", 2f, "cup", CompareHelpers.ComparisonType.Updated)]
    [InlineData(2f, "cup", 1f, "cup", CompareHelpers.ComparisonType.Updated)]
    [InlineData(0.25f, "cup", 0.5f, "cup", CompareHelpers.ComparisonType.Updated)]
    [InlineData(0.01f, "ounces", 0.02f, "ounces", CompareHelpers.ComparisonType.Updated)]
    // unit
    [InlineData(1f, "cup", 1f, "tbsp", CompareHelpers.ComparisonType.Updated)]
    [InlineData(1f, null, 1f, "cup", CompareHelpers.ComparisonType.Updated)]
    // both
    [InlineData(1f, "cup", 8f, "ounces", CompareHelpers.ComparisonType.Updated)]
    public async Task ShouldCompareIngredientAmounts(
        float oldQuantity, string? oldUnit, float newQuantity, string? newUnit, CompareHelpers.ComparisonType expected) {
        await using var conn = await Setup.ResetAndGetDatabase();

        var createRecipe = Rand.Domain.Requests.CreateRecipeRequest();
        createRecipe.Ingredients = [new CreateIngredientDb { Name = "onion", Quantity = oldQuantity, Unit = oldUnit }];
        var originalRecipe = await RecipeService.CreateRecipe(createRecipe);
        Assert.NotNull(originalRecipe);

        var createNewVersion = Rand.Domain.Requests.CreateRecipeVersionRequest(originalRecipe.VersionId);
        createNewVersion.Ingredients = [new CreateIngredientDb { Name = "onion", Quantity = newQuantity, Unit = newUnit }];
        var newVersion = await RecipeService.CreateRecipeVersion(createNewVersion);
        Assert.NotNull(newVersion);

        var model = GetModel();
        await model.OnGet(originalRecipe.VersionId.Value, newVersion.Value);

        var comparison = Assert.Single(model.IngredientComparisons);
        Assert.Equal(expected, comparison.Type);
        Assert.Equal($"onion {oldQuantity} {oldUnit}", comparison.Item1Line1);
        Assert.Equal($"onion {newQuantity} {newUnit}", comparison.Item2Line1);
    }

    [Theory]
    [InlineData(false, true, CompareHelpers.ComparisonType.Updated, "onion 1 cup", "onion (optional) 1 cup")]
    [InlineData(true, false, CompareHelpers.ComparisonType.Updated, "onion (optional) 1 cup", "onion 1 cup")]
    [InlineData(true, true, CompareHelpers.ComparisonType.Same, "onion (optional) 1 cup", "onion (optional) 1 cup")]
    public async Task ShouldCompareOptionalIngredients(
        bool oldOptional, bool newOptional, CompareHelpers.ComparisonType expected, string oldLine, string newLine) {
        await Setup.ResetAndSetupDatabase();

        var createRecipe = Rand.Domain.Requests.CreateRecipeRequest();
        createRecipe.Ingredients = [
            new CreateIngredientDb { Name = "onion", Quantity = 1, Unit = "cup", Optional = oldOptional }
        ];
        var originalRecipe = await RecipeService.CreateRecipe(createRecipe);
        Assert.NotNull(originalRecipe);

        var createNewVersion = Rand.Domain.Requests.CreateRecipeVersionRequest(originalRecipe.VersionId);
        createNewVersion.Ingredients = [
            new CreateIngredientDb { Name = "onion", Quantity = 1, Unit = "cup", Optional = newOptional }
        ];
        var newVersion = await RecipeService.CreateRecipeVersion(createNewVersion);
        Assert.NotNull(newVersion);

        var model = GetModel();
        await model.OnGet(originalRecipe.VersionId.Value, newVersion.Value);

        var comparison = Assert.Single(model.IngredientComparisons);
        Assert.Equal(expected, comparison.Type);
        Assert.Equal(oldLine, comparison.Item1Line1);
        Assert.Equal(newLine, comparison.Item2Line1);
    }

    // Steps are written as "name:instruction", expected rows as "type old name>new name"
    [Theory]
    // modified
    [InlineData("Prep:chop|Cook:boil", "Prep:dice|Cook:boil", "Updated Prep>Prep|Same Cook>Cook")]
    [InlineData("Prep:chop|Cook:boil", "Prep:chop|Simmer:boil", "Same Prep>Prep|Updated Cook>Simmer")]
    [InlineData("Prep:chop|Cook:boil", "Prep:dice|Cook:fry", "Updated Prep>Prep|Updated Cook>Cook")]
    [InlineData("Prep:|Cook:", "Prep:|Plate:", "Same Prep>Prep|Added >Plate|Deleted Cook>")]
    // modified while other steps are added or removed
    [InlineData("Prep:chop|Cook:boil", "Wash:rinse|Prep:dice|Cook:boil", "Added >Wash|Updated Prep>Prep|Same Cook>Cook")]
    [InlineData("Wash:rinse|Prep:chop|Cook:boil", "Prep:dice|Cook:boil", "Deleted Wash>|Updated Prep>Prep|Same Cook>Cook")]
    // an unchanged step stays matched when several are added or removed before it
    [InlineData("Cook:boil", "Wash:rinse|Prep:chop|Cook:boil", "Added >Wash|Added >Prep|Same Cook>Cook")]
    [InlineData("Wash:rinse|Prep:chop|Cook:boil", "Cook:boil", "Deleted Wash>|Deleted Prep>|Same Cook>Cook")]
    // an unchanged step is found even when step names repeat
    [InlineData("Mix:dry|Mix:eggs", "Mix:eggs|Mix:butter", "Deleted Mix>|Same Mix>Mix|Added >Mix")]
    // nothing is dropped from the end of the list
    [InlineData("Prep:chop|Cook:boil", "Cook:boil|Plate:serve", "Deleted Prep>|Same Cook>Cook|Added >Plate")]
    // re-ordered steps are removed from the old position and added in the new one
    [InlineData("Prep:chop|Cook:boil", "Cook:boil|Prep:chop", "Added >Cook|Same Prep>Prep|Deleted Cook>")]
    [InlineData("Wash:rinse|Prep:chop|Cook:boil", "Prep:chop|Cook:boil|Wash:rinse", "Deleted Wash>|Same Prep>Prep|Same Cook>Cook|Added >Wash")]
    public async Task ShouldCompareChangedSteps(string oldSteps, string newSteps, string expected) {
        var comparisons = await CompareSteps(ParseSteps(oldSteps), ParseSteps(newSteps));

        Assert.Equal(
            expected.Split('|'),
            comparisons.Select(c => $"{c.Type} {StepName(c.Item1Line1)}>{StepName(c.Item2Line1)}"));

        return;

        List<CreateStepDb> ParseSteps(string steps) => steps.Split('|')
            .Select(s => s.Split(':'))
            .Select(s => new CreateStepDb { Name = s[0], Instruction = s[1] })
            .ToList();

        // drops the step number, "1. Prep" => "Prep"
        string? StepName(string? line) => line?.Split(". ")[1];
    }

    [Fact]
    public async Task ShouldKeepStepsInOrder() {
        // at least 10 steps, so sorting step numbers as text would put 10 before 2
        var steps = Enumerable.Range(1, 12)
            .Select(i => new CreateStepDb { Name = $"step{i}", Instruction = $"instruction{i}" })
            .ToList();

        var comparisons = await CompareSteps(steps, steps);

        var expected = Enumerable.Range(1, 12).Select(i => $"{i}. step{i}").ToList();
        Assert.Equal(expected, comparisons.Select(c => c.Item1Line1));
        Assert.Equal(expected, comparisons.Select(c => c.Item2Line1));
        Assert.All(comparisons, c => Assert.Equal(CompareHelpers.ComparisonType.Same, c.Type));
    }

    private async Task<List<CompareHelpers.Comparison>> CompareSteps(
        List<CreateStepDb> oldSteps, List<CreateStepDb> newSteps) {
        await using var conn = await Setup.ResetAndGetDatabase();

        var createRecipe = Rand.Domain.Requests.CreateRecipeRequest();
        createRecipe.Steps = oldSteps;
        var originalRecipe = await RecipeService.CreateRecipe(createRecipe);
        Assert.NotNull(originalRecipe);

        var createNewVersion = Rand.Domain.Requests.CreateRecipeVersionRequest(originalRecipe.VersionId);
        createNewVersion.Steps = newSteps;
        var newVersion = await RecipeService.CreateRecipeVersion(createNewVersion);
        Assert.NotNull(newVersion);

        var model = GetModel();
        await model.OnGet(originalRecipe.VersionId.Value, newVersion.Value);
        return model.StepComparisons;
    }
}
