using ColossalFramework.UI;
using UnityEngine;

namespace CentralTransitAccess
{
    public class HotkeyListener : MonoBehaviour
    {
        public static int SuppressPauseFrames;

        private void Update()
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (alt && shift && Input.GetKeyDown(KeyCode.C))
            {
                AccessTool.Toggle();
            }
        }

        private void LateUpdate()
        {
            if (SuppressPauseFrames > 0)
            {
                SuppressPauseFrames--;
                if (UIView.library != null)
                {
                    UIComponent pauseMenu = UIView.library.Get("PauseMenu");
                    if (pauseMenu != null && pauseMenu.isVisible)
                    {
                        UIView.library.Hide("PauseMenu");
                    }
                }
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
            _button.width = 52f;
            _button.height = 36f;
            _button.normalBgSprite = "OptionBase";
            _button.hoveredBgSprite = "OptionBaseHovered";
            _button.pressedBgSprite = "OptionBasePressed";
            _button.focusedBgSprite = "OptionBaseFocused";
            _button.textColor = Color.white;
            _button.relativePosition = new Vector3(ModSettings.ButtonPosX.value, ModSettings.ButtonPosY.value, 0f);
            UpdateTooltip();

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
                if (_dragging && p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    if (_wasDragged)
                    {
                        ModSettings.ButtonPosX.value = _button.relativePosition.x;
                        ModSettings.ButtonPosY.value = _button.relativePosition.y;
                    }
                    else
                    {
                        AccessTool.Toggle();
                    }
                }
                _dragging = false;
                _wasDragged = false;
            };

            _hotkeyObj = new GameObject("CentralTransitAccessHotkey");
            _hotkeyObj.AddComponent<HotkeyListener>();
        }

        private static void UpdateTooltip()
        {
            if (_button == null) return;
            string modo = ModSettings.UseElevatedBridge.value ? "Passarela Elevada" : "Túnel Subterrâneo";
            _button.tooltip = $"Central Transit Access (Alt+Shift+C)\nModo atual: {modo} (TAB alterna)\nR: inverter sentido das rampas\nClique esquerdo: construir | Shift + Clique: remover\nArraste o botão para mover";
        }

        public static void UpdateVisual(bool active)
        {
            if (_button != null)
            {
                _button.text = "CTA";
                if (!active)
                {
                    _button.textColor = Color.white;
                }
                else
                {
                    bool elev = ModSettings.UseElevatedBridge.value;
                    _button.textColor = elev ? new Color32(255, 175, 45, 255) : new Color32(0, 230, 140, 255);
                }
                UpdateTooltip();
            }
        }

        public static void Destroy()
        {
            if (_button != null)
            {
                UnityEngine.Object.Destroy(_button.gameObject);
                _button = null;
            }
            if (_hotkeyObj != null)
            {
                UnityEngine.Object.Destroy(_hotkeyObj);
                _hotkeyObj = null;
            }
        }
    }
}
