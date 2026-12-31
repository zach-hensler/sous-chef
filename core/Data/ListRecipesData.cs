using System.Data.Common;
using core.Models.ServiceModels;
using Dapper;

namespace core.Data;

public static class ListRecipesData {
    public static async Task<List<ListRecipesResponse.RecipeItem>> Get(ListRecipesRequest request, DbConnection conn) {
        var orderBy = (request.SortStrategy ?? SortStrategies.Recent) switch {
            SortStrategies.Alphabetical => "r.name",
            SortStrategies.Favorites => "AvgScore DESC NULLS LAST",
            SortStrategies.Newest => "MIN(rv.created_at) DESC",
            SortStrategies.Oldest => "MIN(rv.created_at)",
            SortStrategies.Recent => "MAX(c.created_at) DESC NULLS LAST",
            _ => throw new ArgumentOutOfRangeException()
        };
        var categoryFilter = request.CategoryFilter?.ToString();
        var nameFilter = request.NameFilter;
        return (await conn.QueryAsync<ListRecipesResponse.RecipeItem>(
            $"""
                SELECT
                    r.*,
                    MAX(rv.version_id) as LatestVersionId,
                    AVG(c.rating) as AvgScore,
                    MAX(c.created_at) as LastCreated
                FROM recipes r
                INNER JOIN recipe_versions rv ON rv.recipe_id = r.recipe_id
                LEFT JOIN recipe_comments c on rv.version_id = c.version_id
                WHERE (@categoryFilter is null OR r.category = @CategoryFilter)
                    AND (@nameFilter is null OR STRPOS(LOWER(r.name), LOWER(@nameFilter)) > 0)
                GROUP BY r.recipe_id
                ORDER BY {orderBy}
                """,
                new { categoryFilter, nameFilter }))
            .ToList();
    }
}