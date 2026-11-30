using UnityEngine;
using UnityEngine.UI;

public class UiButtonLagrangeSpot : MonoBehaviour
{
    private Button _button;

    void Awake()
    {
        Application.targetFrameRate = 60;
        _button = GetComponent<Button>();
        _button.onClick.AddListener(OpenTwitter);
    }

    void OpenTwitter() => Application.OpenURL("https://twitter.com/LagrangeSpot");

    void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(OpenTwitter);
    }
}
