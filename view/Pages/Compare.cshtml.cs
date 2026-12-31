using core.Models.DbModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using services;

namespace view.Pages;

public static class CompareHelpers {
    public enum ComparisonType {
        Added,
        Deleted,
        Updated,
        Same
    }
    public record Comparison {
        public required ComparisonType Type { get; init; }
        public required string? Item1Line1 { get; init; }
        public required string? Item1Line2 { get; init; }
        public required string? Item2Line1 { get; init; }
        public required string? Item2Line2 { get; init; }
    }

    // For comparisons where order does not need to be preserved
    public static List<Comparison> CompareUnordered<T>(
        List<T> oldList,
        List<T> newList,
        Func<T?, T?, bool> matches,
        Func<T?, T?, bool> equals,
        Func<T?, string?> lineOneFormatter,
        Func<T?, string?> lineTwoFormatter) where T : class {
        List<Comparison> result = [];
        result.AddRange(from newItem in newList
            let match = oldList.FirstOrDefault(old => matches(old, newItem))
            let r = oldList.Remove(match)
            let matchEquals = @equals(match, newItem)
            let type = (match, matchEquals) switch {
                (null, _) => ComparisonType.Added,
                (_, true) => ComparisonType.Same,
                (_, false) => ComparisonType.Updated
            }
            select new Comparison {
                Type = type,
                Item1Line1 = lineOneFormatter(match),
                Item1Line2 = lineTwoFormatter(match),
                Item2Line1 = lineOneFormatter(newItem),
                Item2Line2 = lineTwoFormatter(newItem)
            });

        // add any remaining items in oldList
        result.AddRange(
            oldList.Select(remaining => new Comparison {
                Type = ComparisonType.Deleted,
                Item1Line1 = lineOneFormatter(remaining),
                Item1Line2 = lineTwoFormatter(remaining),
                Item2Line1 = null,
                Item2Line2 = null
            }));

        return result;
    }

    // For comparisons where order needs to be preserved
    public static List<Comparison> CompareOrdered<T>(
        List<T> oldList,
        List<T> newList,
        Func<T?, T?, bool> matches,
        Func<T?, T?, bool> equals,
        Func<T?, string?> lineOneFormatter,
        Func<T?, string?> lineTwoFormatter) where T : class {
        var scores = ScorePairings(oldList, newList, GetPairScore);
        var comparisons = new List<Comparison>();
        var oldCounter = 0;
        var newCounter = 0;

        // Walk both lists from the start, following the choices that led to the best score
        while (oldCounter < oldList.Count && newCounter < newList.Count) {
            var oldItem = oldList[oldCounter];
            var newItem = newList[newCounter];
            var score = scores[oldCounter, newCounter];
            var pairScore = GetPairScore(oldItem, newItem);

            if (pairScore > 0 && score == pairScore + scores[oldCounter + 1, newCounter + 1]) {
                var type = equals(oldItem, newItem) ? ComparisonType.Same : ComparisonType.Updated;
                comparisons.Add(Format(oldItem, newItem, type));
                oldCounter++;
                newCounter++;
            }
            else if (score == scores[oldCounter, newCounter + 1]) {
                comparisons.Add(Format(null, newItem, ComparisonType.Added));
                newCounter++;
            }
            else {
                comparisons.Add(Format(oldItem, null, ComparisonType.Deleted));
                oldCounter++;
            }
        }

        // One list has run out, so whatever is left in the other was added or deleted
        comparisons.AddRange(newList.Skip(newCounter).Select(item => Format(null, item, ComparisonType.Added)));
        comparisons.AddRange(oldList.Skip(oldCounter).Select(item => Format(item, null, ComparisonType.Deleted)));

        return comparisons;

        // One identical pair outranks any number of modified pairs
        int GetPairScore(T oldItem, T newItem) =>
            equals(oldItem, newItem)
                ? oldList.Count + 1
                : matches(oldItem, newItem) ? 1 : 0;

        Comparison Format(T? item1, T? item2, ComparisonType type) => new() {
            Type = type,
            Item1Line1 = lineOneFormatter(item1),
            Item1Line2 = lineTwoFormatter(item1),
            Item2Line1 = lineOneFormatter(item2),
            Item2Line2 = lineTwoFormatter(item2)
        };
    }

    /// <summary>
    /// Scores every way of lining up two ordered lists, the same way a git diff lines up two files.
    /// scores[i, j] is the best total from pairing oldList[i..] with newList[j..] while keeping both in order.
    /// </summary>
    /// <example>
    /// Unrelated items score 0, modified pairs score 1 and identical pairs score 4 (one more than the old list's length):
    /// <code>
    ///                   Brown Beef   Simmer (40 min)   Add Lime   (end)
    /// Soak Beans             5              1              0        0
    /// Brown Beef             5              1              0        0
    /// Simmer (20 min)        1              1              0        0
    /// (end)                  0              0              0        0
    /// </code>
    /// The best total is in the top left: Brown Beef is identical (4) and Simmer was modified (1).
    /// </example>
    private static int[,] ScorePairings<T>(List<T> oldList, List<T> newList, Func<T, T, int> pairScore) {
        // The extra row and column stay 0, because nothing can be paired once a list has run out
        var scores = new int[oldList.Count + 1, newList.Count + 1];

        // Go backwards, because each score is built from the scores of the items after it
        for (var i = oldList.Count - 1; i >= 0; i--) {
            for (var j = newList.Count - 1; j >= 0; j--) {
                var skipOld = scores[i + 1, j]; // oldList[i] was deleted
                var skipNew = scores[i, j + 1]; // newList[j] was added
                var pair = pairScore(oldList[i], newList[j]) + scores[i + 1, j + 1];
                scores[i, j] = Math.Max(pair, Math.Max(skipOld, skipNew));
            }
        }

        return scores;
    }
}

public class CompareModel : PageModel {
    public VersionId? VersionId1 { get; set; }
    public VersionId? VersionId2 { get; set; }

    public string RecipeName { get; set; } = "";


    public List<CompareHelpers.Comparison> StepComparisons { get; set; } = [];
    public List<CompareHelpers.Comparison> IngredientComparisons { get; set; } = [];
    public List<CompareHelpers.Comparison> CommentComparisons { get; set; } = [];

    public List<RecipeVersionDb>? Versions { get; set; }

    public async Task<IActionResult> OnGet(int? id1, int? id2) {
        if (id1 == null || id2 == null) {
            return Page();
        }

        VersionId1 = new VersionId(id1.Value);
        var v1Res = await RecipeService.GetRecipeByVersion(VersionId1);
        if (v1Res == null) {
            return Page();
        }

        RecipeName = v1Res.RecipeMetadata.Name;

        VersionId2 = new VersionId(id2.Value);
        var v2Res = await RecipeService.GetRecipeByVersion(VersionId2);
        if (v2Res == null) {
            return Page();
        }

        Versions = await VersionService.List(VersionId1);

        string? FormatIngredient(RecipeIngredientDb? i) {
            if (i == null) {
                return null;
            }

            var name = i.Optional ? $"{i.Name} (optional)" : i.Name;
            return $"{name} {i.Quantity} {i.Unit}";
        }

        IngredientComparisons = CompareHelpers.CompareUnordered(
            v1Res.Ingredients.OrderBy(i => i.Name).ToList(),
            v2Res.Ingredients.OrderBy(i => i.Name).ToList(),
            (i1, i2) => i1?.Name == i2?.Name,
            (i1, i2) => i1?.Quantity == i2?.Quantity
                && (i1?.Unit ?? "") == (i2?.Unit ?? "")
                && i1?.Optional == i2?.Optional,
            FormatIngredient,
            _ => null);

        // step numbers are stored as text, so "10" would sort before "2"
        StepComparisons = CompareHelpers.CompareOrdered(
            v1Res.Steps.OrderBy(s => int.Parse(s.StepNumber)).ToList(),
            v2Res.Steps.OrderBy(s => int.Parse(s.StepNumber)).ToList(),
            // a renamed step is still the same step if its instructions didn't change
            (s1, s2) => s1?.Name == s2?.Name
                || (!string.IsNullOrWhiteSpace(s1?.Instruction) && s1.Instruction == s2?.Instruction),
            (s1, s2) => s1?.Name == s2?.Name && s1?.Instruction == s2?.Instruction,
            s => s == null ? null : $"{s.StepNumber}. {s.Name}",
            s => s?.Instruction);

        CommentComparisons = CompareHelpers.CompareUnordered(
            v1Res.Comments.OrderByDescending(c => c.Rating).ToList(),
            v2Res.Comments.OrderByDescending(c => c.Rating).ToList(),
            (_, _) => true,
            (_, _) => true,
            c => c == null
                ? null
                : $"Rating: {c.Rating}/5 @ {ViewUtils.FormatDate(c.CreatedAt)}",
            c => c?.Comment);

        return Page();
    }
}