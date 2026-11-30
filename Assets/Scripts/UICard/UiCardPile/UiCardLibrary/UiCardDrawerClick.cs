using UnityEngine;
using UnityEngine.EventSystems;

namespace Tools.UI.Card
{
    [RequireComponent(typeof(IMouseInput))]
    public class UiCardDrawerClick : MonoBehaviour
    {
        UiPlayerHandUtils CardDrawer { get; set; }
        IMouseInput Input { get; set; }

        void Awake()
        {
            CardDrawer = transform.parent.GetComponentInChildren<UiPlayerHandUtils>();
            Input = GetComponent<IMouseInput>();
            Input.OnPointerClick += DrawCard;
        }

        void OnDestroy()
        {
            if (Input is UnityEngine.Object inputObject && inputObject != null)
                Input.OnPointerClick -= DrawCard;
        }

        void DrawCard(PointerEventData obj) => CardDrawer.DrawCard();
    }
}
