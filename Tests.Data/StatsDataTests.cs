using System.Data.Common;
using core.Data;
using core.Models.DbModels;
using Helpers;
using Xunit;

namespace DataTests;

public class StatsDataTests : Sequential {
    private static readonly DateTime Jan = new(2026, 1, 15);
    private static readonly DateTime Feb = new(2026, 2, 15);
    private static readonly DateTime Mar = new(2026, 3, 15);

    private static async Task<RecipeId> AddRecipe(DbConnection conn, string? name = null) {
        var recipe = Rand.Domain.Db.RecipeDb().ToCreateRecipeDb();
        if (name != null) recipe.Name = name;
        return await Common.Recipe.Create(recipe, conn);
    }

    private static async Task<VersionId> AddVersion(RecipeId recipeId, DateTime createdAt, DbConnection conn) {
        return await Common.Version.Create(new CreateRecipeVersionDb {
            RecipeId = recipeId,
            Message = Rand.Primitive.String(),
            CreatedAt = createdAt
        }, conn);
    }

    private static async Task AddComment(VersionId versionId, DateTime createdAt, DbConnection conn, int rating = 5) {
        await Common.RecipeComments.Create(new RecipeCommentDb {
            CommentId = 0,
            VersionId = versionId,
            Rating = rating,
            Comment = Rand.Primitive.String(),
            CreatedAt = createdAt
        }.ToCreateCommentDb(), conn);
    }

    private static TotalMonthlyCount Counts(DateTime month, int made, int versions, int recipes) {
        return new TotalMonthlyCount {
            MonthStart = new DateOnly(month.Year, month.Month, 1),
            RecipesMadeCount = made,
            VersionsAddedCount = versions,
            RecipesAddedCount = recipes
        };
    }

    [Fact]
    public async Task ShouldReturnNothingWithoutRecipes() {
        await using var conn = await Setup.ResetAndGetDatabase();

        Assert.Empty(await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldCountNewRecipesWithoutComments() {
        await using var conn = await Setup.ResetAndGetDatabase();
        await AddVersion(await AddRecipe(conn), Jan, conn);
        await AddVersion(await AddRecipe(conn), Jan, conn);
        await AddVersion(await AddRecipe(conn), Feb, conn);

        Assert.Equal(
            [Counts(Jan, 0, 2, 2), Counts(Feb, 0, 1, 1)],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldCountEveryVersionButOnlyAddRecipeOnce() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var recipeId = await AddRecipe(conn);
        await AddVersion(recipeId, Jan, conn);
        await AddVersion(recipeId, Jan.AddDays(1), conn);
        await AddVersion(recipeId, Mar, conn);
        await AddVersion(recipeId, Mar, conn);

        Assert.Equal(
            [Counts(Jan, 0, 2, 1), Counts(Mar, 0, 2, 0)],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldNotCountReviewedRecipesAsAdded() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var versionId = await AddVersion(await AddRecipe(conn), Jan, conn);
        await AddComment(versionId, Feb, conn);
        await AddComment(versionId, Feb, conn);

        Assert.Equal(
            [Counts(Jan, 0, 1, 1), Counts(Feb, 2, 0, 0)],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldKeepYearsSeparateAndInOrder() {
        await using var conn = await Setup.ResetAndGetDatabase();
        await AddVersion(await AddRecipe(conn), Jan, conn);
        await AddVersion(await AddRecipe(conn), Jan.AddYears(-1), conn);
        await AddVersion(await AddRecipe(conn), new DateTime(2025, 12, 31, 23, 59, 59), conn);

        Assert.Equal(
            [
                Counts(Jan.AddYears(-1), 0, 1, 1),
                Counts(new DateTime(2025, 12, 1), 0, 1, 1),
                Counts(Jan, 0, 1, 1)
            ],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    // adds a recipe with one comment for each rating
    private static async Task AddMadeRecipe(string name, DateTime madeAt, DbConnection conn, params int[] ratings) {
        var versionId = await AddVersion(await AddRecipe(conn, name), madeAt, conn);
        foreach (var rating in ratings) {
            await AddComment(versionId, madeAt, conn, rating);
        }
    }

    [Fact]
    public async Task ShouldListThreeMostMadeClassics() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var old = DateTime.UtcNow.AddMonths(-6);
        await AddMadeRecipe("Once", old, conn, 5);
        await AddMadeRecipe("Four times", old, conn, 1, 1, 1, 1);
        await AddMadeRecipe("Twice", old, conn, 5, 5);
        await AddMadeRecipe("Three times", old, conn, 2, 3, 4);

        var classics = await GetStats.GetClassics(2, conn);

        Assert.Equal(["Four times", "Three times", "Twice"], classics.Select(c => c.Name));
        Assert.Equal([4, 3, 2], classics.Select(c => c.Count));
        Assert.Equal([1, 3, 5], classics.Select(c => c.AvgScore));
    }

    [Fact]
    public async Task ShouldBreakClassicsTiesByAverageScore() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var old = DateTime.UtcNow.AddMonths(-6);
        await AddMadeRecipe("Worst", old, conn, 1, 2);
        await AddMadeRecipe("Best", old, conn, 5, 5);
        await AddMadeRecipe("Middle", old, conn, 5, 2);

        var classics = await GetStats.GetClassics(2, conn);

        Assert.Equal(["Best", "Middle", "Worst"], classics.Select(c => c.Name));
    }

    [Fact]
    public async Task ShouldBreakRemainingClassicsTiesByName() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var old = DateTime.UtcNow.AddMonths(-6);
        foreach (var name in new[] { "F", "B", "E", "A", "D", "C" }) {
            await AddMadeRecipe(name, old, conn, 5);
        }

        var classics = await GetStats.GetClassics(2, conn);

        Assert.Equal(["A", "B", "C"], classics.Select(c => c.Name));
    }

    [Fact]
    public async Task ShouldMoveRecipesFromRecentToClassicsAfterCutoff() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var cutoff = DateTime.UtcNow.AddMonths(-2);
        await AddMadeRecipe("Before cutoff", cutoff.AddDays(-1), conn, 5);
        await AddMadeRecipe("After cutoff", cutoff.AddDays(1), conn, 5);

        var classics = await GetStats.GetClassics(2, conn);
        var recent = await GetStats.GetRecentRecipeCounts(2, conn);

        Assert.Equal(["Before cutoff"], classics.Select(c => c.Name));
        Assert.Equal(["After cutoff"], recent.Select(c => c.Name));
    }

    [Fact]
    public async Task ShouldCombineClassicsCommentsAcrossVersions() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var old = DateTime.UtcNow.AddMonths(-6);
        var recipeId = await AddRecipe(conn, "Two versions");
        await AddComment(await AddVersion(recipeId, old, conn), old, conn, 2);
        await AddComment(await AddVersion(recipeId, old, conn), old, conn, 4);

        var classic = Assert.Single(await GetStats.GetClassics(2, conn));

        Assert.Equal("Two versions", classic.Name);
        Assert.Equal(2, classic.Count);
        Assert.Equal(3, classic.AvgScore);
    }

    [Fact]
    public async Task ShouldNotListClassicWhenAnyVersionWasMadeRecently() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var old = DateTime.UtcNow.AddMonths(-6);
        var recipeId = await AddRecipe(conn);
        await AddComment(await AddVersion(recipeId, old, conn), old, conn);
        await AddComment(await AddVersion(recipeId, old, conn), DateTime.UtcNow, conn);

        Assert.Empty(await GetStats.GetClassics(2, conn));
    }
}
