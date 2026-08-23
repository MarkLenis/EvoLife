using UnityEngine;

namespace EvoLife.Common
{
    /// <summary>
    /// Canonical Unity layers for simulation queries. Decorative colliders must not
    /// share the creature layer used by proximity and attack overlap.
    /// </summary>
    public static class SimulationLayers
    {
        public const string CreatureName = "Creature";
        public const string ResourceNodeName = "ResourceNode";
        public const string WorldStaticName = "WorldStatic";
        public const string DecorName = "Decor";

        public const int CreatureFallback = 8;
        public const int ResourceNodeFallback = 9;
        public const int WorldStaticFallback = 10;
        public const int DecorFallback = 11;

        public static int Creature => Resolve(CreatureName, CreatureFallback);

        public static int ResourceNode => Resolve(ResourceNodeName, ResourceNodeFallback);

        public static int WorldStatic => Resolve(WorldStaticName, WorldStaticFallback);

        public static int Decor => Resolve(DecorName, DecorFallback);

        public static int CreatureMask => Mask(Creature);

        public static void Apply(GameObject go, int layer)
        {
            if (go == null || layer < 0 || layer > 31)
            {
                return;
            }

            go.layer = layer;
        }

        static int Resolve(string name, int fallback)
        {
            var named = LayerMask.NameToLayer(name);
            return named >= 0 ? named : fallback;
        }

        static int Mask(int layer)
        {
            if (layer < 0 || layer > 31)
            {
                return ~0;
            }

            return 1 << layer;
        }
    }
}
