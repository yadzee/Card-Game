using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UI
{
    /// <summary>Builds the result canvas and reveals its elements relative to card arrival.</summary>
    [Serializable]
    internal sealed class GameOverScreen
    {
        [Serializable]
        private sealed class MessageSettings
        {
            public string text = "ЗАБЕГ ОКОНЧЕН";
            [Min(12f)] public float fontSize = 46f;
            public Vector2 anchorMin = new Vector2(0.48f, 0.59f);
            public Vector2 anchorMax = new Vector2(0.98f, 0.77f);
            [Tooltip("Seconds relative to card arrival. Negative starts during the flight.")]
            public float arrivalOffset;
            [Min(0f)] public float fadeDuration = 0.45f;
        }

        [Serializable]
        private sealed class ButtonSettings
        {
            public string label;
            public Color color;
            public Vector2 offset;
            [Tooltip("Seconds relative to card arrival. Negative starts during the flight.")]
            public float arrivalOffset = 1.5f;
            [Min(0f)] public float fadeDuration = 0.45f;
            public ButtonFlickerSettings hover = new ButtonFlickerSettings();
        }

        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color textColor = new Color(0.98f, 0.88f, 0.72f, 1f);
        [SerializeField] private Color backdropColor = new Color(0f, 0f, 0f, 0.72f);
        [SerializeField, Min(0f)] private float backdropFadeDuration = 0.45f;
        [SerializeField] private MessageSettings message = new MessageSettings();

        [Header("Buttons")]
        [SerializeField] private Vector2 anchor = new Vector2(0.5f, 0.08f);
        [SerializeField] private Vector2 size = new Vector2(270f, 64f);
        [SerializeField, Min(12f)] private float fontSize = 23f;
        [SerializeField] private ButtonSettings restartButton = new ButtonSettings
        {
            label = "Начать бой заново", color = new Color(0.72f, 0.47f, 0.25f, 1f), offset = new Vector2(145f, 0f)
        };
        [SerializeField] private ButtonSettings exitButton = new ButtonSettings
        {
            label = "Выйти", color = new Color(0.35f, 0.35f, 0.35f, 0.7f), offset = new Vector2(-145f, 0f)
        };

        public IEnumerator Show(MonoBehaviour host, Canvas source, Camera camera, SpriteRenderer hero, float flightDuration)
        {
            Image backdrop = CreateCanvas(source, camera, hero);
            var root = backdrop.transform;
            var label = CreateLabel(root, "ResultMessage", message.text, message.fontSize);
            label.anchorMin = message.anchorMin;
            label.anchorMax = message.anchorMax;
            label.offsetMin = label.offsetMax = Vector2.zero;
            var messageGroup = label.gameObject.AddComponent<CanvasGroup>();
            messageGroup.alpha = 0f;

            var exit = CreateButton(root, exitButton, false);
            var restart = CreateButton(root, restartButton, true);
            restart.GetComponent<Button>().onClick.AddListener(RestartScene);

            Coroutine text = host.StartCoroutine(Reveal(messageGroup, flightDuration + message.arrivalOffset, message.fadeDuration));
            Coroutine exitFade = host.StartCoroutine(Reveal(exit, flightDuration + exitButton.arrivalOffset, exitButton.fadeDuration));
            Coroutine restartFade = host.StartCoroutine(Reveal(restart, flightDuration + restartButton.arrivalOffset, restartButton.fadeDuration));

            if (flightDuration > 0f)
                yield return new WaitForSeconds(flightDuration);

            backdrop.raycastTarget = true;
            float elapsed = 0f;
            while (elapsed < backdropFadeDuration)
            {
                elapsed += Time.deltaTime;
                Color color = backdropColor;
                color.a *= Mathf.Clamp01(elapsed / backdropFadeDuration);
                backdrop.color = color;
                yield return null;
            }
            backdrop.color = backdropColor;

            yield return text;
            yield return exitFade;
            yield return restartFade;
        }

        private Image CreateCanvas(Canvas source, Camera camera, SpriteRenderer hero)
        {
            var root = new GameObject("GameOverScreen", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.1f, 1f);
            canvas.overrideSorting = true;
            // Between the combat sprites and the captured card's SortingGroup.
            canvas.sortingLayerID = hero.sortingLayerID;
            canvas.sortingOrder = hero.sortingOrder + 50;

            if (source.TryGetComponent(out CanvasScaler from))
            {
                var to = root.GetComponent<CanvasScaler>();
                to.uiScaleMode = from.uiScaleMode;
                to.referenceResolution = from.referenceResolution;
                to.screenMatchMode = from.screenMatchMode;
                to.matchWidthOrHeight = from.matchWidthOrHeight;
                to.scaleFactor = from.scaleFactor;
                to.referencePixelsPerUnit = from.referencePixelsPerUnit;
            }

            var backdrop = root.GetComponent<Image>();
            backdrop.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, 0f);
            backdrop.raycastTarget = false;
            return backdrop;
        }

        private CanvasGroup CreateButton(Transform parent, ButtonSettings settings, bool interactable)
        {
            var obj = new GameObject(settings.label + "Button", typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(CanvasGroup), typeof(ButtonColorFlicker));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = size;
            rect.anchoredPosition = settings.offset;

            var image = obj.GetComponent<Image>();
            image.color = settings.color;
            var button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;
            obj.GetComponent<ButtonColorFlicker>().Initialize(image, settings.hover);

            var label = CreateLabel(rect, "Label", settings.label, fontSize);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(12f, 4f);
            label.offsetMax = -label.offsetMin;

            var group = obj.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            obj.SetActive(false);
            return group;
        }

        private RectTransform CreateLabel(Transform parent, string name, string text, float size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var label = obj.GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            if (font != null) label.font = font;
            label.color = textColor;
            label.raycastTarget = false;
            return label.rectTransform;
        }

        private static IEnumerator Reveal(CanvasGroup group, float delay, float duration)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            group.gameObject.SetActive(true);
            yield return GameOverSequence.Fade(group, 1f, duration);
            group.interactable = group.blocksRaycasts = true;
        }

        private static void RestartScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
