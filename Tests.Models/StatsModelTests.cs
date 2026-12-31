using core.Data;
using core.Models.DbModels;
using Helpers;
using services;
using view.Pages;
using Xunit;

namespace PageTests;

public class StatsModelTests {
    private static readonly DateOnly Start = new(2025, 11, 1);
    private static readonly DateOnly End = new(2026, 2, 1);

    private static TotalMonthlyCount Counts(DateOnly month, int made, int versions, int recipes) {
        return new TotalMonthlyCount {
            MonthStart = month,
            RecipesMadeCount = made,
            VersionsAddedCount = versions,
            RecipesAddedCount = recipes
        };
    }

    private static void AssertDataset(LineChartData chart, List<LineChartData.Point>? dataset, params string[] expected) {
        Assert.NotNull(dataset);
        Assert.Equal(chart.Labels, dataset.Select(p => p.x));
        Assert.Equal(expected, dataset.Select(p => p.y));
    }

    [Fact]
    public void ShouldChartEachCountAndFillEmptyMonths() {
        var chart = new LineChartData(Start, End, [
            Counts(Start, 1, 2, 3),
            Counts(new DateOnly(2026, 1, 1), 4, 5, 6)
        ]);

        Assert.Equal(4, chart.Labels.Count);
        AssertDataset(chart, chart.RecipeMadeDataset, "1", "0", "4", "0");
        AssertDataset(chart, chart.VersionAddedDataset, "2", "0", "5", "0");
        AssertDataset(chart, chart.RecipeAddedDataset, "3", "0", "6", "0");
    }

    [Fact]
    public void ShouldSkipMonthsOutsideOfRange() {
        var chart = new LineChartData(Start, End, [
            Counts(Start.AddMonths(-1), 9, 9, 9),
            Counts(End, 1, 1, 1),
            Counts(End.AddMonths(1), 9, 9, 9)
        ]);

        AssertDataset(chart, chart.RecipeMadeDataset, "0", "0", "0", "1");
        AssertDataset(chart, chart.VersionAddedDataset, "0", "0", "0", "1");
        AssertDataset(chart, chart.RecipeAddedDataset, "0", "0", "0", "1");
    }

    [Fact]
    public async Task ShouldShowNewRecipesAndVersionsForCurrentMonth() {
        await Setup.ResetAndSetupDatabase();
        var created = await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        Assert.NotNull(created);
        await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        await RecipeService.CreateRecipeVersion(Rand.Domain.Requests.CreateRecipeVersionRequest(created.VersionId));

        var model = new StatsModel { PageContext = Setup.GetPageContext() };
        await model.OnGet();

        Assert.NotNull(model.LineChart);
        Assert.Equal(7, model.LineChart.Labels.Count);
        Assert.Equal("0", model.LineChart.RecipeMadeDataset?.Last().y);
        Assert.Equal("3", model.LineChart.VersionAddedDataset?.Last().y);
        Assert.Equal("2", model.LineChart.RecipeAddedDataset?.Last().y);
    }

    [Fact]
    public async Task ShouldSplitRecipesBetweenRecentAndClassics() {
        await Setup.ResetAndSetupDatabase();
        await CreateRecipeMadeAt("Recent", DateTime.UtcNow);
        await CreateRecipeMadeAt("Classic", DateTime.UtcNow.AddMonths(-StatsModel.RecentMonths).AddDays(-1));

        var model = new StatsModel { PageContext = Setup.GetPageContext() };
        await model.OnGet();

        Assert.Equal("Recent", Assert.Single(model.RecentFavorites).Name);
        Assert.Equal("Classic", Assert.Single(model.Classics).Name);
    }

    private static async Task CreateRecipeMadeAt(string name, DateTime madeAt) {
        var request = Rand.Domain.Requests.CreateRecipeRequest();
        request.Recipe.Name = name;
        var created = await RecipeService.CreateRecipe(request);
        Assert.NotNull(created);
        await VersionService.AddComment(new CreateCommentDb {
            VersionId = created.VersionId,
            Rating = 5,
            CreatedAt = madeAt
        });
    }
}
