using System.Data.Common;
using Dapper;

namespace core.Data;

public record RecipeMadeCount {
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
                WITH events AS (
                    SELECT created_at, 'made' as kind FROM recipe_comments
                    UNION ALL
                    SELECT created_at, 'version' as kind FROM recipe_versions
                    UNION ALL
                    -- a recipe is added when its first version is created
                    SELECT min(created_at) as created_at, 'recipe' as kind FROM recipe_versions GROUP BY recipe_id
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
    public static async Task<List<RecipeMadeCount>> GetRecentRecipeCounts(int months, DbConnection conn) {
        return (await conn.QueryAsync<RecipeMadeCount>(
                """
                SELECT r.name, AVG(c.rating) as avg_score, count(*)
                FROM recipe_comments c
                INNER JOIN recipe_versions v on c.version_id = v.version_id
                INNER JOIN recipes r on r.recipe_id = v.recipe_id
                WHERE c.created_at > (now() - make_interval(months => @months))
                GROUP BY r.name, r.recipe_id
                ORDER BY count(*) DESC;
                """,
                new { months }))
            .ToList();
    }
    public static async Task<List<RecipeMadeCount>> GetClassics(int monthsSinceMade, DbConnection conn) {
        return (await conn.QueryAsync<RecipeMadeCount>(
                """
                SELECT r.name, AVG(c.rating) as avg_score, count(*)
                FROM recipe_comments c
                INNER JOIN recipe_versions v on c.version_id = v.version_id
                INNER JOIN recipes r on r.recipe_id = v.recipe_id
                GROUP BY r.name, r.recipe_id
                HAVING MAX(c.created_at) <= (now() - make_interval(months => @monthsSinceMade))
                ORDER BY count(*) DESC, avg_score DESC, r.name
                LIMIT 3;
                """,
                new { monthsSinceMade }))
            .ToList();
    }
}