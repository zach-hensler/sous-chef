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
    public List<Point>? RecipeAddedDataset { get; init; }

    public LineChartData(DateOnly start, DateOnly end, List<TotalMonthlyCount>? datapoints) {
        if (datapoints == null) {
            return;
        }

        RecipeMadeDataset = datapoints
            .Select(p => new Point {
                x = p.MonthStart.ToString(),
                y = p.RecipesMadeCount.ToString()
            })
            .ToList();

        RecipeAddedDataset = datapoints
            .Select(p => new Point {
                x = p.MonthStart.ToString(),
                y = p.RecipesAddedCount.ToString()
            })
            .ToList();

        // pad returned dates w/ zeroes
        for (var day = start; day <= end; day = day.AddMonths(1)) {
            Labels.Add(day.ToString());
            if (!RecipeMadeDataset.Exists(d => d.x == day.ToString())) {
                RecipeMadeDataset.Add(new Point {
                    x = day.ToString(),
                    y = "0"
                });
            }
        }
        
        // pad returned dates w/ zeroes
        for (var day = start; day <= end; day = day.AddMonths(1)) {
            if (!RecipeAddedDataset.Exists(d => d.x == day.ToString())) {
                RecipeAddedDataset.Add(new Point {
                    x = day.ToString(),
                    y = "0"
                });
            }
        }

        // re-sort because of newly added zeroes
        RecipeMadeDataset.Sort((a,b) => DateTime.Parse(a.x).CompareTo(DateTime.Parse(b.x)));
        RecipeAddedDataset.Sort((a,b) => DateTime.Parse(a.x).CompareTo(DateTime.Parse(b.x)));
    }
}

public class StatsModel : PageModel {
    public LineChartData? LineChart;
    public List<RecipeMonthlyCount> RecipeCounts { get; set; } = [];

    public async Task OnGet() {
        RecipeCounts = await StatService.GetRecentRecipeCounts(2) ?? [];

        var totals = await StatService.GetTotalCountsByMonth() ?? [];
        var end = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        end = end.AddDays(1 - end.Day); // start of month
        var start = end.AddMonths(-6);
        LineChart = new LineChartData(start, end, totals);
    }
}