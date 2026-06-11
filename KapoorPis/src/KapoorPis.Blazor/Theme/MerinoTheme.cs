using MudBlazor;

namespace KapoorPis.Blazor.Theme;

/// <summary>
/// MudBlazor theme in Merino branding. Palette derived from the legacy
/// application's stylesheets (corporate blue #0A61AE, purple #4A3C8C,
/// alert red #B40000 on light greys).
/// </summary>
public static class MerinoTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0A61AE",
            Secondary = "#4A3C8C",
            Tertiary = "#0A61AE",
            AppbarBackground = "#0A61AE",
            AppbarText = "#FFFFFF",
            Error = "#B40000",
            Info = "#0A61AE",
            Background = "#F5F6F8",
            Surface = "#FFFFFF",
            DrawerBackground = "#FFFFFF",
            DrawerText = "#414141",
            DrawerIcon = "#0A61AE",
            TextPrimary = "#1C1C1C",
            TextSecondary = "#5A5A5A"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px",
            DrawerWidthLeft = "260px"
        }
    };
}
