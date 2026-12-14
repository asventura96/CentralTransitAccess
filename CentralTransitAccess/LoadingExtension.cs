using ICities;
using UnityEngine;

namespace CentralTransitAccess
{
    public class LoadingExtension : LoadingExtensionBase
    {
        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario)
                return;

            AccessTool.Initialize();
            ToolbarButton.Create();
            Debug.Log("[CentralTransitAccess] Mod carregado com sucesso.");
        }

        public override void OnLevelUnloading()
        {
            ToolbarButton.Destroy();
            AccessTool.Destroy();
            base.OnLevelUnloading();
        }
    }
}
