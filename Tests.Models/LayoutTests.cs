using System.Text.RegularExpressions;
using Xunit;

namespace PageTests;

public class LayoutTests {
    private static async Task<string> GetNav() {
        // The create page uses the shared layout and doesn't read from the database
        var html = await TestServer.GetHtml("/Create");
        return Regex.Match(html, "<nav.*?</nav>", RegexOptions.Singleline).Value;
    }

    [Fact]
    public async Task ShouldRenderCollapsedMenuButton() {
        var nav = await GetNav();

        var button = Regex.Match(nav, "<button[^>]*>").Value;
        Assert.Contains("aria-label=\"Menu\"", button);
        Assert.Contains("aria-expanded=\"false\"", button);
        Assert.Contains("aria-controls=\"nav-menu\"", button);
        Assert.Contains("onclick=\"ToggleNavMenu(", button);
    }

    [Fact]
    public async Task ShouldKeepHomeLinkOutsideOfMenu() {
        var nav = await GetNav();

        var menuStart = nav.IndexOf("id=\"nav-menu\"", StringComparison.Ordinal);
        Assert.True(menuStart > 0);
        Assert.Contains("href=\"/\"", nav[..menuStart]);
    }

    [Fact]
    public async Task ShouldRenderWorkingSearchBetweenHomeLinkAndMenu() {
        var nav = await GetNav();

        var search = nav.IndexOf("type=\"search\"", StringComparison.Ordinal);
        Assert.True(search > nav.IndexOf("href=\"/\"", StringComparison.Ordinal));
        Assert.True(search < nav.IndexOf("id=\"nav-menu\"", StringComparison.Ordinal));
        Assert.Contains("hx-get=\"/Index?handler=Search\"", nav);
    }

    [Theory]
    [InlineData("/Wishlist", "Wishlist")]
    [InlineData("/Create", "New")]
    [InlineData("/Stats", "Stats")]
    [InlineData("/Admin", "Admin")]
    public async Task ShouldRenderLabeledLinksInsideOfMenu(string href, string label) {
        var nav = await GetNav();

        var menu = nav[nav.IndexOf("id=\"nav-menu\"", StringComparison.Ordinal)..];
        Assert.Contains($"href=\"{href}\"", menu);
        Assert.Contains($"<span>&nbsp;{label}</span>", menu);
    }
}
