using System.Text.RegularExpressions;
using FluentAssertions;

namespace Lifepoint.UnitTests.Web;

/// <summary>
/// On phones, each table row becomes a card whose cells show their column name from <c>data-label</c>. Those labels
/// repeat the column headers, so this keeps them from drifting apart when a header is renamed.
/// </summary>
public partial class StackedTableLabelsTests
{
    public static TheoryData<string> Pages() => new()
    {
        "Admin/Doctors.razor",
        "Admin/Specialties.razor",
        "Admin/Staff.razor",
        "FrontDesk/Patients.razor",
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_column_but_the_lead_and_actions_has_a_label_matching_its_header(string page)
    {
        var markup = File.ReadAllText(Path.Combine(PagesDirectory(), page));
        markup.Should().Contain("adm-table--stack", "the table should opt into the phone layout");

        var headers = HeaderCell().Matches(markup).Select(m => m.Groups[1].Value.Trim()).ToList();
        var labels = DataLabel().Matches(markup).Select(m => m.Groups[1].Value).ToList();

        // The first header is the lead cell (the card's heading) and has no label; the rest match in order.
        labels.Should().Equal(headers.Skip(1));
        markup.Should().Contain("<td data-lead");
    }

    private static string PagesDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Lifepoint.sln")))
            dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("Lifepoint.sln not found"),
            "src", "Lifepoint.Web", "Components", "Pages");
    }

    /// <summary>A visible column header; the actions header holds only a visually hidden span and doesn't match.</summary>
    [GeneratedRegex("""<th scope="col">([^<]+)</th>""")]
    private static partial Regex HeaderCell();

    [GeneratedRegex("""data-label="([^"]+)"[^>]*>""")]
    private static partial Regex DataLabel();
}
