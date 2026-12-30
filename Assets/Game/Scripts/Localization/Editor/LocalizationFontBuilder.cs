using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// Собирает запасные шрифты из <see cref="LocalizationFontSetSO"/>. Готовый шрифт статичный: в игре атлас не
    /// достраивается, и исходный файл шрифта в билд не попадает.
    /// </summary>
    public static class LocalizationFontBuilder
    {
        private const string MenuPath = "Game/Локализация/Обновить шрифты по таблице";

        // Как у шрифтов игры: другой шейдер попал бы в билд только ради запасных.
        private const string ShaderName = "TextMeshPro/Distance Field";

        private const int MinAtlasSize = 256;
        private const int HeightStep = 32;

        [MenuItem(MenuPath)]
        private static void RebuildAll()
        {
            foreach (var set in LocalizationAssets.FindAll<LocalizationFontSetSO>())
            {
                Rebuild(set);
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool CanRebuildAll()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        public static void Rebuild(LocalizationFontSetSO set)
        {
            var collector = new LocalizationCharacterCollector(set.Config);

            try
            {
                for (int i = 0; i < set.Fonts.Count; i++)
                {
                    var recipe = set.Fonts[i];
                    EditorUtility.DisplayProgressBar("Шрифты по таблице переводов", recipe.SourceFont.name,
                        (float)i / set.Fonts.Count);
                    Rebuild(recipe, collector.Collect(recipe));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            // В описании могли появиться ссылки на созданные шрифты.
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
        }

        private static void Rebuild(LocalizationFontRecipe recipe, SortedSet<uint> characters)
        {
            var source = recipe.SourceFont;

            // Иначе после замены файла шрифта взялся бы прежний, запомненный.
            FontEngine.UnloadAllFontFaces();

            if (FontEngine.LoadFontFace(source, recipe.PointSize) != FontEngineError.Success)
            {
                Debug.LogError($"[Localization] Шрифт '{source.name}' не читается. Включите Include Font Data в его импорте.", source);
                return;
            }

            var missing = characters.Where(character => !FontEngine.TryGetGlyphIndex(character, out _)).ToList();
            characters.ExceptWith(missing);

            if (missing.Count > 0)
            {
                Debug.LogWarning($"[Localization] В исходном шрифте '{source.name}' нет символов: {Describe(missing)}", source);
            }

            if (characters.Count == 0)
            {
                Debug.LogWarning($"[Localization] Из '{source.name}' собирать нечего: все символы уже есть в шрифтах игры.", source);
                return;
            }

            var built = BuildSmallest(recipe, characters.ToArray());

            if (built == null)
            {
                Debug.LogError($"[Localization] '{source.name}': {characters.Count} символов не помещаются в атлас " +
                               $"{recipe.MaxAtlasSize} x {recipe.MaxAtlasSize}. Уменьшите размер символа или увеличьте атлас.", source);
                return;
            }

            Thicken(built.atlasTexture, recipe.Thickening);
            built.atlasPopulationMode = AtlasPopulationMode.Static;
            built.material.shader = Shader.Find(ShaderName);

            if (recipe.FontAsset != null)
            {
                Overwrite(recipe.FontAsset, built);
            }
            else
            {
                recipe.FontAsset = Create(built, source);
            }

            Save(recipe.FontAsset);
            Debug.Log($"[Localization] '{recipe.FontAsset.name}': символов {characters.Count}, атлас " +
                      $"{recipe.FontAsset.atlasWidth} x {recipe.FontAsset.atlasHeight}.", recipe.FontAsset);
        }

        private static TMP_FontAsset BuildSmallest(LocalizationFontRecipe recipe, uint[] characters)
        {
            for (int size = MinAtlasSize; size <= recipe.MaxAtlasSize; size *= 2)
            {
                var fontAsset = TryBuild(recipe, characters, size, size);

                if (fontAsset != null)
                {
                    return ReduceHeight(recipe, characters, fontAsset);
                }
            }

            return null;
        }

        /// <summary>
        /// Убавляет высоту атласа, пока символы в него помещаются.
        /// </summary>
        private static TMP_FontAsset ReduceHeight(LocalizationFontRecipe recipe, uint[] characters, TMP_FontAsset fontAsset)
        {
            int tooSmallHeight = 0;

            while (fontAsset.atlasHeight - tooSmallHeight > HeightStep)
            {
                int height = (fontAsset.atlasHeight + tooSmallHeight) / 2 / HeightStep * HeightStep;
                var reduced = TryBuild(recipe, characters, fontAsset.atlasWidth, height);

                if (reduced == null)
                {
                    tooSmallHeight = height;
                    continue;
                }

                Object.DestroyImmediate(fontAsset);
                fontAsset = reduced;
            }

            return fontAsset;
        }

        /// <returns>Null - символы не поместились.</returns>
        private static TMP_FontAsset TryBuild(LocalizationFontRecipe recipe, uint[] characters, int width, int height)
        {
            var fontAsset = TMP_FontAsset.CreateFontAsset(recipe.SourceFont, recipe.PointSize, recipe.Padding,
                GlyphRenderMode.SDFAA, width, height, AtlasPopulationMode.Dynamic, false);

            if (fontAsset.TryAddCharacters(characters))
            {
                return fontAsset;
            }

            // Вместе со шрифтом TMP удаляет его атлас и материал.
            Object.DestroyImmediate(fontAsset);
            return null;
        }

        private static void Thicken(Texture2D atlas, int thickening)
        {
            var pixels = atlas.GetRawTextureData<byte>();

            for (int i = 0; i < pixels.Length; i++)
            {
                // Пустое место между символами остаётся пустым.
                if (pixels[i] > 0)
                {
                    pixels[i] = (byte)Mathf.Min(pixels[i] + thickening, byte.MaxValue);
                }
            }

            atlas.Apply(false);
        }

        private static TMP_FontAsset Create(TMP_FontAsset built, Font source)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source));
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{source.name} SDF.asset");
            AssetDatabase.CreateAsset(built, path);

            built.atlasTexture.name = $"{built.name} Atlas";
            built.material.name = $"{built.name} Material";
            AssetDatabase.AddObjectToAsset(built.atlasTexture, built);
            AssetDatabase.AddObjectToAsset(built.material, built);
            return built;
        }

        /// <summary>
        /// Переносит собранное в готовый ассет. Сам ассет, его атлас и материал остаются прежними - ссылки на них не
        /// теряются. Запасные шрифты и масштаб, поставленные в нём руками, тоже остаются.
        /// </summary>
        private static void Overwrite(TMP_FontAsset target, TMP_FontAsset built)
        {
            string name = target.name;
            var atlas = target.atlasTexture;
            var material = target.material;
            var fallbacks = target.fallbackFontAssetTable;
            float scale = target.faceInfo.scale;

            string atlasName = atlas.name;
            EditorUtility.CopySerialized(built.atlasTexture, atlas);
            atlas.name = atlasName;

            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, built.atlasWidth);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, built.atlasHeight);
            material.SetFloat(ShaderUtilities.ID_GradientScale, built.atlasPadding + 1);

            EditorUtility.CopySerialized(built, target);
            target.name = name;
            target.atlasTextures = new[] { atlas };
            target.material = material;
            target.fallbackFontAssetTable = fallbacks;

            var faceInfo = target.faceInfo;
            faceInfo.scale = scale;
            target.faceInfo = faceInfo;

            Object.DestroyImmediate(built);
        }

        private static void Save(TMP_FontAsset fontAsset)
        {
            // В игре атлас нужен только видеокарте: второй копии в памяти не будет.
            var atlas = new SerializedObject(fontAsset.atlasTexture);
            atlas.FindProperty("m_IsReadable").boolValue = false;
            atlas.ApplyModifiedPropertiesWithoutUndo();

            fontAsset.ReadFontAssetDefinition();
            EditorUtility.SetDirty(fontAsset.atlasTexture);
            EditorUtility.SetDirty(fontAsset.material);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssetIfDirty(fontAsset);
            TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, fontAsset);
        }

        private static string Describe(IEnumerable<uint> characters)
        {
            return string.Join(", ", characters.Select(code => $"{char.ConvertFromUtf32((int)code)} (U+{code:X4})"));
        }
    }
}
