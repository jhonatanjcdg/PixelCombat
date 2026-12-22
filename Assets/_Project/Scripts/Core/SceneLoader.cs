using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Persistent scene loader providing smooth black fade transitions between scenes (GDD §2.2).
    /// </summary>
    public sealed class SceneLoader : MonoBehaviour
    {
        public static SceneLoader Instance { get; private set; }

        [SerializeField] private CanvasGroup fadeCanvasGroup;
        [SerializeField] private float fadeDuration = 0.3f;

        private Coroutine _activeRoutine;

        public bool IsTransitioning { get; private set; }
        public string LastRequestedScene { get; private set; }
        public float FadeDuration => fadeDuration;

        public event Action<string> OnSceneTransitionStarted;
        public event Action<string> OnSceneTransitionCompleted;
        public static event Action OnBeforeSceneTransitionCleanup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
                EnsureFadeOverlay();
            }
        }

        private void OnDestroy()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            IsTransitioning = false;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeForTests(CanvasGroup cg = null, float duration = 0.3f)
        {
            if (Instance == null) Instance = this;
            fadeCanvasGroup = cg;
            fadeDuration = Mathf.Max(0.01f, duration);
            IsTransitioning = false;
            LastRequestedScene = string.Empty;
        }

        public static string ResolveContinueScene(PlayerSaveData save)
        {
            if (save == null || string.IsNullOrWhiteSpace(save.lastSceneName))
            {
                return "02_TownHub";
            }

            if (save.lastSceneName == "00_Boot" || save.lastSceneName == "01_MainMenu")
            {
                return "02_TownHub";
            }

            return save.lastSceneName;
        }

        public void LoadScene(string sceneName, bool useFade = true)
        {
            Time.timeScale = 1f;
            CoopRuntimeBridge.IsLocalInputPaused = false;
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return;
            }

            LastRequestedScene = sceneName;
            OnSceneTransitionStarted?.Invoke(sceneName);

            if (!Application.isPlaying)
            {
                PerformPreLoadCleanup();
                return;
            }

            if (!useFade || fadeCanvasGroup == null || !gameObject.activeInHierarchy || fadeDuration <= 0f)
            {
                PerformPreLoadCleanup();
                IsTransitioning = false;
                if (fadeCanvasGroup != null)
                {
                    fadeCanvasGroup.alpha = 0f;
                    fadeCanvasGroup.blocksRaycasts = false;
                }
                SceneManager.LoadScene(sceneName);
                OnSceneTransitionCompleted?.Invoke(sceneName);
                return;
            }

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
            }
            _activeRoutine = StartCoroutine(TransitionRoutine(sceneName));
        }

        public static void PerformPreLoadCleanup()
        {
            ObjectPool.Instance?.DespawnAllActive();
            OnBeforeSceneTransitionCleanup?.Invoke();
        }

        private IEnumerator TransitionRoutine(string sceneName)
        {
            IsTransitioning = true;
            Time.timeScale = 1f;
            EnsureFadeOverlay();

            if (fadeCanvasGroup != null)
            {
                if (!fadeCanvasGroup.gameObject.activeSelf)
                {
                    fadeCanvasGroup.gameObject.SetActive(true);
                }
                fadeCanvasGroup.blocksRaycasts = true;
                yield return FadeRoutine(0f, 1f, fadeDuration * 0.5f);
            }

            PerformPreLoadCleanup();
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone)
            {
                yield return null;
            }

            if (fadeCanvasGroup != null)
            {
                yield return FadeRoutine(1f, 0f, fadeDuration * 0.5f);
                fadeCanvasGroup.blocksRaycasts = false;
            }

            IsTransitioning = false;
            _activeRoutine = null;
            OnSceneTransitionCompleted?.Invoke(sceneName);
        }

        private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
        {
            if (fadeCanvasGroup == null) yield break;
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);

            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeCanvasGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / safeDuration));
                yield return null;
            }

            fadeCanvasGroup.alpha = toAlpha;
        }

        private void EnsureFadeOverlay()
        {
            if (fadeCanvasGroup != null)
            {
                fadeCanvasGroup.alpha = 0f;
                fadeCanvasGroup.blocksRaycasts = false;
                return;
            }

            var canvasGo = new GameObject("FadeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var imgGo = new GameObject("BlackOverlay", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = imgGo.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;

            fadeCanvasGroup = canvasGo.GetComponent<CanvasGroup>();
            fadeCanvasGroup.alpha = 0f;
            fadeCanvasGroup.blocksRaycasts = false;
        }
    }
}
