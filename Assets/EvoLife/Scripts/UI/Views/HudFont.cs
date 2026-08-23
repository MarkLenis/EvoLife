using UnityEngine;

namespace EvoLife.UI
{
    /// <summary>
    /// Resolves the built-in UI font. Unity 6 renamed the legacy built-in face from
    /// Arial.ttf to LegacyRuntime.ttf and throws on the old name, so probe both before
    /// falling back to an OS font.
    /// </summary>
    public static class HudFont
    {
        static Font cached;

        public static Font Resolve()
        {
            if (cached != null)
            {
                return cached;
            }

            cached = TryBuiltin("LegacyRuntime.ttf") ?? TryBuiltin("Arial.ttf");
            if (cached == null)
            {
                cached = Font.CreateDynamicFontFromOSFont("Arial", 14);
            }

            return cached;
        }

        static Font TryBuiltin(string resourceName)
        {
            try
            {
                return Resources.GetBuiltinResource<Font>(resourceName);
            }
            catch (System.ArgumentException)
            {
                return null;
            }
        }
    }
}
