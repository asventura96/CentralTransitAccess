using ColossalFramework.UI;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class ToolbarButton
    {
        private static UIButton _button;

        public static void Create()
        {
            Destroy();

            UIView uiView = UIView.GetAView();
            if (uiView == null) return;

            _button = uiView.AddUIComponent(typeof(UIButton)) as UIButton;
            if (_button == null) return;

            _button.name = "CentralTransitAccessButton";
            _button.text = "CTA";
            _button.tooltip = "Central Transit Access (Alt+Shift+C)\nClique em uma via BRT/VLT para criar acesso subterrâneo à ilha central.";
            _button.width = 48f;
            _button.height = 36f;
            _button.normalBgSprite = "ButtonMenu";
            _button.hoveredBgSprite = "ButtonMenuHovered";
            _button.pressedBgSprite = "ButtonMenuPressed";
            _button.focusedBgSprite = "ButtonMenuFocused";
            _button.textColor = Color.white;
            _button.relativePosition = new Vector3(120f, 12f);

            _button.eventClick += (c, p) => AccessTool.Toggle();
        }

        public static void UpdateVisual(bool active)
        {
            if (_button != null)
            {
                _button.textColor = active ? new Color32(0, 230, 140, 255) : Color.white;
            }
        }

        public static void Destroy()
        {
            if (_button != null)
            {
                Object.Destroy(_button.gameObject);
                _button = null;
            }
        }
    }
}
