using System;
using System.Collections.Generic;
using System.IO;
using ICities;
using UnityEngine;

namespace CentralTransitAccess
{
    public class UnderpassRecord
    {
        public Vector3 LeftPos;
        public Vector3 CenterPos;
        public Vector3 RightPos;
        public float Angle;
        public bool HasCenterAccess = true;
        public bool IsElevated;
        public ushort[] NodeIds = new ushort[0];
        public ushort[] SegmentIds = new ushort[0];
        public ushort[] PropIds = new ushort[0];
    }

    public class StationDataManager : SerializableDataExtensionBase
    {
        private const string DataKey = "CentralTransitAccess_v1";
        private const int FormatVersion = 4;

        public static readonly object SyncRoot = new object();
        public static readonly List<UnderpassRecord> Records = new List<UnderpassRecord>();

        public static void Clear()
        {
            lock (SyncRoot)
            {
                Records.Clear();
            }
        }

        public override void OnLoadData()
        {
            lock (SyncRoot)
            {
                Records.Clear();

                byte[] data = serializableDataManager.LoadData(DataKey);
                if (data == null || data.Length == 0)
                    return;

                try
                {
                    using (MemoryStream ms = new MemoryStream(data))
                    using (BinaryReader br = new BinaryReader(ms))
                    {
                        int version = br.ReadInt32();
                        if (version < 1 || version > FormatVersion) return;

                        int count = br.ReadInt32();
                        for (int i = 0; i < count; i++)
                        {
                            UnderpassRecord rec = new UnderpassRecord
                            {
                                LeftPos = ReadVector3(br),
                                CenterPos = ReadVector3(br),
                                RightPos = ReadVector3(br)
                            };

                            if (version >= 2)
                            {
                                rec.Angle = br.ReadSingle();
                                bool flag = br.ReadBoolean();
                                rec.HasCenterAccess = (version >= 3) ? flag : true;
                            }

                            if (version >= 4)
                            {
                                rec.IsElevated = br.ReadBoolean();
                            }

                            rec.NodeIds = ReadUShortArray(br);
                            rec.SegmentIds = ReadUShortArray(br);
                            rec.PropIds = ReadUShortArray(br);
                            Records.Add(rec);
                        }
                    }
                    Debug.Log($"[CentralTransitAccess] {Records.Count} travessia(s) carregada(s) do save.");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CentralTransitAccess] Erro ao carregar dados do save: {ex}");
                }
            }
        }

        public override void OnSaveData()
        {
            lock (SyncRoot)
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream())
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write(FormatVersion);
                        bw.Write(Records.Count);

                        for (int i = 0; i < Records.Count; i++)
                        {
                            UnderpassRecord rec = Records[i];
                            WriteVector3(bw, rec.LeftPos);
                            WriteVector3(bw, rec.CenterPos);
                            WriteVector3(bw, rec.RightPos);
                            bw.Write(rec.Angle);
                            bw.Write(rec.HasCenterAccess);
                            bw.Write(rec.IsElevated);
                            WriteUShortArray(bw, rec.NodeIds);
                            WriteUShortArray(bw, rec.SegmentIds);
                            WriteUShortArray(bw, rec.PropIds);
                        }

                        serializableDataManager.SaveData(DataKey, ms.ToArray());
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CentralTransitAccess] Erro ao salvar dados: {ex}");
                }
            }
        }

        private static void WriteVector3(BinaryWriter bw, Vector3 v)
        {
            bw.Write(v.x);
            bw.Write(v.y);
            bw.Write(v.z);
        }

        private static Vector3 ReadVector3(BinaryReader br)
        {
            return new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        private static void WriteUShortArray(BinaryWriter bw, ushort[] arr)
        {
            if (arr == null)
            {
                bw.Write(0);
                return;
            }
            bw.Write(arr.Length);
            for (int i = 0; i < arr.Length; i++)
                bw.Write(arr[i]);
        }

        private static ushort[] ReadUShortArray(BinaryReader br)
        {
            int len = br.ReadInt32();
            ushort[] arr = new ushort[len];
            for (int i = 0; i < len; i++)
                arr[i] = br.ReadUInt16();
            return arr;
        }
    }
}
