using EduSystem.Web.Services;
using Microsoft.AspNetCore.Components;

namespace EduSystem.Web.Components.Shared;

public abstract class ReadingComponent : ComponentBase, IDisposable
{
    [Inject] protected ReadingState Reading { get; set; } = default!;

    protected override void OnInitialized() => Reading.Changed += Refresh;

    public void Dispose()
    {
        Reading.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }

    private void Refresh() => InvokeAsync(StateHasChanged);
}
