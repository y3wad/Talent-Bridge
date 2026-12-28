using Microsoft.AspNetCore.Components;
using TalentBridge.Services;

namespace TalentBridge.Components.Shared;

/// <summary>
/// The base of every page and component with text (D95): <c>@inherits TranslatedComponent</c> gives it <see cref="L"/>
/// and redraws it when the language changes. Only the text is redrawn: what the visitor typed, open menus and the
/// current step stay. Clean up in <see cref="OnDispose"/>, not in a Dispose method of its own.
/// </summary>
public abstract class TranslatedComponent : ComponentBase, IDisposable
{
    private bool listening;

    [Inject] protected LanguageState L { get; set; } = default!;

    // Here and not in OnInitialized, so a component that overrides OnInitialized cannot forget to call the base.
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!listening)
        {
            listening = true;
            L.Changed += OnLanguageChanged;
        }
        return base.SetParametersAsync(parameters);
    }

    private void OnLanguageChanged() => InvokeAsync(StateHasChanged);

    protected virtual void OnDispose() { }

    public void Dispose()
    {
        L.Changed -= OnLanguageChanged;
        OnDispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>The same for layouts: <c>@inherits TranslatedLayout</c>, with the page in <see cref="Body"/>.</summary>
public abstract class TranslatedLayout : TranslatedComponent
{
    [Parameter] public RenderFragment? Body { get; set; }
}
