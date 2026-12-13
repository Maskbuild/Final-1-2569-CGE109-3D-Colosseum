using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.Core
{
    /// <summary>
    /// Full-screen black fade overlay for smooth warp/scene transitions.
    /// Auto-creates its own high-priority Canvas + Image if none exists in the scene.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        private static ScreenFader _instance;
        public static ScreenFader Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("ScreenFader");
                    _instance = go.AddComponent<ScreenFader>();
                }
                return _instance;
            }
        }

        private Image _overlayImage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureOverlay();
        }

        public IEnumerator FadeToBlack(float duration)
        {
            EnsureOverlay();
            yield return FadeRoutine(0f, 1f, duration);
        }

        public IEnumerator FadeFromBlack(float duration)
        {
            EnsureOverlay();
            yield return FadeRoutine(1f, 0f, duration);
        }

        public void SetAlpha(float alpha)
        {
            EnsureOverlay();
            Color c = _overlayImage.color;
            c.a = Mathf.Clamp01(alpha);
            _overlayImage.color = c;
        }

        private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
        {
            if (duration <= 0.001f)
            {
                SetAlpha(toAlpha);
                yield break;
            }

            float elapsed = 0f;
            SetAlpha(fromAlpha);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetAlpha(Mathf.Lerp(fromAlpha, toAlpha, t));
                yield return null;
            }

            SetAlpha(toAlpha);
        }

        private void EnsureOverlay()
        {
            if (_overlayImage != null) return;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            gameObject.AddComponent<CanvasScaler>();

            GameObject imgGo = new GameObject("FadeOverlay");
            imgGo.transform.SetParent(transform, false);

            _overlayImage = imgGo.AddComponent<Image>();
            _overlayImage.color = new Color(0f, 0f, 0f, 0f);
            _overlayImage.raycastTarget = false;

            RectTransform rt = _overlayImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
