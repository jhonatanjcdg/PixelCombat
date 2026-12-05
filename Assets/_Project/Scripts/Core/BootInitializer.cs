using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Runs in 00_Boot.unity: verifies core services and transitions smoothly into 01_MainMenu.
    /// </summary>
    public sealed class BootInitializer : MonoBehaviour
    {
        [SerializeField] private string nextSceneName = "01_MainMenu";
        [SerializeField] private float bootDelaySeconds = 0.25f;

        private IEnumerator Start()
        {
            if (bootDelaySeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(bootDelaySeconds);
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetState(GameState.MainMenu);
            }

            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(nextSceneName, useFade: true);
            }
            else
            {
                SceneManager.LoadScene(nextSceneName);
            }
        }
    }
}
