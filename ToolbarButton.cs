using ColossalFramework.UI;
using UnityEngine;

namespace CentralTransitAccess
{
    public class HotkeyListener : MonoBehaviour
    {
        private void Update()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (alt && shift && Input.GetKeyDown(KeyCode.C))
            {
                AccessTool.Toggle();
            }
        }
    }

    public static class ToolbarButton
    {
        private static UIButton _button;
        private static GameObject _hotkeyObj;
        private static bool _dragging;
        private static bool _wasDragged;
        private static Vector2 _dragStartMouse;
        private static Vector3 _dragStartPos;

        public static void Create()
        {
            Destroy();

            UIView uiView = UIView.GetAView();
            if (uiView == null) return;

            _button = uiView.AddUIComponent(typeof(UIButton)) as UIButton;
            if (_button == null) return;

            _button.name = "CentralTransitAccessButton";
            _button.text = "CTA";
            _button.tooltip = "Central Transit Access (Alt+Shift+C)\nArraste para mover o botão\nClique esquerdo na via: criar acesso subterrâneo\nShift + Clique esquerdo: remover acesso\nClique direito / ESC: sair";
            _button.width = 48f;
            _button.height = 36f;
            _button.normalBgSprite = "OptionBase";
            _button.hoveredBgSprite = "OptionBaseHovered";
            _button.pressedBgSprite = "OptionBasePressed";
            _button.focusedBgSprite = "OptionBaseFocused";
            _button.textColor = Color.white;
            _button.relativePosition = new Vector3(120f, 12f);

            _button.eventMouseDown += (c, p) =>
            {
                if (p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _dragging = true;
                    _wasDragged = false;
                    _dragStartMouse = p.position;
                    _dragStartPos = _button.relativePosition;
                }
            };

            _button.eventMouseMove += (c, p) =>
            {
                if (!_dragging) return;
                Vector2 delta = p.position - _dragStartMouse;
                if (delta.sqrMagnitude > 25f)
                {
                    _wasDragged = true;
                }
                if (_wasDragged)
                {
                    float scale = uiView.inputScale;
                    _button.relativePosition = new Vector3(
                        _dragStartPos.x + delta.x / scale,
                        _dragStartPos.y - delta.y / scale,
                        0f);
                }
            };

            _button.eventMouseUp += (c, p) =>
            {
                if (_dragging && !_wasDragged && p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    AccessTool.Toggle();
                }
                _dragging = false;
                _wasDragged = false;
            };

            _hotkeyObj = new GameObject("CentralTransitAccessHotkey");
            _hotkeyObj.AddComponent<HotkeyListener>();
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
            if (_hotkeyObj != null)
            {
                Object.Destroy(_hotkeyObj);
                _hotkeyObj = null;
            }
        }
    }
}
