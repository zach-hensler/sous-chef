using System.Diagnostics;
using core;
using Dapper;
using Helpers;
using Npgsql;
using services;
using Xunit;

namespace ServiceTests;

public sealed class BackupScriptTests: Sequential, IDisposable {
    private readonly string _backupDir = Directory.CreateTempSubdirectory("sous-chef-backups").FullName;

    public void Dispose() => Directory.Delete(_backupDir, true);

    [Fact]
    public async Task ShouldRestoreBackup() {
        await Setup.ResetAndSetupDatabase();
        var recipe = await RecipeService.CreateRecipe(Rand.Domain.Requests.CreateRecipeRequest());
        Assert.NotNull(recipe);
        var saved = await RecipeService.GetRecipe(recipe.RecipeId);

        AssertSucceeded(await RunBackup());
        var backup = Assert.Single(ListBackups());

        await using (var conn = await Setup.ResetAndGetDatabase(false)) {
            await conn.ExecuteAsync("CREATE TABLE added_after_backup (id INT)");
        }
        // Postgres can't replace a database while pooled connections to it are open
        NpgsqlConnection.ClearAllPools();
        AssertSucceeded(await Run(
            $"""
            docker exec -i "$CONTAINER" pg_restore --username="$DB_USER" --dbname=template1 \
                --clean --if-exists --create --exit-on-error < "$BACKUP_DIR/{backup}"
            """));

        Assert.Equivalent(saved, await RecipeService.GetRecipe(recipe.RecipeId), strict: true);
        await using var restored = new ConnectionFactory(true).GetConnection();
        Assert.Null(await restored.ExecuteScalarAsync<string?>("SELECT to_regclass('added_after_backup')::text"));
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData("5", 5)]
    public async Task ShouldKeepNewestBackups(string? keep, int expectedCount) {
        var existing = AddOldBackups(31);
        File.WriteAllText(Path.Combine(_backupDir, "notes.txt"), "");

        AssertSucceeded(await RunBackup(keep == null ? null : new() { ["KEEP"] = keep }));

        var remaining = ListBackups();
        Assert.Equal(expectedCount, remaining.Count);
        // The last one is the new backup
        Assert.Equal(existing[^(expectedCount - 1)..], remaining[..^1]);
        Assert.True(File.Exists(Path.Combine(_backupDir, "notes.txt")));
    }

    [Theory]
    [InlineData("CONTAINER", "missing-container")]
    [InlineData("DB_NAME", "missing-database")]
    [InlineData("KEEP", "0")]
    [InlineData("KEEP", "abc")]
    public async Task ShouldDeleteNothingWhenBackupFails(string setting, string value) {
        var existing = AddOldBackups(31);

        var result = await RunBackup(new() { [setting] = value });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Backup failed", result.Output);
        Assert.Equal(existing, ListBackups());
    }

    [Fact]
    public async Task ShouldDeleteNothingWhenCopyIsCutShort() {
        await Setup.ResetAndSetupDatabase();
        var existing = AddOldBackups(31);

        // Bash uses this function instead of the real docker command
        var result = await Run(
            """
            docker() {
                if [[ "$*" == *pg_dump* ]]; then
                    command docker "$@" | { head -c 2000; cat > /dev/null; }
                else
                    command docker "$@"
                fi
            }
            export -f docker
            bash backup.sh
            """);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("the copy is not readable", result.Output);
        Assert.Equal(existing, ListBackups());
    }

    [Fact]
    public async Task ShouldNotCreateMissingFolder() {
        var missingDir = Path.Combine(_backupDir, "unplugged");

        var result = await RunBackup(new() { ["BACKUP_DIR"] = missingDir });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains($"folder {missingDir} does not exist", result.Output);
        Assert.False(Directory.Exists(missingDir));
    }

    private static void AssertSucceeded((int ExitCode, string Output) result) {
        Assert.True(result.ExitCode == 0, result.Output);
    }

    private List<string> AddOldBackups(int count) {
        for (var day = 0; day < count; day++) {
            var date = new DateTime(2020, 1, 1).AddDays(day);
            File.WriteAllText(Path.Combine(_backupDir, $"sous-chef_{date:yyyy-MM-dd}_030000.dump"), "");
        }
        return ListBackups();
    }

    // Includes unfinished backups, so tests notice any that are left behind
    private List<string> ListBackups() {
        return Directory.GetFiles(_backupDir, "sous-chef*")
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private Task<(int ExitCode, string Output)> RunBackup(Dictionary<string, string>? settings = null) {
        return Run("bash backup.sh", settings);
    }

    private async Task<(int ExitCode, string Output)> Run(string command, Dictionary<string, string>? settings = null) {
        var startInfo = new ProcessStartInfo("bash", ["-c", $"exec 2>&1\n{command}"]) {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            Environment = {
                ["BACKUP_DIR"] = _backupDir,
                ["CONTAINER"] = "sous-chef-tests-db",
                ["DB_USER"] = "test-user",
                ["DB_NAME"] = "postgres"
            }
        };
        foreach (var (name, value) in settings ?? []) {
            startInfo.Environment[name] = value;
        }

        using var process = Process.Start(startInfo)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, output);
    }
}
