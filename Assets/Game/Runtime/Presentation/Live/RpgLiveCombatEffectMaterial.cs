using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Shared unlit material for procedural combat feedback. These sprites
    /// encode their own steel, gold and impact colours and must not be tinted
    /// by the blue 2D night lights in the Whitewater bridge scene.
    /// </summary>
    public static class RpgLiveCombatEffectMaterial
    {
        private const string ResourcePath = "S00CombatEffectsUnlit";

        private static Material s_unlitSpriteMaterial;
        private static bool s_missingMaterialLogged;

        public static Material UnlitSpriteMaterial
        {
            get
            {
                if (s_unlitSpriteMaterial == null)
                    s_unlitSpriteMaterial = Resources.Load<Material>(ResourcePath);
                return s_unlitSpriteMaterial;
            }
        }

        public static bool Apply(SpriteRenderer renderer)
        {
            if (renderer == null)
                return false;

            Material material = UnlitSpriteMaterial;
            if (material == null)
            {
                if (!s_missingMaterialLogged)
                {
                    Debug.LogError($"Missing Resources/{ResourcePath}.mat; procedural combat feedback will use the lit default material.");
                    s_missingMaterialLogged = true;
                }
                return false;
            }

            renderer.sharedMaterial = material;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_unlitSpriteMaterial = null;
            s_missingMaterialLogged = false;
        }
    }
}
