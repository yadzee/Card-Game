using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    [System.Serializable]
    public sealed class ButtonFlickerSettings
    {
        [Min(0f)] public float frequency = 3f;
        [Range(0f, 1f)] public float intensity = 0.3f;
        [Range(0f, 1f), Tooltip("Brightness added on hover. Limited by Intensity. 0.3 starts at 130%.")]
        public float startIntensity = 0.3f;
        [Tooltip("Time to blend from the starting intensity into the flicker.")]
        [Min(0f)] public float fadeInDuration = 0.12f;
        [Min(0f)] public float fadeOutDuration = 0.18f;
    }

    public sealed class ButtonColorFlicker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Image _image;
        private ButtonFlickerSettings _settings;
        private Color _baseColor;
        private float _phase;
        private float _strength;
        private float _hoverElapsed;
        private float _startIntensity;
        private float _currentIntensity;
        private float _exitIntensity;
        private bool _hovered;

        public void Initialize(Image image, ButtonFlickerSettings settings)
        {
            _image = image;
            _settings = settings ?? new ButtonFlickerSettings();
            if (_image != null)
                _baseColor = _image.color;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_image != null && _strength <= 0f)
                _baseColor = _image.color;
            _hovered = true;
            if (_settings == null)
                return;

            _startIntensity = Mathf.Clamp(_settings.startIntensity, 0f, _settings.intensity);
            float ratio = _settings.intensity > 0f ? _startIntensity / _settings.intensity : 0f;
            // Choose the descending half of the wave at the requested brightness.
            _phase = 1f - Mathf.Acos(Mathf.Clamp(1f - 2f * ratio, -1f, 1f)) / (2f * Mathf.PI);
            _hoverElapsed = 0f;
            _strength = 1f;
            _currentIntensity = _startIntensity;
            ApplyBrightness(1f + _currentIntensity);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _exitIntensity = _currentIntensity;
        }

        private void Update()
        {
            if (_image == null || _settings == null)
                return;
            if (!_hovered && _strength <= 0f)
                return;

            if (_hovered)
            {
                _hoverElapsed += Time.unscaledDeltaTime;
                _phase = Mathf.Repeat(_phase + Time.unscaledDeltaTime * _settings.frequency, 1f);
                float pulse = (1f - Mathf.Cos(_phase * Mathf.PI * 2f)) * 0.5f;
                float blend = _settings.fadeInDuration <= 0f ? 1f :
                    Mathf.Clamp01(_hoverElapsed / _settings.fadeInDuration);
                _currentIntensity = Mathf.Lerp(_startIntensity, pulse * _settings.intensity, blend);
            }
            else
            {
                _strength = _settings.fadeOutDuration <= 0f ? 0f :
                    Mathf.MoveTowards(_strength, 0f, Time.unscaledDeltaTime / _settings.fadeOutDuration);
                _currentIntensity = _exitIntensity * _strength;
            }

            if (_strength <= 0f)
            {
                _image.color = _baseColor;
                return;
            }

            ApplyBrightness(1f + _currentIntensity);
        }

        private void ApplyBrightness(float brightness)
        {
            if (_image == null)
                return;

            _image.color = new Color(
                Mathf.Clamp01(_baseColor.r * brightness),
                Mathf.Clamp01(_baseColor.g * brightness),
                Mathf.Clamp01(_baseColor.b * brightness),
                _baseColor.a);
        }

        private void OnDisable()
        {
            _hovered = false;
            _strength = 0f;
            _phase = 0f;
            _currentIntensity = 0f;
            if (_image != null)
                _image.color = _baseColor;
        }
    }
}
