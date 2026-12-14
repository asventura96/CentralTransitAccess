using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class UnderpassBuilder
    {
        private const float Depth = 6.0f;

        public static bool BuildUnderpass(ushort segmentId, Vector3 hitPosition)
        {
            NetManager netManager = Singleton<NetManager>.instance;
            if (segmentId == 0 || (netManager.m_segments.m_buffer[segmentId].m_flags & NetSegment.Flags.Created) == 0)
                return false;

            NetSegment segment = netManager.m_segments.m_buffer[segmentId];
            NetInfo roadInfo = segment.Info;
            if (roadInfo == null) return false;

            NetInfo pedConn = PrefabCollection<NetInfo>.FindLoaded("Pedestrian Connection");
            if (pedConn == null)
            {
                Debug.LogError("[CentralTransitAccess] Prefab 'Pedestrian Connection' não encontrado.");
                return false;
            }

            // Calcula o ponto exato no eixo central do segmento mais próximo do clique
            segment.GetClosestPositionAndDirection(hitPosition, out Vector3 centerPos, out Vector3 dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return false;
            dir.Normalize();

            // Vetor perpendicular apontando para a calçada direita/esquerda
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

            // Distância do centro até o meio das calçadas externas
            float sidewalkOffset = Mathf.Max(roadInfo.m_halfWidth - 1.5f, 4.0f);

            Vector3 leftSurface = centerPos - right * sidewalkOffset;
            Vector3 rightSurface = centerPos + right * sidewalkOffset;

            Vector3 leftSub = leftSurface + Vector3.down * Depth;
            Vector3 centerSub = centerPos + Vector3.down * Depth;
            Vector3 rightSub = rightSurface + Vector3.down * Depth;

            SimulationManager sim = Singleton<SimulationManager>.instance;
            Randomizer rand = sim.m_randomizer;

            // Cria os 6 nós (3 na superfície + 3 no subsolo a -6m)
            bool ok = true;
            ok &= netManager.CreateNode(out ushort nLeftTop, ref rand, pedConn, leftSurface, sim.m_currentBuildIndex++);
            ok &= netManager.CreateNode(out ushort nCenterTop, ref rand, pedConn, centerPos, sim.m_currentBuildIndex++);
            ok &= netManager.CreateNode(out ushort nRightTop, ref rand, pedConn, rightSurface, sim.m_currentBuildIndex++);

            ok &= netManager.CreateNode(out ushort nLeftBot, ref rand, pedConn, leftSub, sim.m_currentBuildIndex++);
            ok &= netManager.CreateNode(out ushort nCenterBot, ref rand, pedConn, centerSub, sim.m_currentBuildIndex++);
            ok &= netManager.CreateNode(out ushort nRightBot, ref rand, pedConn, rightSub, sim.m_currentBuildIndex++);

            if (!ok)
            {
                Debug.LogError("[CentralTransitAccess] Falha ao criar nós da passagem subterrânea.");
                return false;
            }

            // Ligações verticais (escadas/elevadores invisíveis)
            CreateLink(netManager, ref rand, pedConn, nLeftTop, nLeftBot, Vector3.down, Vector3.up, sim);
            CreateLink(netManager, ref rand, pedConn, nCenterTop, nCenterBot, Vector3.down, Vector3.up, sim);
            CreateLink(netManager, ref rand, pedConn, nRightTop, nRightBot, Vector3.down, Vector3.up, sim);

            // Túnel horizontal ligando esquerda -> centro -> direita
            CreateLink(netManager, ref rand, pedConn, nLeftBot, nCenterBot, right, -right, sim);
            CreateLink(netManager, ref rand, pedConn, nCenterBot, nRightBot, right, -right, sim);

            sim.m_randomizer = rand;

            Debug.Log($"[CentralTransitAccess] Acesso subterrâneo criado no segmento {segmentId} (largura/2 = {roadInfo.m_halfWidth}m).");
            return true;
        }

        private static void CreateLink(
            NetManager nm,
            ref Randomizer rand,
            NetInfo info,
            ushort startNode,
            ushort endNode,
            Vector3 startDir,
            Vector3 endDir,
            SimulationManager sim)
        {
            uint buildIndex = sim.m_currentBuildIndex++;
            nm.CreateSegment(out _, ref rand, info, startNode, endNode, startDir, endDir, buildIndex, buildIndex, false);
        }
    }
}
