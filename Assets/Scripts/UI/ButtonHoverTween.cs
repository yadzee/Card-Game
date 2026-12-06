using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    public class ButtonHoverTween : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        [Header("Scale")]
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float pressScale = 0.96f;
        [SerializeField] private float hoverDuration = 0.15f;
        [SerializeField] private float pressDuration = 0.08f;

        [Header("Outline")]
        [SerializeField] private Outline outline;

        private Vector3 _originalScale;
        private Tween _scaleTween;
        private bool _isPointerOver;
        private bool _isPressed;

        private void Awake()
        {
            _originalScale = transform.localScale;

            if (outline == null)
                outline = GetComponent<Outline>();

            SetOutlineVisible(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isPointerOver = true;

            if (_isPressed)
                return;

            AnimateScale(_originalScale * hoverScale, hoverDuration);
            SetOutlineVisible(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPointerOver = false;

            if (!_isPressed)
                AnimateScale(_originalScale, hoverDuration);

            SetOutlineVisible(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            _scaleTween?.Kill();
            SetOutlineVisible(false);

            _scaleTween = DOTween.Sequence()
                .Append(
                    transform.DOScale(_originalScale * pressScale, pressDuration)
                        .SetEase(Ease.OutQuad)
                )
                .Append(
                    transform.DOScale(_originalScale, hoverDuration)
                        .SetEase(Ease.OutQuad)
                )
                .OnComplete(() =>
                {
                    _isPressed = false;

                    if (_isPointerOver)
                        AnimateScale(_originalScale * hoverScale, hoverDuration);

                    SetOutlineVisible(_isPointerOver);
                });
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_isPressed)
                return;

            Vector3 targetScale = _isPointerOver
                ? _originalScale * hoverScale
                : _originalScale;

            AnimateScale(targetScale, hoverDuration);
        }

        private void AnimateScale(Vector3 targetScale, float duration)
        {
            _scaleTween?.Kill();
            _scaleTween = transform.DOScale(targetScale, duration)
                .SetEase(Ease.OutQuad);
        }

        private void SetOutlineVisible(bool isVisible)
        {
            if (outline != null)
                outline.enabled = isVisible;
        }

        private void OnDisable()
        {
            _scaleTween?.Kill();

            _isPointerOver = false;
            _isPressed = false;
            transform.localScale = _originalScale;
            SetOutlineVisible(false);
        }
    }
}