using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;

namespace CentralTransitAccess
{
    public enum StopCategory
    {
        CentralBrt,
        CentralTram,
        LateralStop
    }

    public struct StopVisualRecord
    {
        public Vector3 Position;
        public float AngleDeg;
        public StopCategory Category;
    }

    public static class TransitStopScanner
    {
        public static readonly List<StopVisualRecord> Stops = new List<StopVisualRecord>();
        private static float _nextScanTime;

        public static void Clear()
        {
            Stops.Clear();
            _nextScanTime = 0f;
        }

        public static void ForceRefresh()
        {
            _nextScanTime = 0f;
        }

        public static void UpdateIfNeeded()
        {
            if (Time.unscaledTime < _nextScanTime)
                return;

            _nextScanTime = Time.unscaledTime + 1.5f;
            ScanAllStops();
        }

        private static void ScanAllStops()
        {
            Stops.Clear();

            TransportManager tm = Singleton<TransportManager>.instance;
            NetManager nm = Singleton<NetManager>.instance;
            if (tm == null || nm == null) return;

            HashSet<ushort> visitedNodes = new HashSet<ushort>();
            TransportLine[] lines = tm.m_lines.m_buffer;
            NetNode[] nodes = nm.m_nodes.m_buffer;
            NetLane[] lanes = nm.m_lanes.m_buffer;
            NetSegment[] segments = nm.m_segments.m_buffer;

            for (int i = 0; i < lines.Length; i++)
            {
                TransportLine line = lines[i];
                if ((line.m_flags & TransportLine.Flags.Created) == 0) continue;
                if ((line.m_flags & TransportLine.Flags.Temporary) != 0) continue;
                if (line.m_stops == 0 || line.Info == null) continue;

                TransportInfo.TransportType tType = line.Info.m_transportType;
                bool isTram = tType == TransportInfo.TransportType.Tram;
                bool isBus = tType == TransportInfo.TransportType.Bus
                          || tType == TransportInfo.TransportType.Trolleybus;

                if (!isTram && !isBus) continue;

                ushort firstStop = line.m_stops;
                ushort stopId = firstStop;
                int guard = 0;

                do
                {
                    if (stopId != 0 && visitedNodes.Add(stopId))
                    {
                        TryAddStop(stopId, isTram, nodes, lanes, segments);
                    }

                    stopId = TransportLine.GetNextStop(stopId);
                    guard++;
                }
                while (stopId != 0 && stopId != firstStop && guard < 1024);
            }
        }

        private static void TryAddStop(
            ushort stopNodeId,
            bool isTram,
            NetNode[] nodes,
            NetLane[] lanes,
            NetSegment[] segments)
        {
            NetNode node = nodes[stopNodeId];
            if ((node.m_flags & NetNode.Flags.Created) == 0) return;

            uint laneId = node.m_lane;
            if (laneId == 0 || laneId >= lanes.Length) return;

            ushort segId = lanes[laneId].m_segment;
            if (segId == 0 || segId >= segments.Length) return;

            NetSegment seg = segments[segId];
            if ((seg.m_flags & NetSegment.Flags.Created) == 0 || seg.Info == null) return;

            Vector3 stopPos = node.m_position;
            seg.GetClosestPositionAndDirection(stopPos, out Vector3 axisPos, out Vector3 dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            float lateralOffset = Vector3.Dot(stopPos - axisPos, right);
            float halfWidth = seg.Info.m_halfWidth;

            // Ilha central fica próxima ao eixo 0 (<= 7.5m e <= 35% da meia-largura da via)
            float centralMaxDist = Mathf.Min(halfWidth * 0.35f, 7.5f);
            bool isCentral = halfWidth >= 12f && Mathf.Abs(lateralOffset) <= centralMaxDist;

            float roadDeg = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float finalDeg;
            StopCategory category;

            if (isCentral)
            {
                category = isTram ? StopCategory.CentralTram : StopCategory.CentralBrt;
                finalDeg = roadDeg + (lateralOffset >= 0f ? 90f : -90f);
            }
            else
            {
                category = StopCategory.LateralStop;
                finalDeg = roadDeg + (lateralOffset >= 0f ? -90f : 90f);
            }

            for (int j = 0; j < Stops.Count; j++)
            {
                if ((Stops[j].Position - stopPos).sqrMagnitude < 6.25f)
                    return;
            }

            Stops.Add(new StopVisualRecord
            {
                Position = stopPos,
                AngleDeg = finalDeg,
                Category = category
            });
        }
    }
}
