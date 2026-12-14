using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class UnderpassBuilder
    {
        private const float Depth = 6.0f;
        private const float StairRun = 2.0f;
        private const float MinSpacing = 6.0f;

        private static NetInfo _pedConnInfo;
        private static PropInfo _shelterPropInfo;
        private static PropInfo _accessPropInfo;

        public static void CachePrefabs()
        {
            // Prioriza 'Pedestrian Connection Inside' porque não gruda os nós na altura do terreno
            _pedConnInfo = FindLoadedNet(new[]
            {
                "Pedestrian Connection Inside",
                "Pedestrian Connection Underground",
                "Pedestrian Connection",
                "Pedestrian Pavement"
            });

            _shelterPropInfo = FindLoadedProp(new[]
            {
                "Bus Stop Large",
                "Bus Stop Small",
                "Bus Stop",
                "Tram Stop Large",
                "Tram Stop Small",
                "Sightseeing Bus Stop"
            });

            _accessPropInfo = FindLoadedProp(new[]
            {
                "Bus Stop Small",
                "Bus Stop",
                "Information Booth",
                "Bollard"
            });

            Debug.Log($"[CentralTransitAccess] Cache concluído. Rede: '{_pedConnInfo?.name ?? "nenhuma"}', Abrigo: '{_shelterPropInfo?.name ?? "nenhum"}', Acesso: '{_accessPropInfo?.name ?? "nenhum"}'.");
        }

        public static void ClearCache()
        {
            _pedConnInfo = null;
            _shelterPropInfo = null;
            _accessPropInfo = null;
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

        private static PropInfo FindLoadedProp(string[] candidates)
        {
            uint count = (uint)PrefabCollection<PropInfo>.LoadedCount();
            for (int c = 0; c < candidates.Length; c++)
            {
                string target = candidates[c];
                for (uint i = 0; i < count; i++)
                {
                    PropInfo info = PrefabCollection<PropInfo>.GetLoaded(i);
                    if (info != null && string.Equals(info.name, target, StringComparison.OrdinalIgnoreCase))
                        return info;
                }
            }
            return null;
        }

        public static bool GetPedestrianPositions(
            ushort segmentId,
            Vector3 hitPosition,
            out Vector3 leftPos,
            out Vector3 centerPos,
            out Vector3 rightPos,
            out Vector3 roadDir,
            out Vector3 roadRight)
        {
            leftPos = centerPos = rightPos = roadDir = roadRight = Vector3.zero;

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
            int pedLaneCount = 0;

            if (roadInfo.m_lanes != null)
            {
                for (int i = 0; i < roadInfo.m_lanes.Length; i++)
                {
                    NetInfo.Lane lane = roadInfo.m_lanes[i];
                    if ((lane.m_laneType & NetInfo.LaneType.Pedestrian) == 0) continue;

                    float p = lane.m_position * sign;
                    pedLaneCount++;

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
            float leftOffset = pedLaneCount >= 2 ? minLanePos : -fallbackOffset;
            float rightOffset = pedLaneCount >= 2 ? maxLanePos : fallbackOffset;
            float midOffset = (pedLaneCount >= 3 && bestCenterDist < (roadInfo.m_halfWidth * 0.5f)) ? centerLanePos : 0f;

            leftPos = axisPos + right * leftOffset;
            centerPos = axisPos + right * midOffset;
            rightPos = axisPos + right * rightOffset;
            roadDir = dir;
            roadRight = right;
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
                    float dCenter = (rec.CenterPos - worldPos).sqrMagnitude;
                    float dLeft = (rec.LeftPos - worldPos).sqrMagnitude;
                    float dRight = (rec.RightPos - worldPos).sqrMagnitude;
                    float d = Mathf.Min(dCenter, Mathf.Min(dLeft, dRight));

                    if (d < bestSqr)
                    {
                        bestSqr = d;
                        best = rec;
                    }
                }
            }
            return best;
        }

        public static bool BuildUnderpass(ushort segmentId, Vector3 hitPosition)
        {
            if (_pedConnInfo == null)
            {
                Debug.LogError("[CentralTransitAccess] Prefab de rede não está em cache.");
                return false;
            }

            if (!GetPedestrianPositions(
                segmentId,
                hitPosition,
                out Vector3 leftSurface,
                out Vector3 centerSurface,
                out Vector3 rightSurface,
                out Vector3 dir,
                out Vector3 right))
            {
                return false;
            }

            if (FindNearest(centerSurface, MinSpacing) != null)
            {
                Debug.Log("[CentralTransitAccess] Já existe uma passagem neste ponto (use Shift+Clique para remover).");
                return false;
            }

            Vector3 stairOffset = dir * StairRun + Vector3.down * Depth;
            Vector3 leftSub = leftSurface + stairOffset;
            Vector3 centerSub = centerSurface + stairOffset;
            Vector3 rightSub = rightSurface + stairOffset;

            NetManager nm = Singleton<NetManager>.instance;
            SimulationManager sim = Singleton<SimulationManager>.instance;
            Randomizer rand = sim.m_randomizer;

            bool ok = true;
            ok &= nm.CreateNode(out ushort nLeftTop, ref rand, _pedConnInfo, leftSurface, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nCenterTop, ref rand, _pedConnInfo, centerSurface, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nRightTop, ref rand, _pedConnInfo, rightSurface, sim.m_currentBuildIndex++);

            ok &= nm.CreateNode(out ushort nLeftBot, ref rand, _pedConnInfo, leftSub, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nCenterBot, ref rand, _pedConnInfo, centerSub, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nRightBot, ref rand, _pedConnInfo, rightSub, sim.m_currentBuildIndex++);

            if (!ok)
            {
                Debug.LogError("[CentralTransitAccess] Falha ao criar nós da passagem subterrânea.");
                return false;
            }

            // Garante que os 3 nós inferiores fiquem marcados como subterrâneos na profundidade exata
            ForceUndergroundNode(nm, nLeftBot, leftSub);
            ForceUndergroundNode(nm, nCenterBot, centerSub);
            ForceUndergroundNode(nm, nRightBot, rightSub);

            List<ushort> segIds = new List<ushort>(5);
            if (CreateLink(nm, ref rand, _pedConnInfo, nLeftTop, nLeftBot, dir, -dir, sim, out ushort s1)) segIds.Add(s1);
            if (CreateLink(nm, ref rand, _pedConnInfo, nCenterTop, nCenterBot, dir, -dir, sim, out ushort s2)) segIds.Add(s2);
            if (CreateLink(nm, ref rand, _pedConnInfo, nRightTop, nRightBot, dir, -dir, sim, out ushort s3)) segIds.Add(s3);
            if (CreateLink(nm, ref rand, _pedConnInfo, nLeftBot, nCenterBot, right, -right, sim, out ushort s4)) segIds.Add(s4);
            if (CreateLink(nm, ref rand, _pedConnInfo, nCenterBot, nRightBot, right, -right, sim, out ushort s5)) segIds.Add(s5);

            nm.UpdateNode(nLeftTop);
            nm.UpdateNode(nCenterTop);
            nm.UpdateNode(nRightTop);
            nm.UpdateNode(nLeftBot);
            nm.UpdateNode(nCenterBot);
            nm.UpdateNode(nRightBot);

            List<ushort> propIds = new List<ushort>(3);
            float roadAngle = Mathf.Atan2(dir.x, dir.z);
            PropManager pm = Singleton<PropManager>.instance;

            if (_shelterPropInfo != null && pm.CreateProp(out ushort pCenter, ref rand, _shelterPropInfo, centerSurface, roadAngle, true))
                propIds.Add(pCenter);

            if (_accessPropInfo != null)
            {
                if (pm.CreateProp(out ushort pLeft, ref rand, _accessPropInfo, leftSurface, roadAngle + Mathf.PI * 0.5f, true))
                    propIds.Add(pLeft);
                if (pm.CreateProp(out ushort pRight, ref rand, _accessPropInfo, rightSurface, roadAngle - Mathf.PI * 0.5f, true))
                    propIds.Add(pRight);
            }

            sim.m_randomizer = rand;

            lock (StationDataManager.SyncRoot)
            {
                StationDataManager.Records.Add(new UnderpassRecord
                {
                    LeftPos = leftSurface,
                    CenterPos = centerSurface,
                    RightPos = rightSurface,
                    NodeIds = new[] { nLeftTop, nCenterTop, nRightTop, nLeftBot, nCenterBot, nRightBot },
                    SegmentIds = segIds.ToArray(),
                    PropIds = propIds.ToArray()
                });
            }

            Debug.Log($"[CentralTransitAccess] Passagem subterrânea (-{Depth}m) criada no seg {segmentId} ({segIds.Count} segs, {propIds.Count} props).");
            return true;
        }

        private static void ForceUndergroundNode(NetManager nm, ushort nodeId, Vector3 pos)
        {
            nm.m_nodes.m_buffer[nodeId].m_position = pos;
            nm.m_nodes.m_buffer[nodeId].m_flags |= NetNode.Flags.Underground;
            nm.m_nodes.m_buffer[nodeId].m_elevation = (byte)Mathf.Clamp(Mathf.RoundToInt(Depth), 1, 255);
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

            Debug.Log("[CentralTransitAccess] Passagem subterrânea e props removidos com sucesso.");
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
