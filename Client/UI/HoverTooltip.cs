using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ImprovedTabUI.UI
{
    internal sealed class HoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Func<string> Text;

        private bool _shown;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Text != null)
            {
                _shown = true;
                UiHelpers.Tooltip(Text());
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        private void OnDisable()
        {
            Hide();
        }

        private void Hide()
        {
            if (_shown)
            {
                _shown = false;
                UiHelpers.Tooltip(null);
            }
        }
    }
}
