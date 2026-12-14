using ColossalFramework;

namespace CentralTransitAccess
{
    public static class ModSettings
    {
        public const string SettingsFileName = "CentralTransitAccess";
        public const string AutoOption = "Automático";
        public const string NoneOption = "Nenhum (padrão do jogo)";

        // Interface
        public static readonly SavedFloat ButtonPosX;
        public static readonly SavedFloat ButtonPosY;

        // Módulo 1: Travessia Compacta (Subterrânea / Passarela Fina)
        public static readonly SavedBool UseElevatedBridge;
        public static readonly SavedBool IncludeCenterRamp;
        public static readonly SavedFloat CrossingScale;

        // Módulo 2: Personalizador de Paradas Reais (BRT / VLT / Lateral)
        public static readonly SavedString BrtCentralStopAsset;
        public static readonly SavedString TramCentralStopAsset;
        public static readonly SavedString LateralStopAsset;
        public static readonly SavedBool RotateCentralStops90;
        public static readonly SavedBool RotateLateralStops90;

        static ModSettings()
        {
            if (GameSettings.FindSettingsFileByName(SettingsFileName) == null)
            {
                GameSettings.AddSettingsFile(new SettingsFile { fileName = SettingsFileName });
            }

            ButtonPosX = new SavedFloat("ButtonPosX", SettingsFileName, 120f, true);
            ButtonPosY = new SavedFloat("ButtonPosY", SettingsFileName, 12f, true);

            UseElevatedBridge = new SavedBool("UseElevatedBridge", SettingsFileName, false, true);
            IncludeCenterRamp = new SavedBool("IncludeCenterRamp", SettingsFileName, true, true);
            CrossingScale = new SavedFloat("CrossingScale", SettingsFileName, 1.0f, true);

            BrtCentralStopAsset = new SavedString("BrtCentralStopAsset", SettingsFileName, AutoOption, true);
            TramCentralStopAsset = new SavedString("TramCentralStopAsset", SettingsFileName, AutoOption, true);
            LateralStopAsset = new SavedString("LateralStopAsset", SettingsFileName, NoneOption, true);
            RotateCentralStops90 = new SavedBool("RotateCentralStops90", SettingsFileName, false, true);
            RotateLateralStops90 = new SavedBool("RotateLateralStops90", SettingsFileName, false, true);
        }
    }
}
