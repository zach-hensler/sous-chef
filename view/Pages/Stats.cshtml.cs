using core.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using services;

namespace view.Pages;

public record LineChartData {
    public record Point {
        public required string x { get; init; }
        public required string y { get; init; }
    }

    public List<string> Labels { get; init; } = [];
    public List<Point>? RecipeMadeDataset { get; init; }
    public List<Point>? VersionAddedDataset { get; init; }
    public List<Point>? RecipeAddedDataset { get; init; }

    public LineChartData(DateOnly start, DateOnly end, List<TotalMonthlyCount>? datapoints) {
        if (datapoints == null) {
            return;
        }

        // months without any activity aren't returned, so they show as zero
        // months outside of the range are skipped, otherwise the chart adds them after the last label
        var countsByMonth = datapoints.ToDictionary(d => d.MonthStart);
        RecipeMadeDataset = [];
        VersionAddedDataset = [];
        RecipeAddedDataset = [];
        for (var month = start; month <= end; month = month.AddMonths(1)) {
            var counts = countsByMonth.GetValueOrDefault(month);
            var label = month.ToString();
            Labels.Add(label);
            RecipeMadeDataset.Add(ToPoint(label, counts?.RecipesMadeCount));
            VersionAddedDataset.Add(ToPoint(label, counts?.VersionsAddedCount));
            RecipeAddedDataset.Add(ToPoint(label, counts?.RecipesAddedCount));
        }
    }

    private static Point ToPoint(string label, int? count) {
        return new Point { x = label, y = (count ?? 0).ToString() };
    }
}

public class StatsModel : PageModel {
    public LineChartData? LineChart;
    // recipes move from Recent Favorites to The Classics after this many months
    public const int RecentMonths = 2;
    public List<RecipeMadeCount> RecentFavorites { get; set; } = [];
    public List<RecipeMadeCount> Classics { get; set; } = [];

    public async Task OnGet() {
        RecentFavorites = await StatService.GetRecentRecipeCounts(RecentMonths) ?? [];
        Classics = await StatService.GetClassics(RecentMonths) ?? [];

        var totals = await StatService.GetTotalCountsByMonth() ?? [];
        var end = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        end = end.AddDays(1 - end.Day); // start of month
        var start = end.AddMonths(-6);
        LineChart = new LineChartData(start, end, totals);
    }
}