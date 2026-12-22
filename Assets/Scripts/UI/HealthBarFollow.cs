using UnityEngine;

namespace UI
{
    // Keeps an existing canvas element at its authored offset from a world-space visual.
    internal sealed class HealthBarFollow
    {
        private readonly RectTransform _bar;
        private readonly RectTransform _parent;
        private readonly Transform _visual;
        private readonly Camera _worldCamera;
        private readonly Camera _uiCamera;
        private Vector2 _offset;
        private bool _ready;

        public HealthBarFollow(RectTransform bar, Transform visual, Camera worldCamera)
        {
            _bar = bar;
            _parent = bar != null ? bar.parent as RectTransform : null;
            _visual = visual;
            _worldCamera = worldCamera;

            Canvas canvas = bar != null ? bar.GetComponentInParent<Canvas>() : null;
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            _uiCamera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay
                ? root.worldCamera : null;

            if (_bar == null || _parent == null || _visual == null || _worldCamera == null || root == null)
                return;

            Canvas.ForceUpdateCanvases();
            if (TryGetVisualPosition(out Vector2 position))
            {
                _offset = (Vector2)_bar.localPosition - position;
                _ready = true;
            }
        }

        public void UpdatePosition()
        {
            if (!_ready || _bar == null || _visual == null || _worldCamera == null)
                return;

            if (TryGetVisualPosition(out Vector2 position))
            {
                Vector3 local = _bar.localPosition;
                local.x = position.x + _offset.x;
                local.y = position.y + _offset.y;
                _bar.localPosition = local;
            }
        }

        private bool TryGetVisualPosition(out Vector2 position)
        {
            Vector3 screen = _worldCamera.WorldToScreenPoint(_visual.position);
            position = default;
            return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _parent, screen, _uiCamera, out position);
        }
    }
}
