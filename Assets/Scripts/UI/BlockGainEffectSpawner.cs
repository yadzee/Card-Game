using DG.Tweening;
using Gameplay.Characters;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public sealed class BlockGainEffectSpawner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Player player;
        [SerializeField] private Enemy enemy;
        [SerializeField] private SpriteRenderer playerVisual;
        [SerializeField] private SpriteRenderer enemyVisual;
        [SerializeField] private Image shieldIconSource;
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private Camera worldCamera;

        [Header("Effect Appearance")]
        [SerializeField] private Vector2 effectSize = new Vector2(220f, 220f);
        [SerializeField, Min(0f)] private float startOffsetY = 90f;

        [Header("Effect Animation")]
        [SerializeField, Min(0.01f)] private float descentDuration = 0.45f;
        [SerializeField, Range(0f, 1f)] private float peakAlpha = 0.9f;
        [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.15f;
        [SerializeField] private Ease descentEase = Ease.OutCubic;
        [SerializeField] private Ease fadeOutEase = Ease.InQuad;

        private RectTransform _canvasRect;
        private EffectInstance _playerEffect;
        private EffectInstance _enemyEffect;

        private sealed class EffectInstance
        {
            public GameObject GameObject;
            public RectTransform RectTransform;
            public CanvasGroup CanvasGroup;
            public Sequence Sequence;
        }

        private void Awake()
        {
            if (targetCanvas != null)
                _canvasRect = targetCanvas.transform as RectTransform;
        }

        private void OnEnable()
        {
            if (player != null)
                player.OnBlockGained += HandlePlayerBlockGained;

            if (enemy != null)
                enemy.OnBlockGained += HandleEnemyBlockGained;
        }

        private void OnDisable()
        {
            if (player != null)
                player.OnBlockGained -= HandlePlayerBlockGained;

            if (enemy != null)
                enemy.OnBlockGained -= HandleEnemyBlockGained;

            HideEffect(_playerEffect);
            HideEffect(_enemyEffect);
        }

        private void HandlePlayerBlockGained(int amount)
        {
            if (amount > 0)
                PlayEffect(ref _playerEffect, playerVisual, "PlayerBlockGainEffect");
        }

        private void HandleEnemyBlockGained(int amount)
        {
            if (amount > 0)
                PlayEffect(ref _enemyEffect, enemyVisual, "EnemyBlockGainEffect");
        }

        private void PlayEffect(ref EffectInstance effect, SpriteRenderer characterVisual, string objectName)
        {
            if (characterVisual == null || shieldIconSource == null || worldCamera == null || _canvasRect == null)
                return;

            if (effect == null)
                effect = CreateEffect(objectName);

            if (effect == null)
                return;

            EffectInstance currentEffect = effect;
            Bounds visualBounds = characterVisual.bounds;
            Vector2 targetPosition = WorldToCanvasPosition(visualBounds.center);
            Vector2 startPosition = targetPosition + Vector2.up * startOffsetY;

            currentEffect.Sequence?.Kill();
            currentEffect.GameObject.SetActive(true);
            currentEffect.RectTransform.sizeDelta = effectSize;
            currentEffect.RectTransform.anchoredPosition = startPosition;
            currentEffect.CanvasGroup.alpha = 0f;
            currentEffect.GameObject.transform.SetAsLastSibling();

            currentEffect.Sequence = DOTween.Sequence()
                .Append(currentEffect.RectTransform.DOAnchorPos(targetPosition, descentDuration).SetEase(descentEase))
                .Join(currentEffect.CanvasGroup.DOFade(peakAlpha, descentDuration).SetEase(descentEase))
                .Append(currentEffect.CanvasGroup.DOFade(0f, fadeOutDuration).SetEase(fadeOutEase))
                .OnComplete(() => currentEffect.CanvasGroup.alpha = 0f);
        }

        private EffectInstance CreateEffect(string objectName)
        {
            GameObject effectObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup)
            );
            effectObject.transform.SetParent(_canvasRect, false);
            effectObject.layer = targetCanvas.gameObject.layer;

            RectTransform rectTransform = effectObject.GetComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.localScale = Vector3.one;
            rectTransform.sizeDelta = effectSize;

            Image image = effectObject.GetComponent<Image>();
            image.sprite = shieldIconSource.sprite;
            Color effectColor = shieldIconSource.color;
            // The source icon fades to alpha 0 while hidden and during its gain animation.
            // Opacity for this effect is controlled by its CanvasGroup instead.
            effectColor.a = 1f;
            image.color = effectColor;
            image.preserveAspect = true;
            image.raycastTarget = false;

            CanvasGroup canvasGroup = effectObject.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            return new EffectInstance
            {
                GameObject = effectObject,
                RectTransform = rectTransform,
                CanvasGroup = canvasGroup
            };
        }

        private Vector2 WorldToCanvasPosition(Vector3 worldPosition)
        {
            Vector2 screenPosition = worldCamera.WorldToScreenPoint(worldPosition);
            Camera canvasCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : targetCanvas.worldCamera;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                screenPosition,
                canvasCamera,
                out Vector2 canvasPosition
            );

            return canvasPosition;
        }

        private static void HideEffect(EffectInstance effect)
        {
            if (effect == null)
                return;

            effect.Sequence?.Kill();
            effect.Sequence = null;
            effect.CanvasGroup.alpha = 0f;
            effect.GameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            DestroyEffect(_playerEffect);
            DestroyEffect(_enemyEffect);
        }

        private static void DestroyEffect(EffectInstance effect)
        {
            if (effect == null || effect.GameObject == null)
                return;

            if (Application.isPlaying)
                Destroy(effect.GameObject);
            else
                DestroyImmediate(effect.GameObject);
        }
    }
}
