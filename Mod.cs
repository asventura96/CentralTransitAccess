using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using ICities;

namespace CentralTransitAccess
{
    public class Mod : IUserMod
    {
        public string Name => "Central Transit Access";
        public string Description => "Cria passagens subterrâneas compactas e passarelas elevadas finas (incluindo canteiro central BRT/VLT) e personaliza paradas reais sem depender de Anarchy.";

        private static readonly string[] PriorityIds =
        {
            "2486211405.",
            "3786883684.",
            "2863277495."
        };

        private static readonly string[] ExcludedWords =
        {
            "space", "monument", "shopping", "cart", "bollard", "kiosk", "trash", "bin", "decal",
            "sign", "pole", "light", "lamp", "tree", "hedge", "bench", "fence",
            "parking", "depot", "hub", "airport", "harbor", "cargo"
        };

        private static readonly string[] BrtKeywords =
        {
            "brt", "bus stop", "bus shelter", "transit shelter", "bus_stop", "sightseeing bus"
        };

        private static readonly string[] TramKeywords =
        {
            "tram stop", "tram shelter", "lrt", "tram_stop", "brt", "bus stop", "bus shelter"
        };

        public void OnSettingsUI(UIHelperBase helper)
        {
            // Grupo 1: Travessia Compacta
            UIHelperBase accessGroup = helper.AddGroup("1. Travessia de Pedestres Compacta (Ferramenta CTA)");

            string[] modeOptions = { "Passagem Subterrânea Compacta (com cobertura)", "Passarela Elevada Fina (2m com torres)" };
            int modeIndex = ModSettings.UseElevatedBridge.value ? 1 : 0;
            UIDropDown modeDd = accessGroup.AddDropdown("Modo padrão (TAB alterna no jogo)", modeOptions, modeIndex, idx =>
            {
                ModSettings.UseElevatedBridge.value = (idx == 1);
                ToolbarButton.UpdateVisual(AccessTool.Instance != null && AccessTool.Instance.enabled);
            }) as UIDropDown;
            if (modeDd != null) { modeDd.width = 480f; modeDd.listWidth = 480; }

            accessGroup.AddCheckbox(
                "Criar acesso no canteiro central em avenidas BRT / VLT",
                ModSettings.IncludeCenterRamp.value,
                isChecked => ModSettings.IncludeCenterRamp.value = isChecked
            );

            accessGroup.AddSlider(
                "Escala da estrutura (0.7x a 1.3x)",
                0.7f,
                1.3f,
                0.05f,
                ModSettings.CrossingScale.value,
                val => ModSettings.CrossingScale.value = val
            );

            // Grupo 2: Personalizador Automático de Paradas Reais
            UIHelperBase stopsGroup = helper.AddGroup("2. Personalizador de Paradas Reais (BRT / VLT / Lateral)");

            AddAssetDropdown(
                stopsGroup,
                "Parada Central — BRT (Ônibus na ilha central)",
                BuildAssetOptionList(BrtKeywords, ModSettings.BrtCentralStopAsset.value, true),
                ModSettings.BrtCentralStopAsset
            );

            AddAssetDropdown(
                stopsGroup,
                "Parada Central — VLT (Tram na ilha central)",
                BuildAssetOptionList(TramKeywords, ModSettings.TramCentralStopAsset.value, true),
                ModSettings.TramCentralStopAsset
            );

            stopsGroup.AddCheckbox(
                "Girar paradas centrais (BRT / VLT) em 90°",
                ModSettings.RotateCentralStops90.value,
                isChecked => ModSettings.RotateCentralStops90.value = isChecked
            );

            AddAssetDropdown(
                stopsGroup,
                "Parada Lateral — Calçada Esquerda/Direita",
                BuildAssetOptionList(BrtKeywords, ModSettings.LateralStopAsset.value, true),
                ModSettings.LateralStopAsset
            );

            stopsGroup.AddCheckbox(
                "Girar paradas laterais em 90°",
                ModSettings.RotateLateralStops90.value,
                isChecked => ModSettings.RotateLateralStops90.value = isChecked
            );
        }

        private static void AddAssetDropdown(
            UIHelperBase group,
            string label,
            string[] options,
            ColossalFramework.SavedString setting)
        {
            int selectedIndex = Array.IndexOf(options, setting.value);
            if (selectedIndex < 0) selectedIndex = 0;

            UIDropDown dd = group.AddDropdown(label, options, selectedIndex, idx =>
            {
                if (idx >= 0 && idx < options.Length)
                {
                    setting.value = options[idx];
                    UnderpassBuilder.CachePrefabs();
                    TransitStopScanner.ForceRefresh();
                }
            }) as UIDropDown;

            if (dd != null)
            {
                dd.width = 480f;
                dd.listWidth = 480;
            }
        }

        private static string[] BuildAssetOptionList(string[] includeKeywords, string currentSaved, bool prioritizeStationIds)
        {
            List<string> result = new List<string>
            {
                ModSettings.AutoOption,
                ModSettings.NoneOption
            };

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> priority = new List<string>();
            List<string> matches = new List<string>();

            int propCount = PrefabCollection<PropInfo>.LoadedCount();
            for (uint i = 0; i < (uint)propCount; i++)
            {
                PropInfo info = PrefabCollection<PropInfo>.GetLoaded(i);
                if (info == null || string.IsNullOrEmpty(info.name) || info.m_mesh == null) continue;
                ClassifyAsset(info.name, includeKeywords, prioritizeStationIds, seen, priority, matches);
            }

            int bldgCount = PrefabCollection<BuildingInfo>.LoadedCount();
            for (uint i = 0; i < (uint)bldgCount; i++)
            {
                BuildingInfo info = PrefabCollection<BuildingInfo>.GetLoaded(i);
                if (info == null || string.IsNullOrEmpty(info.name) || info.m_mesh == null) continue;
                ClassifyAsset(info.name, includeKeywords, prioritizeStationIds, seen, priority, matches);
            }

            priority.Sort(StringComparer.OrdinalIgnoreCase);
            matches.Sort(StringComparer.OrdinalIgnoreCase);

            result.AddRange(priority);
            result.AddRange(matches);

            if (!string.IsNullOrEmpty(currentSaved) && !result.Contains(currentSaved))
            {
                result.Add(currentSaved);
            }

            return result.ToArray();
        }

        private static void ClassifyAsset(
            string name,
            string[] includeKeywords,
            bool prioritizeStationIds,
            HashSet<string> seen,
            List<string> priority,
            List<string> matches)
        {
            if (prioritizeStationIds && IsPriorityId(name))
            {
                if (seen.Add(name)) priority.Add(name);
                return;
            }

            if (MatchesFilter(name, includeKeywords) && seen.Add(name))
            {
                matches.Add(name);
            }
        }

        private static bool IsPriorityId(string name)
        {
            for (int i = 0; i < PriorityIds.Length; i++)
            {
                if (name.StartsWith(PriorityIds[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool MatchesFilter(string name, string[] includeKeywords)
        {
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < ExcludedWords.Length; i++)
            {
                if (lower.Contains(ExcludedWords[i]))
                    return false;
            }
            for (int i = 0; i < includeKeywords.Length; i++)
            {
                if (lower.Contains(includeKeywords[i]))
                    return true;
            }
            return false;
        }
    }
}
