using FluentMigrator;

namespace migrations;

[Migration(11, "Add optional ingredients")]
public class OptionalIngredients: Migration {
    public override void Up() {
        Execute.Sql("ALTER TABLE recipe_ingredients ADD COLUMN optional BOOL NOT NULL DEFAULT false;");
    }

    public override void Down() {
        throw new NotImplementedException();
    }
}
