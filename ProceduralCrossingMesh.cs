using System.Collections.Generic;
using UnityEngine;

namespace CentralTransitAccess
{
    public static class ProceduralCrossingMesh
    {
        public const float BridgeHeight = 6.2f;

        private static Material _concreteMat;
        private static Material _metalMat;
        private static Material _canopyMat;
        private static Material _darkMat;

        private static Mesh _subConcreteMesh;
        private static Mesh _subMetalMesh;
        private static Mesh _subCanopyMesh;
        private static Mesh _subDarkMesh;

        private static Mesh _towerConcreteMesh;
        private static Mesh _towerMetalMesh;
        private static Mesh _towerGlassMesh;

        private static Mesh _unitDeckConcreteMesh;
        private static Mesh _unitDeckMetalMesh;

        public static void EnsureCreated()
        {
            if (_concreteMat != null) return;

            Shader solidShader = Shader.Find("Diffuse") ?? Shader.Find("Standard");
            _concreteMat = new Material(solidShader) { color = new Color(0.68f, 0.70f, 0.72f, 1f) };
            _metalMat = new Material(solidShader) { color = new Color(0.24f, 0.27f, 0.30f, 1f) };
            _canopyMat = new Material(solidShader) { color = new Color(0.32f, 0.56f, 0.68f, 1f) };
            _darkMat = new Material(solidShader) { color = new Color(0.08f, 0.09f, 0.11f, 1f) };

            BuildSubwayEntranceMeshes();
            BuildBridgeTowerMeshes();
            BuildUnitDeckMeshes();
        }

        public static void Destroy()
        {
            DestroyObj(ref _subConcreteMesh);
            DestroyObj(ref _subMetalMesh);
            DestroyObj(ref _subCanopyMesh);
            DestroyObj(ref _subDarkMesh);
            DestroyObj(ref _towerConcreteMesh);
            DestroyObj(ref _towerMetalMesh);
            DestroyObj(ref _towerGlassMesh);
            DestroyObj(ref _unitDeckConcreteMesh);
            DestroyObj(ref _unitDeckMetalMesh);
            DestroyObj(ref _concreteMat);
            DestroyObj(ref _metalMat);
            DestroyObj(ref _canopyMat);
            DestroyObj(ref _darkMat);
        }

        private static void DestroyObj<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj != null)
            {
                UnityEngine.Object.Destroy(obj);
                obj = null;
            }
        }

        public static void DrawSubwayEntrance(Vector3 pos, float angleDeg, float scale)
        {
            EnsureCreated();
            Matrix4x4 m = Matrix4x4.TRS(pos + Vector3.up * 0.04f, Quaternion.Euler(0f, angleDeg, 0f), new Vector3(scale, scale, scale));
            Graphics.DrawMesh(_subConcreteMesh, m, _concreteMat, 0);
            Graphics.DrawMesh(_subMetalMesh, m, _metalMat, 0);
            Graphics.DrawMesh(_subCanopyMesh, m, _canopyMat, 0);
            Graphics.DrawMesh(_subDarkMesh, m, _darkMat, 0);
        }

        public static void DrawElevatedBridge(UnderpassRecord rec, float scale)
        {
            EnsureCreated();

            float roadDeg = rec.Angle * Mathf.Rad2Deg;
            Vector3 left = rec.LeftPos;
            Vector3 right = rec.RightPos;
            Vector3 spanVec = right - left;
            float spanLen = new Vector3(spanVec.x, 0f, spanVec.z).magnitude;
            if (spanLen < 1f) return;

            float spanDeg = Mathf.Atan2(spanVec.x, spanVec.z) * Mathf.Rad2Deg;
            float baseY = Mathf.Max(left.y, right.y);
            if (rec.HasCenterAccess) baseY = Mathf.Max(baseY, rec.CenterPos.y);

            Vector3 mid = (left + right) * 0.5f;
            mid.y = baseY + BridgeHeight;

            // Vão fino contínuo da passarela (2.0m de largura x spanLen de comprimento)
            Matrix4x4 deckMatrix = Matrix4x4.TRS(mid, Quaternion.Euler(0f, spanDeg, 0f), new Vector3(scale, 1f, spanLen + 1.6f));
            Graphics.DrawMesh(_unitDeckConcreteMesh, deckMatrix, _concreteMat, 0);
            Graphics.DrawMesh(_unitDeckMetalMesh, deckMatrix, _metalMat, 0);

            // Torres compactas de acesso (escada/elevador) nas calçadas externas e na ilha central
            DrawBridgeTower(left, baseY, roadDeg, scale);
            DrawBridgeTower(right, baseY, roadDeg + 180f, scale);
            if (rec.HasCenterAccess)
            {
                DrawBridgeTower(rec.CenterPos, baseY, roadDeg, scale);
            }
        }

        private static void DrawBridgeTower(Vector3 pos, float topBaseY, float angleDeg, float scale)
        {
            Vector3 groundPos = new Vector3(pos.x, pos.y + 0.04f, pos.z);
            float heightScale = Mathf.Max(0.5f, (topBaseY + BridgeHeight - pos.y) / BridgeHeight);
            Matrix4x4 m = Matrix4x4.TRS(groundPos, Quaternion.Euler(0f, angleDeg, 0f), new Vector3(scale, heightScale, scale));
            Graphics.DrawMesh(_towerConcreteMesh, m, _concreteMat, 0);
            Graphics.DrawMesh(_towerMetalMesh, m, _metalMat, 0);
            Graphics.DrawMesh(_towerGlassMesh, m, _canopyMat, 0);
        }

        private static void BuildSubwayEntranceMeshes()
        {
            // Largura total ~1.80m x Comprimento ~4.40m (cabe certinho na calçada e no canteiro central)
            var cV = new List<Vector3>(); var cT = new List<int>();
            var mV = new List<Vector3>(); var mT = new List<int>();
            var gV = new List<Vector3>(); var gT = new List<int>();
            var dV = new List<Vector3>(); var dT = new List<int>();

            // Muretas laterais e fundo de concreto
            AddBox(cV, cT, new Vector3(-0.82f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 4.40f));
            AddBox(cV, cT, new Vector3( 0.82f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 4.40f));
            AddBox(cV, cT, new Vector3( 0.00f, 0.45f, 2.12f), new Vector3(1.80f, 0.90f, 0.16f));

            // Degraus descendo
            for (int i = 0; i < 6; i++)
            {
                float z = -1.70f + i * 0.48f;
                float y = 0.06f - i * 0.08f;
                AddBox(cV, cT, new Vector3(0f, y, z), new Vector3(1.48f, 0.12f, 0.44f));
            }

            // Abertura escura do túnel
            AddBox(dV, dT, new Vector3(0f, -0.02f, 0.25f), new Vector3(1.46f, 0.06f, 3.60f));

            // Estrutura metálica da cobertura (4 pilares finos + corrimão)
            AddBox(mV, mT, new Vector3(-0.82f, 1.65f, -1.60f), new Vector3(0.10f, 1.50f, 0.10f));
            AddBox(mV, mT, new Vector3( 0.82f, 1.65f, -1.60f), new Vector3(0.10f, 1.50f, 0.10f));
            AddBox(mV, mT, new Vector3(-0.82f, 1.65f,  2.05f), new Vector3(0.10f, 1.50f, 0.10f));
            AddBox(mV, mT, new Vector3( 0.82f, 1.65f,  2.05f), new Vector3(0.10f, 1.50f, 0.10f));
            AddBox(mV, mT, new Vector3(-0.82f, 0.94f,  0.00f), new Vector3(0.20f, 0.06f, 4.44f));
            AddBox(mV, mT, new Vector3( 0.82f, 0.94f,  0.00f), new Vector3(0.20f, 0.06f, 4.44f));
            AddBox(mV, mT, new Vector3( 0.00f, 0.94f,  2.12f), new Vector3(1.84f, 0.06f, 0.20f));

            // Cobertura (canopy) estreita e moderna
            AddBox(gV, gT, new Vector3(0f, 2.44f, 0.20f), new Vector3(1.96f, 0.10f, 4.20f));

            _subConcreteMesh = CreateMesh("CTA_SubConcrete", cV, cT);
            _subMetalMesh = CreateMesh("CTA_SubMetal", mV, mT);
            _subCanopyMesh = CreateMesh("CTA_SubCanopy", gV, gT);
            _subDarkMesh = CreateMesh("CTA_SubDark", dV, dT);
        }

        private static void BuildBridgeTowerMeshes()
        {
            // Torre compacta de escada/elevador (1.9m x 2.6m, altura 6.2m)
            var cV = new List<Vector3>(); var cT = new List<int>();
            var mV = new List<Vector3>(); var mT = new List<int>();
            var gV = new List<Vector3>(); var gT = new List<int>();

            // Base de concreto
            AddBox(cV, cT, new Vector3(0f, 0.25f, 0f), new Vector3(2.0f, 0.50f, 2.6f));
            // Topo (cobertura da torre acima da passarela)
            AddBox(mV, mT, new Vector3(0f, BridgeHeight + 2.35f, 0f), new Vector3(2.1f, 0.16f, 2.7f));

            // 4 colunas metálicas nos cantos
            float h = BridgeHeight + 2.3f;
            AddBox(mV, mT, new Vector3(-0.92f, h * 0.5f, -1.22f), new Vector3(0.14f, h, 0.14f));
            AddBox(mV, mT, new Vector3( 0.92f, h * 0.5f, -1.22f), new Vector3(0.14f, h, 0.14f));
            AddBox(mV, mT, new Vector3(-0.92f, h * 0.5f,  1.22f), new Vector3(0.14f, h, 0.14f));
            AddBox(mV, mT, new Vector3( 0.92f, h * 0.5f,  1.22f), new Vector3(0.14f, h, 0.14f));

            // Corpo envidraçado da torre (elevador/escada fechada)
            AddBox(gV, gT, new Vector3(0f, (BridgeHeight + 1.8f) * 0.5f + 0.25f, 0f), new Vector3(1.74f, BridgeHeight + 1.8f, 2.34f));

            _towerConcreteMesh = CreateMesh("CTA_TowerConcrete", cV, cT);
            _towerMetalMesh = CreateMesh("CTA_TowerMetal", mV, mT);
            _towerGlassMesh = CreateMesh("CTA_TowerGlass", gV, gT);
        }

        private static void BuildUnitDeckMeshes()
        {
            // Tabuleiro fino da passarela (2.0m de largura, 0.35m de espessura, comprimento unitário 1.0m escalado em Z)
            var cV = new List<Vector3>(); var cT = new List<int>();
            var mV = new List<Vector3>(); var mT = new List<int>();

            AddBox(cV, cT, new Vector3(0f, 0.0f, 0f), new Vector3(2.0f, 0.34f, 1.0f));

            // Guarda-corpos laterais finos (altura 1.1m acima do piso)
            AddBox(mV, mT, new Vector3(-0.96f, 0.72f, 0f), new Vector3(0.08f, 1.10f, 1.0f));
            AddBox(mV, mT, new Vector3( 0.96f, 0.72f, 0f), new Vector3(0.08f, 1.10f, 1.0f));

            _unitDeckConcreteMesh = CreateMesh("CTA_DeckConcrete", cV, cT);
            _unitDeckMetalMesh = CreateMesh("CTA_DeckMetal", mV, mT);
        }

        private static Mesh CreateMesh(string name, List<Vector3> verts, List<int> tris)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p =
            {
                center + new Vector3(-h.x, -h.y, -h.z),
                center + new Vector3( h.x, -h.y, -h.z),
                center + new Vector3( h.x,  h.y, -h.z),
                center + new Vector3(-h.x,  h.y, -h.z),
                center + new Vector3(-h.x, -h.y,  h.z),
                center + new Vector3( h.x, -h.y,  h.z),
                center + new Vector3( h.x,  h.y,  h.z),
                center + new Vector3(-h.x,  h.y,  h.z)
            };

            AddQuad(verts, tris, p[3], p[2], p[6], p[7]);
            AddQuad(verts, tris, p[4], p[5], p[1], p[0]);
            AddQuad(verts, tris, p[0], p[3], p[7], p[4]);
            AddQuad(verts, tris, p[5], p[6], p[2], p[1]);
            AddQuad(verts, tris, p[0], p[1], p[2], p[3]);
            AddQuad(verts, tris, p[7], p[6], p[5], p[4]);
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            verts.Add(d);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
            tris.Add(idx);
            tris.Add(idx + 2);
            tris.Add(idx + 3);
        }
    }
}
