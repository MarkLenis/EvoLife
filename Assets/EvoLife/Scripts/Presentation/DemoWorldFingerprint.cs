using System.Globalization;
using EvoLife.Environment;
using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Read-only demo seed + layout tag for HUD display. Set once during bootstrap wiring.
    /// </summary>
    public static class DemoWorldFingerprint
    {
        public static int MasterSeed { get; private set; } = 42;
        public static string LayoutTag { get; private set; } = "----";

        public static void Capture(int masterSeed, SeededWorldLayout layout)
        {
            MasterSeed = masterSeed;
            LayoutTag = FormatLayoutTag(layout);
        }

        public static string FormatHudLabel()
        {
            return "Seed " + MasterSeed.ToString(CultureInfo.InvariantCulture)
                + " · layout " + LayoutTag;
        }

        static string FormatLayoutTag(SeededWorldLayout layout)
        {
            if (layout.WaterSites == null || layout.WaterSites.Count == 0)
            {
                return "----";
            }

            var water = layout.WaterSites[0].Position;
            var herb = layout.HerbivoreClusters != null && layout.HerbivoreClusters.Count > 0
                ? layout.HerbivoreClusters[0].Center
                : Vector3.zero;
            var hash = Mathf.Abs(
                (int)(water.x * 17f + water.z * 31f + herb.x * 13f + herb.z * 23f + MasterSeed * 911));
            return (hash % 10000).ToString("0000", CultureInfo.InvariantCulture);
        }
    }
}
