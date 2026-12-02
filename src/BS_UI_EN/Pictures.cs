using System;
using FairyGUI;

namespace BeastSagaEN
{
    /// <summary>The mod's own FairyGUI pictures (swapped art, badge icons): whether the game broke one, and freeing one.</summary>
    internal static class Pictures
    {
        /// <summary>True when the wrapper is disposed, or the game destroyed its texture, the shader its materials
        /// use, or one of those materials (an unload of scenes or bundles does that; FairyGUI then draws pink).</summary>
        internal static bool Broken(NTexture t)
        {
            try
            {
                if (t == null || t.disposed) return true;
                var n = t.nativeTexture;
                if (n == null || n.m_CachedPtr == IntPtr.Zero) return true;
                var managers = t._materialManagers;
                if (managers == null) return false;
                foreach (var kv in managers)
                {
                    var mm = kv.Value;
                    if (mm == null) continue;
                    var sh = mm._shader;
                    if (sh == null || sh.m_CachedPtr == IntPtr.Zero) return true;
                    var mats = mm._materials;
                    if (mats == null) continue;
                    foreach (var km in mats)
                    {
                        var list = km.Value;
                        if (list == null) continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            var m = list[i] == null ? null : list[i].material;
                            if (m == null || m.m_CachedPtr == IntPtr.Zero) return true;
                        }
                    }
                }
                return false;
            }
            catch (Exception) { return true; }
        }

        /// <summary>A wrapper that is replaced: its materials go with it (its texture is the mod's and stays).</summary>
        internal static void Free(NTexture t)
        {
            try { if (t != null && !t.disposed) t.DestroyMaterials(); } catch (Exception) { }
        }
    }
}
