using UnityEditor;
using UnityEngine;

namespace PokerTD.EditorTools
{
    /// <summary>Copies the default machine and item lists (MachineCatalog) into every TDConfig asset.
    /// Use it after changing MachineCatalog.cs; values changed in the Inspector are overwritten.</summary>
    public static class PokerTDMachineMenu
    {
        [MenuItem("Poker TD/Reset Machines And Items")]
        static void Reset()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TDConfig"))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<TDConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (cfg == null) continue;
                Undo.RecordObject(cfg, "Reset Machines And Items");
                cfg.buffs = MachineCatalog.Machines();
                cfg.items = MachineCatalog.Items();
                EditorUtility.SetDirty(cfg);
                Debug.Log($"[PokerTD] {cfg.name}: {cfg.buffs.Length} machines, {cfg.items.Length} items reset to MachineCatalog.");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
