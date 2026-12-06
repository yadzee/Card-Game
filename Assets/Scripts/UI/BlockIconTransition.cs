using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class BlockIconTransition : MonoBehaviour
    {
        [Header("Gain")]
        [SerializeField, Min(0f)] private float gainOffsetY = 90f;
        [SerializeField, Min(0.01f)] private float gainDuration = 0.45f;
        [SerializeField] private Ease gainEase = Ease.OutCubic;
        [SerializeField] private Ease gainAlphaEase = Ease.Linear;

        [Header("Loss")]
        [SerializeField, Min(0f)] private float lossOffsetY = 18f;
        [SerializeField, Min(0.01f)] private float lossDuration = 0.15f;
        [SerializeField] private Ease lossEase = Ease.InQuad;
        [SerializeField, Min(0.01f)] private float valueFadeDuration = 0.15f;
        [SerializeField] private Ease valueFadeEase = Ease.OutCubic;

        private Image _image;
        private RectTransform _rectTransform;
        private Sequence _sequence;
        private Vector2 _restPosition;
        private bool _restPositionCaptured;

        private void Awake()
        {
            CacheRestPosition();
        }

        public void SetVisibleImmediately(bool isVisible)
        {
            CacheRestPosition();
            KillSequence();

            if (isVisible)
                gameObject.SetActive(true);

            _rectTransform.anchoredPosition = _restPosition;
            SetAlpha(isVisible ? 1f : 0f);

            if (!isVisible)
                gameObject.SetActive(false);
        }

        public void PlayGain(TMP_Text valueText)
        {
            CacheRestPosition();
            KillSequence();
            gameObject.SetActive(true);

            _rectTransform.anchoredPosition = _restPosition + Vector2.up * gainOffsetY;
            SetAlpha(0f);

            _sequence = DOTween.Sequence()
                .Append(_rectTransform.DOAnchorPos(_restPosition, gainDuration).SetEase(gainEase))
                .Join(_image.DOFade(1f, gainDuration).SetEase(gainAlphaEase));

            if (valueText != null)
            {
                valueText.alpha = 0f;
                _sequence.Join(valueText.DOFade(1f, gainDuration).SetEase(gainAlphaEase));
            }
        }

        public void PlayLoss(TMP_Text valueText, Action onComplete = null)
        {
            CacheRestPosition();

            if (!gameObject.activeSelf)
            {
                onComplete?.Invoke();
                return;
            }

            KillSequence();

            Vector2 targetPosition = _restPosition + Vector2.down * lossOffsetY;
            _sequence = DOTween.Sequence()
                .Append(_rectTransform.DOAnchorPos(targetPosition, lossDuration).SetEase(lossEase))
                .Join(_image.DOFade(0f, lossDuration).SetEase(lossEase));

            if (valueText != null)
                _sequence.Join(valueText.DOFade(0f, valueFadeDuration).SetEase(valueFadeEase));

            _sequence.OnComplete(() =>
            {
                _rectTransform.anchoredPosition = _restPosition;
                gameObject.SetActive(false);
                onComplete?.Invoke();
            });
        }

        private void CacheRestPosition()
        {
            if (_image == null)
                _image = GetComponent<Image>();

            if (_rectTransform == null)
                _rectTransform = transform as RectTransform;

            if (_restPositionCaptured || _rectTransform == null)
                return;

            _restPosition = _rectTransform.anchoredPosition;
            _restPositionCaptured = true;
        }

        private void SetAlpha(float alpha)
        {
            Color color = _image.color;
            color.a = alpha;
            _image.color = color;
        }

        private void KillSequence()
        {
            _sequence?.Kill();
            _sequence = null;
        }

        private void OnDisable()
        {
            KillSequence();
        }

        private void OnDestroy()
        {
            KillSequence();
        }
    }
}
