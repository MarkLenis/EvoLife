using UnityEngine;
using UnityEngine.SceneManagement;

namespace EvoLife.Presentation
{
    /// <summary>Reloads the active demo scene while preserving the current launch selection.</summary>
    public static class DemoWorldReloader
    {
        public static void ReloadPreservingLaunchState()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
