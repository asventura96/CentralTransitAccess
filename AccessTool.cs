using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CentralTransitAccess
{
    public class AccessTool : ToolBase
    {
        public static AccessTool Instance { get; private set; }

        private ushort _hoveredSegment;
        private Vector3 _hitPosition;
        private bool _validHover;
        private bool _flipDirection;
        private UnderpassRecord _hoveredForDelete;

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
                UnityEngine.Object.Destroy(Instance);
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
            _hoveredForDelete = null;
            ToolbarButton.UpdateVisual(false);
            base.OnDisable();
        }

        private bool IsShiftHeld()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        protected override void OnToolUpdate()
        {
            base.OnToolUpdate();

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HotkeyListener.SuppressPauseFrames = 2;
                ToolsModifierControl.SetTool<DefaultTool>();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                ModSettings.UseElevatedBridge.value = !ModSettings.UseElevatedBridge.value;
                ToolbarButton.UpdateVisual(true);
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _flipDirection = !_flipDirection;
            }

            if (m_toolController.IsInsideUI)
            {
                _validHover = false;
                _hoveredForDelete = null;
                return;
            }

            Ray mouseRay = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastInput input = new RaycastInput(mouseRay, Camera.main.farClipPlane)
            {
                m_netService = new RaycastService(ItemClass.Service.Road, ItemClass.SubService.None, ItemClass.Layer.Default),
                m_ignoreSegmentFlags = NetSegment.Flags.None,
                m_ignoreTerrain = false
            };

            if (RayCast(input, out RaycastOutput output))
            {
                _hitPosition = output.m_hitPos;
                _hoveredSegment = output.m_netSegment;
                _validHover = output.m_netSegment != 0;

                _hoveredForDelete = IsShiftHeld()
                    ? UnderpassBuilder.FindNearest(_hitPosition, 12f)
                    : null;
            }
            else
            {
                _hoveredSegment = 0;
                _validHover = false;
                _hoveredForDelete = null;
            }
        }

        protected override void OnToolGUI(Event e)
        {
            if (m_toolController.IsInsideUI) return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (IsShiftHeld() && _hoveredForDelete != null)
                {
                    UnderpassRecord target = _hoveredForDelete;
                    Singleton<SimulationManager>.instance.AddAction(() =>
                    {
                        UnderpassBuilder.RemoveUnderpass(target);
                    });
                    e.Use();
                }
                else if (!IsShiftHeld() && _validHover && _hoveredSegment != 0)
                {
                    ushort segId = _hoveredSegment;
                    Vector3 pos = _hitPosition;
                    bool flip = _flipDirection;
                    Singleton<SimulationManager>.instance.AddAction(() =>
                    {
                        UnderpassBuilder.BuildCrossing(segId, pos, flip);
                    });
                    e.Use();
                }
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

            OverlayEffect oe = RenderManager.instance.OverlayEffect;
            Color cCreated = new Color(1f, 0.85f, 0.1f, 0.85f);
            Color cDelete = new Color(1f, 0.2f, 0.2f, 0.95f);

            lock (StationDataManager.SyncRoot)
            {
                var list = StationDataManager.Records;
                for (int i = 0; i < list.Count; i++)
                {
                    UnderpassRecord rec = list[i];
                    Color col = (rec == _hoveredForDelete) ? cDelete : cCreated;
                    if (rec.HasCenterAccess)
                        oe.DrawCircle(cameraInfo, col, rec.CenterPos, 2.8f, -1f, 1280f, false, true);
                    oe.DrawCircle(cameraInfo, col, rec.LeftPos, 2.4f, -1f, 1280f, false, true);
                    oe.DrawCircle(cameraInfo, col, rec.RightPos, 2.4f, -1f, 1280f, false, true);
                }
            }

            if (IsShiftHeld() || !_validHover || _hoveredSegment == 0) return;

            if (!UnderpassBuilder.GetCrossingPoints(
                _hoveredSegment,
                _hitPosition,
                _flipDirection,
                out Vector3 leftPos,
                out Vector3 centerPos,
                out Vector3 rightPos,
                out _,
                out _,
                out bool hasCenterAccess))
                return;

            bool elevated = ModSettings.UseElevatedBridge.value;
            Color cSpan = elevated ? new Color(1f, 0.55f, 0f, 0.9f) : new Color(0f, 0.9f, 0.5f, 0.9f);
            Color cAccess = elevated ? new Color(1f, 0.8f, 0.25f, 0.9f) : new Color(0.2f, 0.65f, 1f, 0.9f);

            oe.DrawSegment(cameraInfo, cSpan, new Segment3(leftPos, rightPos), 2.0f, 0f, -1f, 1280f, false, true);
            oe.DrawCircle(cameraInfo, cAccess, leftPos, 2.4f, -1f, 1280f, false, true);
            oe.DrawCircle(cameraInfo, cAccess, rightPos, 2.4f, -1f, 1280f, false, true);

            if (hasCenterAccess)
            {
                oe.DrawCircle(cameraInfo, cSpan, centerPos, 2.8f, -1f, 1280f, false, true);
            }
        }
    }
}
