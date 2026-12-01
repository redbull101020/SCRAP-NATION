using UnityEngine;

namespace ScrapNation.Presentation
{
    public static class GroundIntensity
    {
        public static float Next(float value) => value < .5f ? .5f : value < 1 ? 1 : 0;

        public static void Apply(float value, Material material, params SpriteRenderer[] layers)
        {
            var block = new MaterialPropertyBlock();
            foreach (var layer in layers)
            {
                layer.sharedMaterial = material;
                layer.GetPropertyBlock(block);
                block.SetFloat("_Intensity", Mathf.Clamp01(value));
                layer.SetPropertyBlock(block);
            }
        }
    }
}
