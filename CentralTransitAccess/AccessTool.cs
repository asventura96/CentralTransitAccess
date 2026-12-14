using ColossalFramework;
using UnityEngine;

namespace CentralTransitAccess
{
    public class AccessTool : ToolBase
    {
        public static AccessTool Instance { get; private set; }

        private ushort _hoveredSegment;
        private Vector3 _hitPosition;
        private bool _validHover;

        public static void Initialize()
        {
            if (Instance != null) return;
            ToolController tc = ToolsModifierControl.toolController;
            if (tc == null) return;

            Instance = tc.gameObject.AddComponent<AccessTool>();
            Instance.enabled = false;
        }

        public static void Destroy()
        {
            if (Instance != null)
            {
                if (ToolsModifierControl.toolController != null && ToolsModifierControl.toolController.CurrentTool == Instance)
                {
                    ToolsModifierControl.SetTool<DefaultTool>();
                }
                Object.Destroy(Instance);
                Instance = null;
            }
        }

        public static void Toggle()
        {
            if (Instance == null) Initialize();
            if (Instance == null || ToolsModifierControl.toolController == null) return;

            if (ToolsModifierControl.toolController.CurrentTool == Instance)
                ToolsModifierControl.SetTool<DefaultTool>();
            else
                ToolsModifierControl.toolController.CurrentTool = Instance;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ToolbarButton.UpdateVisual(true);
        }

        protected override void OnDisable()
        {
            _validHover = false;
            _hoveredSegment = 0;
            ToolbarButton.UpdateVisual(false);
            base.OnDisable();
        }

        protected override void OnToolUpdate()
        {
            base.OnToolUpdate();

            if (m_toolController.IsInsideUI)
            {
                _validHover = false;
                return;
            }

            Ray mouseRay = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastInput input = new RaycastInput(mouseRay, Camera.main.farClipPlane)
            {
                m_netService = new RaycastService(ItemClass.Service.Road, ItemClass.SubService.None, ItemClass.Layer.Default),
                m_ignoreSegmentFlags = NetSegment.Flags.None,
                m_ignoreTerrain = true
            };

            if (RayCast(input, out RaycastOutput output) && output.m_netSegment != 0)
            {
                _hoveredSegment = output.m_netSegment;
                _hitPosition = output.m_hitPos;
                _validHover = true;
            }
            else
            {
                _hoveredSegment = 0;
                _validHover = false;
            }
        }

        protected override void OnToolGUI(Event e)
        {
            if (m_toolController.IsInsideUI) return;

            if (e.type == EventType.MouseDown && e.button == 0 && _validHover && _hoveredSegment != 0)
            {
                ushort segId = _hoveredSegment;
                Vector3 pos = _hitPosition;
                Singleton<SimulationManager>.instance.AddAction(() =>
                {
                    UnderpassBuilder.BuildUnderpass(segId, pos);
                });
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1)
            {
                ToolsModifierControl.SetTool<DefaultTool>();
                e.Use();
            }
        }

        public override void RenderOverlay(RenderManager.CameraInfo cameraInfo)
        {
            base.RenderOverlay(cameraInfo);
            if (!_validHover || _hoveredSegment == 0) return;

            NetSegment segment = Singleton<NetManager>.instance.m_segments.m_buffer[_hoveredSegment];
            segment.GetClosestPositionAndDirection(_hitPosition, out Vector3 centerPos, out Vector3 dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            float offset = Mathf.Max(segment.Info.m_halfWidth - 1.5f, 4.0f);

            Color cCenter = new Color(0f, 0.9f, 0.5f, 0.85f);
            Color cSide = new Color(0.2f, 0.6f, 1f, 0.85f);

            RenderManager.instance.OverlayEffect.DrawCircle(cameraInfo, cCenter, centerPos, 4f, -1f, 1280f, false, true);
            RenderManager.instance.OverlayEffect.DrawCircle(cameraInfo, cSide, centerPos - right * offset, 3f, -1f, 1280f, false, true);
            RenderManager.instance.OverlayEffect.DrawCircle(cameraInfo, cSide, centerPos + right * offset, 3f, -1f, 1280f, false, true);
        }
    }
}
