using System.Data.Common;
using core.Models.DbModels;
using Dapper;

namespace core.Data;

public record RecipeMonthlyCount {
    public required RecipeId RecipeId { get; init; }
    public required string Name { get; init; }
    public required int Count { get; init; }
    public required float AvgScore { get; init; }
}

public record TotalMonthlyCount {
    public required DateOnly MonthStart { get; init; }
    public required int RecipesMadeCount { get; init; }
    public required int VersionsAddedCount { get; init; }
    public required int RecipesAddedCount { get; init; }
}

public static class GetStats {
    public static async Task<List<TotalMonthlyCount>> GetTotalCountsByMonth(DbConnection conn) {
        return (await conn.QueryAsync<TotalMonthlyCount>(
                """
                WITH versions AS (
                    SELECT
                        created_at,
                        row_number() OVER (PARTITION BY recipe_id ORDER BY created_at, version_id) = 1 as is_first
                    FROM recipe_versions
                ),
                events AS (
                    SELECT created_at, 'made' as kind FROM recipe_comments
                    UNION ALL
                    -- a recipe's first version is the recipe being added, later ones are new versions of it
                    SELECT created_at, CASE WHEN is_first THEN 'recipe' ELSE 'version' END as kind FROM versions
                )
                SELECT
                    date_trunc('month', created_at) as MonthStart,
                    count(*) FILTER (WHERE kind = 'made') as RecipesMadeCount,
                    count(*) FILTER (WHERE kind = 'version') as VersionsAddedCount,
                    count(*) FILTER (WHERE kind = 'recipe') as RecipesAddedCount
                FROM events
                GROUP BY MonthStart
                ORDER BY MonthStart;
                """))
            .ToList();
    }
    public static async Task<List<RecipeMonthlyCount>> GetRecentRecipeCounts(int months, DbConnection conn) {
        return (await conn.QueryAsync<RecipeMonthlyCount>(
                $"""
                SELECT r.name, AVG(c.rating) as avg_score, count(*)
                FROM recipe_comments c
                INNER JOIN recipe_versions v on c.version_id = v.version_id
                INNER JOIN recipes r on r.recipe_id = v.recipe_id
                WHERE c.created_at > (now() - INTERVAL '{months} MONTH')
                GROUP BY r.name, r.recipe_id
                ORDER BY count(*) DESC;
                """))
            .ToList();
    }
}