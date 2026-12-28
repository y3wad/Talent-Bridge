using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Shared;

namespace frontend.Tests;

/// <summary>The focus goes to the title of a new page (D98). The rest is in js/app.js: not out of a field in use.</summary>
public class FocusTitleTests
{
    [Fact]
    public void The_title_gets_the_focus_once_for_each_page()
    {
        using var rig = new FormRig();
        var focus = rig.Render<FocusTitle>(p => p.Add(c => c.RouteData, Page<Login>()));
        Assert.Equal(1, Calls(rig));

        focus.Render(p => p.Add(c => c.RouteData, Page<Login>())); // for example ?expired=1
        Assert.Equal(1, Calls(rig));

        focus.Render(p => p.Add(c => c.RouteData, Page<Register>()));
        Assert.Equal(2, Calls(rig));
    }

    [Fact]
    public void Every_page_is_inside_a_main_element()
    {
        // js/app.js looks there for a field in use. Blazor's own error page has no form.
        var without = Directory.EnumerateFiles(Path.Combine(RazorText.Frontend, "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file) is var source && source.Contains("@page") && !source.Contains("<main"))
            .Select(file => Path.GetFileName(file));

        Assert.Equal(["Error.razor"], without);
    }

    private static RouteData Page<T>() => new(typeof(T), new Dictionary<string, object?>());

    private static int Calls(FormRig rig) => rig.JSInterop.Invocations.Count(call => call.Identifier == "tb.focusTitle");
}
