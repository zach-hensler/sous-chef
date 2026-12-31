using core.Models.DbModels;

namespace view;

public static class ViewUtils {
    public static string FormatDate(DateTime? date) {
        return date?.ToShortDateString() ?? "";
    }

    public static string FormatIngredientName(RecipeIngredientDb ingredient) {
        return ingredient.Optional ? $"{ingredient.Name} (optional)" : ingredient.Name;
    }
}

// Try to keep in alphabetical order
public static class ViewIds {
    public static string AdminErrorFeedWrapper = "admin-error-feed-wrapper";
    public static string AdminMigrateButtonWrapper = "admin-migrate-buton";

    public static string CreateIngredientsList = "create-ingredients-list";
    public static string CreateStepList = "create-step-list";
    public static string CreateSaveDialog = "create-save-dialog"; 
    
    public static string NavMenu = "nav-menu";
    public static string NavSearchResults = "nav-search-results";

    public static string WishlistAddDialog = "wishlist-add-dialog";
    public static string WishlistAddWrapper = "wishlist-add-wrapper";
    public static string WishlistEditDialog = "wishlist-edit-dialog";
    public static string WishlistEditWrapper = "wishlist-edit-wrapper";
    public static string WishlistList = "wishlist-list";
}