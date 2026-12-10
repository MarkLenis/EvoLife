using UnityEngine;
using EvoLife.Presentation;

namespace EvoLife.UI
{
    /// <summary>
    /// Resolves the UI face. Kept as the UI-side entry point, but the face itself comes from
    /// <see cref="EvoLifeTheme"/> so the start screen and the HUD never render in two fonts.
    /// </summary>
    public static class HudFont
    {
        public static Font Resolve() => EvoLifeTheme.UiFont;
    }
}
