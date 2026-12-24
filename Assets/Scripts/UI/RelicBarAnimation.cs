using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public sealed class RelicBarAnimation : MonoBehaviour
    {
        private enum IntroAnchor { FirstCardDraw, IntroStart }

        [Header("Timing (seconds)")]
        [SerializeField, Tooltip("First Card Draw — от вылета первой карты. Intro Start — от начала боя, включая чёрный экран.")]
        private IntroAnchor introAnchor = IntroAnchor.FirstCardDraw;
        [SerializeField, Min(0f), Tooltip("Секунды от выбранной точки. Для старта до раздачи выбери Intro Start.")]
        private float introStartTime;
        [SerializeField, Min(0f), Tooltip("Секунды от смертельного удара по герою.")]
        private float defeatStartTime;

        [Header("Entrance")]
        [SerializeField, Min(0.01f)] private float slideDuration = 0.85f;
        [SerializeField, Min(0f)] private float cupDelay = 0.43f;
        [SerializeField, Range(0f, 30f)] private float swingAngle = 13f;
        [SerializeField, Min(0f)] private float counterStartTime = 0.83f;
        [SerializeField, Min(0.01f)] private float counterFadeIn = 0.25f;

        [Header("Defeat")]
        [SerializeField, Min(0.01f)] private float fadeDuration = 1.8f;
        [SerializeField, Range(0f, 30f)] private float shakeAngle = 6f;
        [SerializeField, Min(0.01f)] private float counterFadeOut = 0.32f;

        [Header("Scene References")]
        [SerializeField] private CanvasGroup hud;
        [SerializeField] private RectTransform bar;
        [SerializeField] private RectTransform row;
        [SerializeField] private RectTransform cup;
        [SerializeField] private Image icon;
        [SerializeField] private CanvasGroup counter;

        private PlayerHandUI _hand;
        private Sequence _motion;
        private float _barY, _rowY;
        private Quaternion _rotation;
        private Color _color;

        private void Awake()
        {
            _barY = bar.anchoredPosition.y;
            _rowY = row.anchoredPosition.y;
            _rotation = cup.localRotation;
            _color = icon.color;
        }

        public void BeginIntro(PlayerHandUI hand)
        {
            if (!isActiveAndEnabled) return;
            ResetMotion();
            hud.alpha = counter.alpha = 0f;
            if (introAnchor == IntroAnchor.FirstCardDraw && hand != null)
            {
                _hand = hand;
                _hand.OnCardDrawStarted += Enter;
            }
            else Enter();
        }

        private void Enter()
        {
            StopListening();
            // Both rects are anchored to the top. Include the cup's overhang below the row.
            bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, bar.rect.height + 2f);
            row.anchoredPosition = new Vector2(row.anchoredPosition.x,
                Mathf.Max(row.rect.height, cup.rect.height) * row.localScale.y + 2f);
            _motion = DOTween.Sequence();
            _motion.InsertCallback(introStartTime, () => hud.alpha = 1f);
            _motion.Insert(introStartTime, bar.DOAnchorPosY(_barY, slideDuration).SetEase(Ease.OutBack, 1.28f));
            float drop = introStartTime + cupDelay;
            _motion.Insert(drop, row.DOAnchorPosY(_rowY, slideDuration).SetEase(Ease.OutBack, 1.28f));
            _motion.Insert(drop + slideDuration * 0.72f, Swing(swingAngle, 18f, 4f, 1.2f));
            _motion.Insert(introStartTime + counterStartTime, counter.DOFade(1f, counterFadeIn));
        }

        public void BeginDefeat()
        {
            if (!isActiveAndEnabled) return;
            StopListening();
            _motion?.Kill();
            if (hud.alpha <= 0f) return;

            _motion = DOTween.Sequence();
            _motion.Insert(defeatStartTime, Swing(shakeAngle, 72f, 10f, 0.45f));
            _motion.Insert(defeatStartTime, counter.DOFade(0f, counterFadeOut));
            var silhouette = new Color(0f, 0f, 0f, _color.a);
            _motion.Insert(defeatStartTime, icon.DOColor(silhouette, fadeDuration).SetEase(Ease.InOutSine));
            _motion.Insert(defeatStartTime + fadeDuration * 0.5f,
                hud.DOFade(0f, fadeDuration * 0.5f).SetEase(Ease.InOutSine));
        }

        private Tween Swing(float angle, float frequency, float damping, float duration)
        {
            // RumCupUI animates the icon itself when a charge is gained or lost.
            return DOVirtual.Float(0f, duration, duration, t =>
            {
                float z = angle * Mathf.Exp(-damping * t) * Mathf.Sin(frequency * t);
                cup.localRotation = _rotation * Quaternion.Euler(0f, 0f, z);
            }).SetEase(Ease.Linear).OnComplete(() => cup.localRotation = _rotation);
        }

        private void StopListening()
        {
            if (_hand != null) _hand.OnCardDrawStarted -= Enter;
            _hand = null;
        }

        private void ResetMotion()
        {
            StopListening();
            _motion?.Kill();
            _motion = null;
            bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, _barY);
            row.anchoredPosition = new Vector2(row.anchoredPosition.x, _rowY);
            cup.localRotation = _rotation;
            icon.color = _color;
            hud.alpha = counter.alpha = 1f;
        }

        private void OnDisable() => ResetMotion();
    }
}
