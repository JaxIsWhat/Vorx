/*
 * Vorx  Modules/Categories/GoreMaterials.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Vorx
 * https://github.com/JaxIsWhat/Vorx
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System.Collections.Generic;
using UnityEngine;
using static Vorx.Extensions.GameObj;
using Object = UnityEngine.Object;

namespace Vorx.Modules.Categories
{
    public static class GoreMaterials
    {
        private static readonly Color[] BloodColors =
        {
            new Color(0.62f, 0.025f, 0.025f, 1f),
            new Color(0.28f, 0.012f, 0.018f, 1f),
            new Color(0.95f, 0.055f, 0.035f, 1f),
            new Color(0.26f, 0.82f, 0.11f, 1f),
            new Color(0.06f, 0.48f, 0.95f, 1f)
        };

        private static Shader opaqueShader;
        private static Shader unlitShader;
        private static Shader particleShader;

        private static Material furMaterial;
        private static Material darkFurMaterial;
        private static Material faceMaterial;
        private static Material mouthMaterial;
        private static Material goreMaterial;
        private static Material boneMaterial;
        private static Material eyeMaterial;
        private static Material pupilMaterial;
        private static Material weaponMetalMaterial;
        private static Material weaponEdgeMaterial;
        private static Material weaponDarkMaterial;
        private static Material weaponWoodMaterial;
        private static Material particleMaterial;
        private static Material tracerMaterial;
        private static Material flashMaterial;
        private static Texture2D bloodDotTexture;

        public static Material Fur => EnsureCreated() ? furMaterial : null;
        public static Material DarkFur => EnsureCreated() ? darkFurMaterial : null;
        public static Material Face => EnsureCreated() ? faceMaterial : null;
        public static Material Mouth => EnsureCreated() ? mouthMaterial : null;
        public static Material Gore => EnsureCreated() ? goreMaterial : null;
        public static Material Bone => EnsureCreated() ? boneMaterial : null;
        public static Material Eye => EnsureCreated() ? eyeMaterial : null;
        public static Material Pupil => EnsureCreated() ? pupilMaterial : null;
        public static Material WeaponMetal => EnsureCreated() ? weaponMetalMaterial : null;
        public static Material WeaponEdge => EnsureCreated() ? weaponEdgeMaterial : null;
        public static Material WeaponDark => EnsureCreated() ? weaponDarkMaterial : null;
        public static Material WeaponWood => EnsureCreated() ? weaponWoodMaterial : null;
        public static Material Particle => EnsureCreated() ? particleMaterial : null;
        public static Material Tracer => EnsureCreated() ? tracerMaterial : null;
        public static Material Flash => EnsureCreated() ? flashMaterial : null;

        public static Color BloodColor
        {
            get
            {
                int index = Mathf.Clamp(Vorx.Modules.Categories.Gore.bloodColorIndex, 0, BloodColors.Length - 1);
                return BloodColors[index];
            }
        }

        public static Color BloodDarkColor => Color.Lerp(BloodColor, Color.black, 0.52f);
        public static Color BloodLightColor => Color.Lerp(BloodColor, Color.white, 0.16f);

        public static bool EnsureCreated()
        {
            if (furMaterial != null)
                return true;

            bool hasAssets = false;
            try { hasAssets = GoreAssets.EnsureLoaded(); }
            catch { hasAssets = false; }

            opaqueShader = FindShader("Universal Render Pipeline/Lit")
                ?? FindShader("Universal Render Pipeline/Simple Lit")
                ?? FindShader("Standard")
                ?? FindShader("Unlit/Color")
                ?? FindShader("Sprites/Default");
            unlitShader = FindShader("Universal Render Pipeline/Unlit")
                ?? FindShader("Unlit/Color")
                ?? opaqueShader;
            particleShader = FindShader("Universal Render Pipeline/Particles/Unlit")
                ?? FindShader("Sprites/Default")
                ?? FindShader("Unlit/Transparent")
                ?? opaqueShader;

            if (hasAssets)
            {
                furMaterial = CreateAssetCopy(GoreAssets.Fur, Color.gray);
                darkFurMaterial = CreateAssetCopy(GoreAssets.Fur, Color.gray);
                faceMaterial = CreateAssetCopy(GoreAssets.Face, Color.gray);
                goreMaterial = CreateAssetCopy(GoreAssets.Flesh, Color.white);
                boneMaterial = CreateAssetCopy(GoreAssets.Bone, Color.white);
                mouthMaterial = CreateOpaqueMaterial(Color.gray, 0.3f, 0f);
            }
            else
            {
                furMaterial = CreateOpaqueMaterial(Color.gray, 0.18f, 0f);
                darkFurMaterial = CreateOpaqueMaterial(Color.gray, 0.15f, 0f);
                faceMaterial = CreateOpaqueMaterial(Color.gray, 0.28f, 0f);
                mouthMaterial = CreateOpaqueMaterial(Color.gray, 0.3f, 0f);
                goreMaterial = CreateOpaqueMaterial(Color.red, 0.48f, 0f);
                boneMaterial = CreateOpaqueMaterial(Color.white, 0.35f, 0f);
            }

            eyeMaterial = CreateOpaqueMaterial(Color.white, 0.78f, 0f);
            pupilMaterial = CreateOpaqueMaterial(Color.black, 0.68f, 0f);
            weaponMetalMaterial = CreateOpaqueMaterial(new Color(0.43f, 0.46f, 0.5f), 0.68f, 0.72f);
            weaponEdgeMaterial = CreateOpaqueMaterial(new Color(0.82f, 0.85f, 0.88f), 0.82f, 0.82f);
            weaponDarkMaterial = CreateOpaqueMaterial(new Color(0.1f, 0.1f, 0.11f), 0.38f, 0.35f);
            weaponWoodMaterial = CreateOpaqueMaterial(new Color(0.32f, 0.18f, 0.09f), 0.16f, 0f);
            flashMaterial = CreateUnlitMaterial(new Color(1f, 0.78f, 0.25f, 1f));

            bloodDotTexture = CreateBloodDotTexture();
            particleMaterial = CreateTransparentMaterial(new Color(1f, 1f, 1f, 1f), bloodDotTexture);
            tracerMaterial = CreateTransparentMaterial(new Color(1f, 1f, 1f, 1f), null);

            ApplyLook();
            return true;
        }

        private static Material CreateAssetCopy(Material source, Color fallback)
        {
            if (source != null)
            {
                Material copy = new Material(source);
                SetMaterialColor(copy, Color.white);
                return copy;
            }
            return CreateOpaqueMaterial(fallback, 0.2f, 0f);
        }

        public static void ApplyLook()
        {
            if (furMaterial == null)
                return;

            Color fur, darkFur, face, mouth, bone;
            switch (Mathf.Clamp(Vorx.Modules.Categories.Gore.styleIndex, 0, 2))
            {
                case 1:
                    fur = new Color(0.54f, 0.68f, 0.45f);
                    darkFur = new Color(0.22f, 0.31f, 0.19f);
                    face = new Color(0.7f, 0.82f, 0.56f);
                    mouth = new Color(0.16f, 0.09f, 0.1f);
                    bone = new Color(0.8f, 0.77f, 0.62f);
                    break;
                case 2:
                    fur = new Color(0.8f, 0.77f, 0.72f);
                    darkFur = new Color(0.48f, 0.45f, 0.43f);
                    face = new Color(0.9f, 0.87f, 0.82f);
                    mouth = new Color(0.2f, 0.1f, 0.11f);
                    bone = new Color(0.96f, 0.93f, 0.85f);
                    break;
                default:
                    fur = new Color(0.48f, 0.4f, 0.36f);
                    darkFur = new Color(0.22f, 0.17f, 0.15f);
                    face = new Color(0.68f, 0.58f, 0.5f);
                    mouth = new Color(0.14f, 0.055f, 0.06f);
                    bone = new Color(0.92f, 0.88f, 0.79f);
                    break;
            }

            SetMaterialColor(furMaterial, fur);
            SetMaterialColor(darkFurMaterial, darkFur);
            SetMaterialColor(faceMaterial, face);
            SetMaterialColor(mouthMaterial, mouth);
            SetMaterialColor(goreMaterial, Color.white);
            SetMaterialColor(boneMaterial, bone);
            SetMaterialColor(eyeMaterial, new Color(0.94f, 0.86f, 0.62f));
            SetMaterialColor(pupilMaterial, new Color(0.025f, 0.018f, 0.015f));

            if (GoreAssets.IsLoaded)
            {
                GoreAssets.ApplyBloodTint(BloodColor);
                GoreAssets.ApplyBodyTint(fur, face, bone);
            }
        }

        public static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
                return;

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            try { material.color = color; } catch { }
        }

        private static Material CreateOpaqueMaterial(Color color, float smoothness, float metallic)
        {
            Material material = new Material(opaqueShader);
            SetMaterialColor(material, color);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private static Material CreateUnlitMaterial(Color color)
        {
            Material material = new Material(unlitShader);
            SetMaterialColor(material, color);
            return material;
        }

        private static Material CreateTransparentMaterial(Color color, Texture2D texture)
        {
            Material material = new Material(particleShader);
            SetMaterialColor(material, color);
            if (texture != null)
            {
                material.mainTexture = texture;
                if (material.HasProperty("_BaseMap"))
                    material.SetTexture("_BaseMap", texture);
            }
            material.renderQueue = 3000;
            return material;
        }

        private static Texture2D CreateBloodDotTexture()
        {
            const int size = 16;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VorxGoreBloodDot";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / (size * 0.5f);
                    float alpha = Mathf.Clamp01((1f - distance) * 1.65f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static GameObject CreateShape(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Quaternion localRotation, Vector3 localScale, Material material, bool keepCollider)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            if (parent != null)
                shape.transform.SetParent(parent, false);
            shape.transform.localPosition = localPosition;
            shape.transform.localRotation = localRotation;
            shape.transform.localScale = localScale;

            Renderer renderer = shape.GetComponent<Renderer>();
            if (renderer != null && material != null)
                renderer.sharedMaterial = material;

            if (!keepCollider)
            {
                Collider collider = shape.GetComponent<Collider>();
                if (collider != null)
                {
                    collider.enabled = false;
                    Object.Destroy(collider);
                }
                shape.layer = 2;
            }
            return shape;
        }
    }
}
