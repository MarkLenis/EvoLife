using EvoLife.Common;
using UnityEngine;

namespace EvoLife.AI
{
    /// <summary>Scene-level read-only bridge for HUD and presentation carcass counts.</summary>
    public sealed class CarcassCensus : MonoBehaviour, ICarcassCensus
    {
        public int ActiveCarcasses => CarcassFood.ActiveCount;
    }
}
