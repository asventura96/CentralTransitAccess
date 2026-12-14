using UnityEngine;

namespace CentralTransitAccess
{
    public class RenderAsset
    {
        public string Name;
        public PropInfo Prop;
        public BuildingInfo Building;

        public bool IsValid => (Prop != null && Prop.m_mesh != null && Prop.m_material != null)
                            || (Building != null && Building.m_mesh != null && Building.m_material != null);
    }

    public class StationPropRenderer : MonoBehaviour
    {
        private const float MaxRenderDistSqr = 800f * 800f;
        private static GameObject _host;

        public static void Create()
        {
            Destroy();
            _host = new GameObject("CentralTransitAccessRenderer");
            _host.AddComponent<StationPropRenderer>();
        }

        public static void Destroy()
        {
            ProceduralCrossingMesh.Destroy();
            if (_host != null)
            {
                UnityEngine.Object.Destroy(_host);
                _host = null;
            }
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;

            // --- MÓDULO 1: Travessias Compactas (Subterrâneas com cobertura / Passarelas Finas) ---
            float crossingScale = Mathf.Clamp(ModSettings.CrossingScale.value, 0.7f, 1.3f);

            lock (StationDataManager.SyncRoot)
            {
                var list = StationDataManager.Records;
                for (int i = 0; i < list.Count; i++)
                {
                    UnderpassRecord rec = list[i];
                    if ((rec.CenterPos - camPos).sqrMagnitude > MaxRenderDistSqr)
                        continue;

                    if (rec.IsElevated)
                    {
                        ProceduralCrossingMesh.DrawElevatedBridge(rec, crossingScale);
                    }
                    else
                    {
                        float roadDeg = rec.Angle * Mathf.Rad2Deg;
                        ProceduralCrossingMesh.DrawSubwayEntrance(rec.LeftPos, roadDeg, crossingScale);
                        if (rec.HasCenterAccess)
                        {
                            ProceduralCrossingMesh.DrawSubwayEntrance(rec.CenterPos, roadDeg, crossingScale);
                        }
                        ProceduralCrossingMesh.DrawSubwayEntrance(rec.RightPos, roadDeg + 180f, crossingScale);
                    }
                }
            }

            // --- MÓDULO 2: Estações / Pontos personalizados apenas onde há paradas reais ---
            TransitStopScanner.UpdateIfNeeded();

            RenderAsset brtAsset = UnderpassBuilder.BrtCentralAsset;
            RenderAsset tramAsset = UnderpassBuilder.TramCentralAsset;
            RenderAsset lateralAsset = UnderpassBuilder.LateralStopAsset;

            float centralExtra = ModSettings.RotateCentralStops90.value ? 90f : 0f;
            float lateralExtra = ModSettings.RotateLateralStops90.value ? 90f : 0f;

            var stops = TransitStopScanner.Stops;
            for (int i = 0; i < stops.Count; i++)
            {
                StopVisualRecord stop = stops[i];
                if ((stop.Position - camPos).sqrMagnitude > MaxRenderDistSqr)
                    continue;

                RenderAsset asset = null;
                float extraDeg = 0f;

                switch (stop.Category)
                {
                    case StopCategory.CentralBrt:
                        asset = brtAsset;
                        extraDeg = centralExtra;
                        break;
                    case StopCategory.CentralTram:
                        asset = tramAsset;
                        extraDeg = centralExtra;
                        break;
                    case StopCategory.LateralStop:
                        asset = lateralAsset;
                        extraDeg = lateralExtra;
                        break;
                }

                if (asset != null && asset.IsValid)
                {
                    DrawAsset(asset, stop.Position, stop.AngleDeg + extraDeg);
                }
            }
        }

        private static void DrawAsset(RenderAsset asset, Vector3 pos, float angleDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);

            if (asset.Prop != null)
            {
                Matrix4x4 matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                Graphics.DrawMesh(asset.Prop.m_mesh, matrix, asset.Prop.m_material, 0);
            }
            else if (asset.Building != null)
            {
                Matrix4x4 matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                Graphics.DrawMesh(asset.Building.m_mesh, matrix, asset.Building.m_material, 0);

                if (asset.Building.m_subMeshes != null)
                {
                    for (int i = 0; i < asset.Building.m_subMeshes.Length; i++)
                    {
                        BuildingInfo.MeshInfo sub = asset.Building.m_subMeshes[i];
                        if (sub?.m_subInfo == null || sub.m_subInfo.m_mesh == null || sub.m_subInfo.m_material == null)
                            continue;

                        Vector3 subPos = pos + rot * sub.m_position;
                        Quaternion subRot = rot * Quaternion.Euler(0f, sub.m_angle, 0f);
                        Matrix4x4 subMatrix = Matrix4x4.TRS(subPos, subRot, Vector3.one);
                        Graphics.DrawMesh(sub.m_subInfo.m_mesh, subMatrix, sub.m_subInfo.m_material, 0);
                    }
                }
            }
        }
    }
}
