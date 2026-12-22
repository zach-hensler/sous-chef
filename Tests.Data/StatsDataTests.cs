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

    private static async Task<RecipeId> AddRecipe(DbConnection conn) {
        return await Common.Recipe.Create(Rand.Domain.Db.RecipeDb().ToCreateRecipeDb(), conn);
    }

    private static async Task<VersionId> AddVersion(RecipeId recipeId, DateTime createdAt, DbConnection conn) {
        return await Common.Version.Create(new CreateRecipeVersionDb {
            RecipeId = recipeId,
            Message = Rand.Primitive.String(),
            CreatedAt = createdAt
        }, conn);
    }

    private static async Task AddComment(VersionId versionId, DateTime createdAt, DbConnection conn) {
        await Common.RecipeComments.Create(new RecipeCommentDb {
            CommentId = 0,
            VersionId = versionId,
            Rating = 5,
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
            [Counts(Jan, 0, 0, 2), Counts(Feb, 0, 0, 1)],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldCountLaterVersionsSeparatelyFromNewRecipes() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var recipeId = await AddRecipe(conn);
        await AddVersion(recipeId, Jan, conn);
        await AddVersion(recipeId, Jan.AddDays(1), conn);
        await AddVersion(recipeId, Mar, conn);
        await AddVersion(recipeId, Mar, conn);

        Assert.Equal(
            [Counts(Jan, 0, 1, 1), Counts(Mar, 0, 2, 0)],
            await GetStats.GetTotalCountsByMonth(conn));
    }

    [Fact]
    public async Task ShouldNotCountReviewedRecipesAsAdded() {
        await using var conn = await Setup.ResetAndGetDatabase();
        var versionId = await AddVersion(await AddRecipe(conn), Jan, conn);
        await AddComment(versionId, Feb, conn);
        await AddComment(versionId, Feb, conn);

        Assert.Equal(
            [Counts(Jan, 0, 0, 1), Counts(Feb, 2, 0, 0)],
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
                Counts(Jan.AddYears(-1), 0, 0, 1),
                Counts(new DateTime(2025, 12, 1), 0, 0, 1),
                Counts(Jan, 0, 0, 1)
            ],
            await GetStats.GetTotalCountsByMonth(conn));
    }
}
