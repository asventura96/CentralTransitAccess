using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class UnderpassBuilder
    {
        private const float MinSpacing = 8.0f;

        private static NetInfo _groundPathInfo;
        private static NetInfo _elevatedPathInfo;
        private static NetInfo _slopePathInfo;
        private static NetInfo _tunnelPathInfo;

        public static RenderAsset BrtCentralAsset { get; private set; }
        public static RenderAsset TramCentralAsset { get; private set; }
        public static RenderAsset LateralStopAsset { get; private set; }

        public static void CachePrefabs()
        {
            if (PrefabCollection<NetInfo>.LoadedCount() == 0)
                return;

            ResolvePedestrianPath(ModSettings.PedestrianPathName.value);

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

            Debug.Log($"[CentralTransitAccess] Cache v0.10: Caminho='{_groundPathInfo?.name ?? "nenhum"}', Elev='{_elevatedPathInfo?.name ?? "nenhum"}', Slope='{_slopePathInfo?.name ?? "nenhum"}', Tunnel='{_tunnelPathInfo?.name ?? "nenhum"}'.");
        }

        public static void ClearCache()
        {
            _groundPathInfo = null;
            _elevatedPathInfo = null;
            _slopePathInfo = null;
            _tunnelPathInfo = null;
            BrtCentralAsset = null;
            TramCentralAsset = null;
            LateralStopAsset = null;
            TransitStopScanner.Clear();
        }

        private static void ResolvePedestrianPath(string preferredName)
        {
            _groundPathInfo = null;
            _elevatedPathInfo = null;
            _slopePathInfo = null;
            _tunnelPathInfo = null;

            string[] candidates =
            {
                preferredName,
                "Pedestrian Pavement",
                "Pedestrian Gravel",
                "Park Path 01"
            };

            uint count = (uint)PrefabCollection<NetInfo>.LoadedCount();
            for (int c = 0; c < candidates.Length; c++)
            {
                string target = candidates[c];
                if (string.IsNullOrEmpty(target)) continue;

                for (uint i = 0; i < count; i++)
                {
                    NetInfo info = PrefabCollection<NetInfo>.GetLoaded(i);
                    if (info == null || !string.Equals(info.name, target, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (info.m_netAI is PedestrianPathAI ai && ai.m_elevatedInfo != null)
                    {
                        _groundPathInfo = info;
                        _elevatedPathInfo = ai.m_elevatedInfo;
                        _slopePathInfo = ai.m_slopeInfo;
                        _tunnelPathInfo = ai.m_tunnelInfo;
                        return;
                    }
                }
            }

            // Fallback: pega qualquer PedestrianPathAI válido com slope/tunnel ou elevated
            for (uint i = 0; i < count; i++)
            {
                NetInfo info = PrefabCollection<NetInfo>.GetLoaded(i);
                if (info?.m_netAI is PedestrianPathAI ai && ai.m_elevatedInfo != null && ai.m_tunnelInfo != null)
                {
                    _groundPathInfo = info;
                    _elevatedPathInfo = ai.m_elevatedInfo;
                    _slopePathInfo = ai.m_slopeInfo;
                    _tunnelPathInfo = ai.m_tunnelInfo;
                    return;
                }
            }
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

        public static bool GetCrossingGeometry(
            ushort segmentId,
            Vector3 hitPosition,
            bool flipDirection,
            out Vector3 leftBase,
            out Vector3 centerBase,
            out Vector3 rightBase,
            out Vector3 leftEntry,
            out Vector3 centerEntry,
            out Vector3 rightEntry,
            out Vector3 rampDir,
            out Vector3 roadRight,
            out bool hasCenterAccess)
        {
            leftBase = centerBase = rightBase = Vector3.zero;
            leftEntry = centerEntry = rightEntry = Vector3.zero;
            rampDir = roadRight = Vector3.zero;
            hasCenterAccess = false;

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

            // Posiciona as rampas externas na borda externa da calçada para não invadir a pista de carros
            float leftOffset = pedLaneCount >= 2 ? minLanePos : -Mathf.Max(roadInfo.m_halfWidth - 1.5f, 4.0f);
            float rightOffset = pedLaneCount >= 2 ? maxLanePos : Mathf.Max(roadInfo.m_halfWidth - 1.5f, 4.0f);

            bool medianExists = pedLaneCount >= 3 && bestCenterDist < (roadInfo.m_halfWidth * 0.45f);
            hasCenterAccess = medianExists && ModSettings.IncludeCenterRamp.value;
            float midOffset = medianExists ? centerLanePos : 0f;

            rampDir = flipDirection ? -dir : dir;
            roadRight = right;

            float rampLen = Mathf.Clamp(ModSettings.RampLength.value, 14f, 36f);

            leftBase = axisPos + right * leftOffset;
            centerBase = axisPos + right * midOffset;
            rightBase = axisPos + right * rightOffset;

            leftEntry = SampleSurface(leftBase - rampDir * rampLen, leftBase.y);
            centerEntry = SampleSurface(centerBase - rampDir * rampLen, centerBase.y);
            rightEntry = SampleSurface(rightBase - rampDir * rampLen, rightBase.y);

            return true;
        }

        private static Vector3 SampleSurface(Vector3 pos, float fallbackY)
        {
            TerrainManager tm = Singleton<TerrainManager>.instance;
            if (tm != null)
            {
                float terrainY = tm.SampleRawHeightSmooth(pos);
                if (Mathf.Abs(terrainY - fallbackY) < 4f)
                {
                    pos.y = terrainY;
                    return pos;
                }
            }
            pos.y = fallbackY;
            return pos;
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
            if (_groundPathInfo == null)
            {
                Debug.LogError("[CentralTransitAccess] Nenhum caminho de pedestres carregado em cache.");
                return false;
            }

            if (!GetCrossingGeometry(
                segmentId,
                hitPosition,
                flipDirection,
                out Vector3 leftBase,
                out Vector3 centerBase,
                out Vector3 rightBase,
                out Vector3 leftEntry,
                out Vector3 centerEntry,
                out Vector3 rightEntry,
                out Vector3 rampDir,
                out Vector3 right,
                out bool hasCenterAccess))
            {
                return false;
            }

            if (FindNearest(centerBase, MinSpacing) != null)
            {
                Debug.Log("[CentralTransitAccess] Já existe uma travessia neste ponto (use Shift+Clique para remover).");
                return false;
            }

            bool elevated = ModSettings.UseElevatedBridge.value;
            float vOffset = Mathf.Clamp(ModSettings.VerticalOffset.value, 6f, 12f);

            NetInfo spanInfo;
            NetInfo rampInfo;
            if (elevated)
            {
                spanInfo = _elevatedPathInfo ?? _groundPathInfo;
                rampInfo = spanInfo;
            }
            else
            {
                spanInfo = _tunnelPathInfo ?? _groundPathInfo;
                rampInfo = _slopePathInfo ?? spanInfo;
            }

            Vector3 deltaY = elevated ? (Vector3.up * vOffset) : (Vector3.down * vOffset);
            Vector3 leftSpan = leftBase + deltaY;
            Vector3 centerSpan = centerBase + deltaY;
            Vector3 rightSpan = rightBase + deltaY;

            NetManager nm = Singleton<NetManager>.instance;
            SimulationManager sim = Singleton<SimulationManager>.instance;
            Randomizer rand = sim.m_randomizer;

            List<ushort> nodeIds = new List<ushort>(6);
            List<ushort> segIds = new List<ushort>(5);

            bool ok = true;
            // Nós de entrada na superfície (calçada esquerda e direita)
            ok &= nm.CreateNode(out ushort nLeftEntry, ref rand, _groundPathInfo, leftEntry, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nRightEntry, ref rand, _groundPathInfo, rightEntry, sim.m_currentBuildIndex++);

            // Nós do nível do túnel (-9m) ou da passarela (+9m)
            ok &= nm.CreateNode(out ushort nLeftSpan, ref rand, spanInfo, leftSpan, sim.m_currentBuildIndex++);
            ok &= nm.CreateNode(out ushort nRightSpan, ref rand, spanInfo, rightSpan, sim.m_currentBuildIndex++);

            ushort nCenterEntry = 0;
            ushort nCenterSpan = 0;
            if (hasCenterAccess)
            {
                ok &= nm.CreateNode(out nCenterEntry, ref rand, _groundPathInfo, centerEntry, sim.m_currentBuildIndex++);
                ok &= nm.CreateNode(out nCenterSpan, ref rand, spanInfo, centerSpan, sim.m_currentBuildIndex++);
            }

            if (!ok)
            {
                Debug.LogError("[CentralTransitAccess] Falha ao criar nós das rampas reais.");
                return false;
            }

            ConfigureSpanNode(nm, nLeftSpan, leftSpan, elevated, vOffset);
            ConfigureSpanNode(nm, nRightSpan, rightSpan, elevated, vOffset);
            nodeIds.AddRange(new[] { nLeftEntry, nRightEntry, nLeftSpan, nRightSpan });

            if (hasCenterAccess)
            {
                ConfigureSpanNode(nm, nCenterSpan, centerSpan, elevated, vOffset);
                nodeIds.Add(nCenterEntry);
                nodeIds.Add(nCenterSpan);
            }

            // 1. Rampas reais paralelas às calçadas externas (superfície -> túnel/passarela)
            if (CreateLink(nm, ref rand, rampInfo, nLeftEntry, nLeftSpan, rampDir, -rampDir, sim, out ushort sL)) segIds.Add(sL);
            if (CreateLink(nm, ref rand, rampInfo, nRightEntry, nRightSpan, rampDir, -rampDir, sim, out ushort sR)) segIds.Add(sR);

            // 2. Rampa central (se houver ilha BRT/VLT) + travessia horizontal
            if (hasCenterAccess)
            {
                if (CreateLink(nm, ref rand, rampInfo, nCenterEntry, nCenterSpan, rampDir, -rampDir, sim, out ushort sC)) segIds.Add(sC);
                if (CreateLink(nm, ref rand, spanInfo, nLeftSpan, nCenterSpan, right, -right, sim, out ushort sLC)) segIds.Add(sLC);
                if (CreateLink(nm, ref rand, spanInfo, nCenterSpan, nRightSpan, right, -right, sim, out ushort sCR)) segIds.Add(sCR);
            }
            else
            {
                if (CreateLink(nm, ref rand, spanInfo, nLeftSpan, nRightSpan, right, -right, sim, out ushort sLR)) segIds.Add(sLR);
            }

            for (int i = 0; i < nodeIds.Count; i++)
                nm.UpdateNode(nodeIds[i]);

            for (int i = 0; i < segIds.Count; i++)
                nm.UpdateSegment(segIds[i]);

            sim.m_randomizer = rand;

            float roadAngle = Mathf.Atan2(rampDir.x, rampDir.z);
            lock (StationDataManager.SyncRoot)
            {
                StationDataManager.Records.Add(new UnderpassRecord
                {
                    LeftPos = leftBase,
                    CenterPos = centerBase,
                    RightPos = rightBase,
                    Angle = roadAngle,
                    HasCenterAccess = hasCenterAccess,
                    NodeIds = nodeIds.ToArray(),
                    SegmentIds = segIds.ToArray(),
                    PropIds = new ushort[0]
                });
            }

            Debug.Log($"[CentralTransitAccess] {(elevated ? "Passarela Elevada" : "Túnel Subterrâneo")} real criado no seg {segmentId} ({(hasCenterAccess ? "Esq + Centro + Dir" : "Esq + Dir")}).");
            return true;
        }

        private static void ConfigureSpanNode(NetManager nm, ushort nodeId, Vector3 pos, bool elevated, float vOffset)
        {
            nm.m_nodes.m_buffer[nodeId].m_position = pos;
            if (elevated)
                nm.m_nodes.m_buffer[nodeId].m_flags &= ~NetNode.Flags.Underground;
            else
                nm.m_nodes.m_buffer[nodeId].m_flags |= NetNode.Flags.Underground;

            nm.m_nodes.m_buffer[nodeId].m_elevation = (byte)Mathf.Clamp(Mathf.RoundToInt(vOffset), 1, 255);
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

