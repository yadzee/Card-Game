using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace UI
{
    public class CardHoverTween : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Hover Motion")]
        [SerializeField, Min(0f), Tooltip("How far the card moves toward the Main Camera, in world units.")]
        private float hoverForwardDistance = 0.15f;
        [SerializeField, Min(0.01f), Tooltip("Duration of the enter and return animations, in seconds.")]
        private float hoverDuration = 0.14f;
        [SerializeField, Tooltip("Easing used by the enter and return animations.")]
        private Ease hoverEase = Ease.OutQuad;

        [Header("Hover Scale")]
        [SerializeField, Min(1f), Tooltip("Scale multiplier while the pointer is over the card.")]
        private float hoverScale = 1.04f;

        [Header("Render Order")]
        [SerializeField, Min(0), Tooltip("SortingGroup order added while hovered, then restored.")]
        private int sortingOrderBoost = 10;

        private SortingGroup _sortingGroup;
        private Tween _positionTween;
        private Tween _scaleTween;
        private Vector3 _restLocalPosition;
        private Vector3 _restLocalScale;
        private int _restSortingOrder;
        private bool _restPoseCaptured;
        private bool _isPointerOver;

        private void Awake()
        {
            _sortingGroup = GetComponent<SortingGroup>();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            CaptureRestPoseIfNeeded();
            _isPointerOver = true;
            KillTweens();

            if (_sortingGroup != null)
                _sortingGroup.sortingOrder = _restSortingOrder + sortingOrderBoost;

            float duration = Mathf.Max(0.01f, hoverDuration);
            Vector3 targetPosition = _restLocalPosition + GetLocalForwardOffset();

            _positionTween = transform
                .DOLocalMove(targetPosition, duration)
                .SetEase(hoverEase);

            _scaleTween = transform
                .DOScale(_restLocalScale * hoverScale, duration)
                .SetEase(hoverEase);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_restPoseCaptured)
                return;

            _isPointerOver = false;
            AnimateBackToRest();
        }

        private Vector3 GetLocalForwardOffset()
        {
            Camera targetCamera = Camera.main;
            if (targetCamera == null || hoverForwardDistance <= 0f)
                return Vector3.zero;

            Vector3 worldOffset = -targetCamera.transform.forward * hoverForwardDistance;
            return transform.parent != null
                ? transform.parent.InverseTransformVector(worldOffset)
                : worldOffset;
        }

        private void CaptureRestPoseIfNeeded()
        {
            if (_restPoseCaptured)
                return;

            _restLocalPosition = transform.localPosition;
            _restLocalScale = transform.localScale;
            _restSortingOrder = _sortingGroup != null ? _sortingGroup.sortingOrder : 0;
            _restPoseCaptured = true;
        }

        private void AnimateBackToRest()
        {
            KillTweens();

            float duration = Mathf.Max(0.01f, hoverDuration);
            _positionTween = transform
                .DOLocalMove(_restLocalPosition, duration)
                .SetEase(hoverEase)
                .OnComplete(RestoreSortingOrder);

            _scaleTween = transform
                .DOScale(_restLocalScale, duration)
                .SetEase(hoverEase);
        }

        private void RestoreSortingOrder()
        {
            if (!_isPointerOver && _sortingGroup != null)
                _sortingGroup.sortingOrder = _restSortingOrder;
        }

        private void KillTweens()
        {
            _positionTween?.Kill();
            _scaleTween?.Kill();
            _positionTween = null;
            _scaleTween = null;
        }

        private void OnDisable()
        {
            KillTweens();
            _isPointerOver = false;

            if (!_restPoseCaptured)
                return;

            transform.localPosition = _restLocalPosition;
            transform.localScale = _restLocalScale;

            if (_sortingGroup != null)
                _sortingGroup.sortingOrder = _restSortingOrder;

            _restPoseCaptured = false;
        }

        private void OnDestroy()
        {
            KillTweens();
        }
    }
}
