using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class UnderpassBuilder
    {
        private const float PathDepth = 6.0f;
        private const float StairRun = 1.0f;
        private const float MinSpacing = 6.0f;

        private static NetInfo _pedConnInfo;

        public static RenderAsset BrtCentralAsset { get; private set; }
        public static RenderAsset TramCentralAsset { get; private set; }
        public static RenderAsset LateralStopAsset { get; private set; }

        public static void CachePrefabs()
        {
            if (PrefabCollection<NetInfo>.LoadedCount() == 0)
                return;

            _pedConnInfo = FindLoadedNet(new[]
            {
                "Pedestrian Connection Inside",
                "Pedestrian Connection Underground",
                "Pedestrian Connection"
            });

            BrtCentralAsset = ResolveAssetSetting(ModSettings.BrtCentralStopAsset.value, new[]
            {
                "2486211405.",
                "3786883684.",
                "2863277495.",
                "Bus Stop Large",
                "Bus Stop"
            });

            TramCentralAsset = ResolveAssetSetting(ModSettings.TramCentralStopAsset.value, new[]
            {
                "2863277495.",
                "3786883684.",
                "2486211405.",
                "Tram Stop Large",
                "Tram Stop"
            });

            LateralStopAsset = ResolveAssetSetting(ModSettings.LateralStopAsset.value, new[]
            {
                "Bus Stop Large",
                "Bus Stop Small",
                "Bus Stop"
            });

            Debug.Log($"[CentralTransitAccess] Cache v1.0.0: Rede='{_pedConnInfo?.name ?? "nenhuma"}', BRT='{BrtCentralAsset?.Name ?? "nenhum"}', VLT='{TramCentralAsset?.Name ?? "nenhum"}'.");
        }

        public static void ClearCache()
        {
            _pedConnInfo = null;
            BrtCentralAsset = null;
            TramCentralAsset = null;
            LateralStopAsset = null;
            TransitStopScanner.Clear();
        }

        private static NetInfo FindLoadedNet(string[] candidates)
        {
            uint count = (uint)PrefabCollection<NetInfo>.LoadedCount();
            for (int c = 0; c < candidates.Length; c++)
            {
                string target = candidates[c];
                for (uint i = 0; i < count; i++)
                {
                    NetInfo info = PrefabCollection<NetInfo>.GetLoaded(i);
                    if (info != null && string.Equals(info.name, target, StringComparison.OrdinalIgnoreCase))
                        return info;
                }
            }
            return null;
        }

        private static RenderAsset ResolveAssetSetting(string settingValue, string[] autoCandidates)
        {
            if (string.Equals(settingValue, ModSettings.NoneOption, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!string.IsNullOrEmpty(settingValue) &&
                !string.Equals(settingValue, ModSettings.AutoOption, StringComparison.OrdinalIgnoreCase))
            {
                RenderAsset exact = FindLoadedAssetExact(settingValue);
                if (exact != null) return exact;
            }

            for (int i = 0; i < autoCandidates.Length; i++)
            {
                RenderAsset found = FindLoadedAssetContains(autoCandidates[i]);
                if (found != null) return found;
            }
            return null;
        }

        private static RenderAsset FindLoadedAssetExact(string exactName)
        {
            uint pCount = (uint)PrefabCollection<PropInfo>.LoadedCount();
            for (uint i = 0; i < pCount; i++)
            {
                PropInfo p = PrefabCollection<PropInfo>.GetLoaded(i);
                if (p != null && p.m_mesh != null && string.Equals(p.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return new RenderAsset { Name = p.name, Prop = p };
            }

            uint bCount = (uint)PrefabCollection<BuildingInfo>.LoadedCount();
            for (uint i = 0; i < bCount; i++)
            {
                BuildingInfo b = PrefabCollection<BuildingInfo>.GetLoaded(i);
                if (b != null && b.m_mesh != null && string.Equals(b.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return new RenderAsset { Name = b.name, Building = b };
            }
            return null;
        }

        private static RenderAsset FindLoadedAssetContains(string pattern)
        {
            string lower = pattern.ToLowerInvariant();

            uint pCount = (uint)PrefabCollection<PropInfo>.LoadedCount();
            for (uint i = 0; i < pCount; i++)
            {
                PropInfo p = PrefabCollection<PropInfo>.GetLoaded(i);
                if (p != null && p.m_mesh != null && !string.IsNullOrEmpty(p.name) && p.name.ToLowerInvariant().Contains(lower))
                    return new RenderAsset { Name = p.name, Prop = p };
            }

            uint bCount = (uint)PrefabCollection<BuildingInfo>.LoadedCount();
            for (uint i = 0; i < bCount; i++)
            {
                BuildingInfo b = PrefabCollection<BuildingInfo>.GetLoaded(i);
                if (b != null && b.m_mesh != null && !string.IsNullOrEmpty(b.name) && b.name.ToLowerInvariant().Contains(lower))
                    return new RenderAsset { Name = b.name, Building = b };
            }
            return null;
        }

        public static bool GetCrossingPoints(
            ushort segmentId,
            Vector3 hitPosition,
            bool flipDirection,
            out Vector3 leftPos,
            out Vector3 centerPos,
            out Vector3 rightPos,
            out Vector3 roadDir,
            out Vector3 roadRight,
            out bool hasCenterAccess)
        {
            return GetCrossingPointsInternal(
                segmentId,
                hitPosition,
                flipDirection,
                out leftPos,
                out centerPos,
                out rightPos,
                out roadDir,
                out roadRight,
                out hasCenterAccess,
                out _);
        }

        private static bool GetCrossingPointsInternal(
            ushort segmentId,
            Vector3 hitPosition,
            bool flipDirection,
            out Vector3 leftPos,
            out Vector3 centerPos,
            out Vector3 rightPos,
            out Vector3 roadDir,
            out Vector3 roadRight,
            out bool hasCenterAccess,
            out List<Vector3> allSurfaceConnectPoints)
        {
            leftPos = centerPos = rightPos = roadDir = roadRight = Vector3.zero;
            hasCenterAccess = false;
            allSurfaceConnectPoints = new List<Vector3>();

            NetManager nm = Singleton<NetManager>.instance;
            if (segmentId == 0 || (nm.m_segments.m_buffer[segmentId].m_flags & NetSegment.Flags.Created) == 0)
                return false;

            NetSegment segment = nm.m_segments.m_buffer[segmentId];
            NetInfo roadInfo = segment.Info;
            if (roadInfo == null) return false;

            segment.GetClosestPositionAndDirection(hitPosition, out Vector3 axisPos, out Vector3 dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return false;
            dir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            bool inverted = (segment.m_flags & NetSegment.Flags.Invert) != 0;
            float sign = inverted ? -1f : 1f;

            float minLanePos = float.MaxValue;
            float maxLanePos = float.MinValue;
            float centerLanePos = 0f;
            float bestCenterDist = float.MaxValue;
            List<float> pedOffsets = new List<float>();

            if (roadInfo.m_lanes != null)
            {
                for (int i = 0; i < roadInfo.m_lanes.Length; i++)
                {
                    NetInfo.Lane lane = roadInfo.m_lanes[i];
                    if ((lane.m_laneType & NetInfo.LaneType.Pedestrian) == 0) continue;

                    float p = lane.m_position * sign;
                    pedOffsets.Add(p);

                    if (p < minLanePos) minLanePos = p;
                    if (p > maxLanePos) maxLanePos = p;

                    float absP = Mathf.Abs(p);
                    if (absP < bestCenterDist)
                    {
                        bestCenterDist = absP;
                        centerLanePos = p;
                    }
                }
            }

            float fallbackOffset = Mathf.Max(roadInfo.m_halfWidth - 1.5f, 4.0f);
            float leftOffset = pedOffsets.Count >= 2 ? minLanePos : -fallbackOffset;
            float rightOffset = pedOffsets.Count >= 2 ? maxLanePos : fallbackOffset;

            bool medianExists = pedOffsets.Count >= 3 && bestCenterDist < (roadInfo.m_halfWidth * 0.45f);
            hasCenterAccess = medianExists && ModSettings.IncludeCenterRamp.value;
            float midOffset = medianExists ? centerLanePos : 0f;

            leftPos = axisPos + right * leftOffset;
            centerPos = axisPos + right * midOffset;
            rightPos = axisPos + right * rightOffset;
            roadDir = flipDirection ? -dir : dir;
            roadRight = right;

            // Coleta todas as faixas de pedestres relevantes (ordenadas da esquerda para a direita)
            pedOffsets.Sort();
            for (int i = 0; i < pedOffsets.Count; i++)
            {
                float p = pedOffsets[i];
                bool isOuter = Mathf.Abs(p - leftOffset) < 3.5f || Mathf.Abs(p - rightOffset) < 3.5f;
                bool isCentral = hasCenterAccess && Mathf.Abs(p) < (roadInfo.m_halfWidth * 0.45f);

                if (isOuter || isCentral)
                {
                    Vector3 pt = axisPos + right * p;
                    if (allSurfaceConnectPoints.Count == 0 || (allSurfaceConnectPoints[allSurfaceConnectPoints.Count - 1] - pt).sqrMagnitude > 1.0f)
                    {
                        allSurfaceConnectPoints.Add(pt);
                    }
                }
            }

            if (allSurfaceConnectPoints.Count < 2)
            {
                allSurfaceConnectPoints.Clear();
                allSurfaceConnectPoints.Add(leftPos);
                if (hasCenterAccess) allSurfaceConnectPoints.Add(centerPos);
                allSurfaceConnectPoints.Add(rightPos);
            }

            return true;
        }

        public static UnderpassRecord FindNearest(Vector3 worldPos, float maxDistance)
        {
            UnderpassRecord best = null;
            float bestSqr = maxDistance * maxDistance;

            lock (StationDataManager.SyncRoot)
            {
                var list = StationDataManager.Records;
                for (int i = 0; i < list.Count; i++)
                {
                    UnderpassRecord rec = list[i];
                    float dLeft = (rec.LeftPos - worldPos).sqrMagnitude;
                    float dRight = (rec.RightPos - worldPos).sqrMagnitude;
                    float d = Mathf.Min(dLeft, dRight);
                    if (rec.HasCenterAccess)
                    {
                        d = Mathf.Min(d, (rec.CenterPos - worldPos).sqrMagnitude);
                    }

                    if (d < bestSqr)
                    {
                        bestSqr = d;
                        best = rec;
                    }
                }
            }
            return best;
        }

        public static bool BuildCrossing(ushort segmentId, Vector3 hitPosition, bool flipDirection)
        {
            if (_pedConnInfo == null)
            {
                Debug.LogError("[CentralTransitAccess] Prefab Pedestrian Connection não encontrado em cache.");
                return false;
            }

            if (!GetCrossingPointsInternal(
                segmentId,
                hitPosition,
                flipDirection,
                out Vector3 leftSurface,
                out Vector3 centerSurface,
                out Vector3 rightSurface,
                out Vector3 dir,
                out Vector3 right,
                out bool hasCenterAccess,
                out List<Vector3> connectPoints))
            {
                return false;
            }

            if (FindNearest(centerSurface, MinSpacing) != null)
            {
                Debug.Log("[CentralTransitAccess] Já existe uma travessia neste ponto (use Shift+Clique para remover).");
                return false;
            }

            bool elevated = ModSettings.UseElevatedBridge.value;
            // Rota invisível curta (-2.5m) para o pathfinding sempre preferir a travessia em vez de ir até o semáforo
            Vector3 subOffset = dir * StairRun + Vector3.down * PathDepth;

            NetManager nm = Singleton<NetManager>.instance;
            SimulationManager sim = Singleton<SimulationManager>.instance;
            Randomizer rand = sim.m_randomizer;

            List<ushort> surfNodes = new List<ushort>(connectPoints.Count);
            List<ushort> subNodes = new List<ushort>(connectPoints.Count);
            List<ushort> nodeIds = new List<ushort>(connectPoints.Count * 2);
            List<ushort> segIds = new List<ushort>(connectPoints.Count * 2);

            for (int i = 0; i < connectPoints.Count; i++)
            {
                Vector3 surfPos = connectPoints[i];
                Vector3 subPos = surfPos + subOffset;

                if (!nm.CreateNode(out ushort nSurf, ref rand, _pedConnInfo, surfPos, sim.m_currentBuildIndex++) ||
                    !nm.CreateNode(out ushort nSub, ref rand, _pedConnInfo, subPos, sim.m_currentBuildIndex++))
                {
                    Debug.LogError("[CentralTransitAccess] Falha ao criar nós da travessia.");
                    return false;
                }

                ConfigureUndergroundNode(nm, nSub, subPos);
                surfNodes.Add(nSurf);
                subNodes.Add(nSub);
                nodeIds.Add(nSurf);
                nodeIds.Add(nSub);

                if (CreateLink(nm, ref rand, _pedConnInfo, nSurf, nSub, dir, -dir, sim, out ushort sDrop))
                    segIds.Add(sDrop);
            }

            // Conecta todos os nós subterrâneos em cadeia da esquerda até a direita (passando por todas as faixas centrais)
            for (int i = 0; i < subNodes.Count - 1; i++)
            {
                if (CreateLink(nm, ref rand, _pedConnInfo, subNodes[i], subNodes[i + 1], right, -right, sim, out ushort sSpan))
                    segIds.Add(sSpan);
            }

            for (int i = 0; i < nodeIds.Count; i++)
                nm.UpdateNode(nodeIds[i]);

            for (int i = 0; i < segIds.Count; i++)
                nm.UpdateSegment(segIds[i]);

            // Força a conexão dos nós de superfície com as faixas de pedestres da avenida
            int linkedCount = 0;
            for (int i = 0; i < surfNodes.Count; i++)
            {
                ushort nid = surfNodes[i];
                nm.m_nodes.m_buffer[nid].Info.m_netAI.UpdateLaneConnection(nid, ref nm.m_nodes.m_buffer[nid]);
                if (nm.m_nodes.m_buffer[nid].m_lane != 0)
                    linkedCount++;
            }

            sim.m_randomizer = rand;

            float roadAngle = Mathf.Atan2(dir.x, dir.z);
            lock (StationDataManager.SyncRoot)
            {
                StationDataManager.Records.Add(new UnderpassRecord
                {
                    LeftPos = leftSurface,
                    CenterPos = centerSurface,
                    RightPos = rightSurface,
                    Angle = roadAngle,
                    HasCenterAccess = hasCenterAccess,
                    IsElevated = elevated,
                    NodeIds = nodeIds.ToArray(),
                    SegmentIds = segIds.ToArray(),
                    PropIds = new ushort[0]
                });
            }

            Debug.Log($"[CentralTransitAccess] Travessia criada no seg {segmentId}: {surfNodes.Count} acessos ({linkedCount} conectados à avenida).");
            return true;
        }

        private static void ConfigureUndergroundNode(NetManager nm, ushort nodeId, Vector3 pos)
        {
            nm.m_nodes.m_buffer[nodeId].m_position = pos;
            nm.m_nodes.m_buffer[nodeId].m_flags |= NetNode.Flags.Underground;
            nm.m_nodes.m_buffer[nodeId].m_elevation = (byte)Mathf.Clamp(Mathf.RoundToInt(PathDepth), 1, 255);
        }

        public static bool RemoveUnderpass(UnderpassRecord rec)
        {
            if (rec == null) return false;

            NetManager nm = Singleton<NetManager>.instance;
            PropManager pm = Singleton<PropManager>.instance;

            if (rec.SegmentIds != null)
            {
                for (int i = 0; i < rec.SegmentIds.Length; i++)
                {
                    ushort sid = rec.SegmentIds[i];
                    if (sid != 0 && (nm.m_segments.m_buffer[sid].m_flags & NetSegment.Flags.Created) != 0)
                        nm.ReleaseSegment(sid, false);
                }
            }

            if (rec.NodeIds != null)
            {
                for (int i = 0; i < rec.NodeIds.Length; i++)
                {
                    ushort nid = rec.NodeIds[i];
                    if (nid != 0 && (nm.m_nodes.m_buffer[nid].m_flags & NetNode.Flags.Created) != 0)
                        nm.ReleaseNode(nid);
                }
            }

            if (rec.PropIds != null)
            {
                for (int i = 0; i < rec.PropIds.Length; i++)
                {
                    ushort pid = rec.PropIds[i];
                    if (pid != 0 && (pm.m_props.m_buffer[pid].m_flags & (ushort)PropInstance.Flags.Created) != 0)
                        pm.ReleaseProp(pid);
                }
            }

            lock (StationDataManager.SyncRoot)
            {
                StationDataManager.Records.Remove(rec);
            }

            Debug.Log("[CentralTransitAccess] Travessia removida com sucesso.");
            return true;
        }

        private static bool CreateLink(
            NetManager nm,
            ref Randomizer rand,
            NetInfo info,
            ushort startNode,
            ushort endNode,
            Vector3 startDir,
            Vector3 endDir,
            SimulationManager sim,
            out ushort segmentId)
        {
            uint buildIndex = sim.m_currentBuildIndex++;
            return nm.CreateSegment(out segmentId, ref rand, info, startNode, endNode, startDir, endDir, buildIndex, buildIndex, false);
        }
    }
}


