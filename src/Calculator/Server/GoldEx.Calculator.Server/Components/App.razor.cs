using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace GoldEx.Calculator.Server.Components;

public partial class App
{
    internal static readonly object PublicOfflineShellKey = new();

    [CascadingParameter] private HttpContext HttpContext { get; set; } = default!;

    private IComponentRenderMode? RenderModeForPage => HttpContext.Request.Path.StartsWithSegments("/Account") ||
                                                        HttpContext.Request.Path.StartsWithSegments("/Error")
        ? null
        : GetRenderMode();

    private IComponentRenderMode GetRenderMode()
    {
        // Offline boot must never negotiate an InteractiveServer circuit.
        if (HttpContext.Items.ContainsKey(PublicOfflineShellKey))
            return RenderMode.InteractiveWebAssembly;

        if (HttpContext.Request.Path.StartsWithSegments("/ssr"))
            return RenderMode.InteractiveServer;

        return new InteractiveAutoRenderMode(true);
    }
}