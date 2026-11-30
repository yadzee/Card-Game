using UnityEngine;
using UnityEngine.UI;

namespace Tools.UI.Card
{
    /// <summary>
    ///     Notifies the hand when the UI component is changed.
    /// </summary>
    public class UiHandNotify : MonoBehaviour
    {
        private UiPlayerHand[] _cardHands;
        private Button _button;
        private Slider _slider;

        void Awake()
        {
            _cardHands = FindObjectsOfType<UiPlayerHand>();
            _button = GetComponentInChildren<Button>();
            _slider = GetComponentInChildren<Slider>();

            if (_button != null)
                _button.onClick.AddListener(NotifyHandsFromButton);

            if (_slider != null)
                _slider.onValueChanged.AddListener(NotifyHandsFromSlider);
        }

        private void NotifyHands()
        {
            foreach (var hand in _cardHands)
            {
                if (hand != null)
                    hand.NotifyPileChange();
            }
        }

        private void NotifyHandsFromButton() => NotifyHands();

        private void NotifyHandsFromSlider(float value) => NotifyHands();

        private void OnDestroy()
        {
            if (_button != null)
                _button.onClick.RemoveListener(NotifyHandsFromButton);

            if (_slider != null)
                _slider.onValueChanged.RemoveListener(NotifyHandsFromSlider);
        }
    }
}
