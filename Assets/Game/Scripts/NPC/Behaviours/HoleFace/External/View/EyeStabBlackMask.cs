using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Чёрное на экране при ударе в глаз (EyeStabScreenView) по форме картинки: из картинки-формы (непрозрачное в ней -
    /// чёрное) делается своя текстура с мягким краем заданной ширины - форма размывается квадратом этой ширины, переход
    /// сглаживается (SmoothStep). Текстура только прозрачности, создаётся в коде и не сохраняется.
    /// </summary>
    public static class EyeStabBlackMask
    {
        /// <summary>
        /// Текстура формы shape с мягким краем шириной softness (доля ширины картинки). null - формы нет или картинку
        /// нельзя прочитать (нет Read/Write в импорте).
        /// </summary>
        public static Texture2D Build(Texture2D shape, float softness)
        {
            if (shape == null)
            {
                return null;
            }

            if (!shape.isReadable)
            {
                Debug.LogWarning($"[NPC] Форма чёрного '{shape.name}' не читается: в импорте картинки включите Read/Write.", shape);
                return null;
            }

            int width = shape.width;
            int height = shape.height;
            return Create(Compute(shape.GetPixels32(), width, height, softness), width, height, shape.name);
        }

        /// <summary>
        /// Прозрачность для Build по пикселям формы source: только расчёт, без объектов Unity - можно в фоновом потоке.
        /// </summary>
        public static byte[] Compute(Color32[] source, int width, int height, float softness)
        {
            var alpha = new float[width * height];

            for (int i = 0; i < alpha.Length; i++)
            {
                alpha[i] = source[i].a / 255f;
            }

            int box = Mathf.RoundToInt(Mathf.Clamp01(softness) * width);

            if (box > 1)
            {
                Blur(alpha, width, height, box, true);
                Blur(alpha, width, height, box, false);

                for (int i = 0; i < alpha.Length; i++)
                {
                    alpha[i] = Mathf.SmoothStep(0f, 1f, alpha[i]);
                }
            }

            var bytes = new byte[alpha.Length];

            for (int i = 0; i < alpha.Length; i++)
            {
                bytes[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f);
            }

            return bytes;
        }

        /// <summary>Текстура из посчитанной прозрачности (главный поток); shapeName - имя картинки-формы.</summary>
        public static Texture2D Create(byte[] bytes, int width, int height, string shapeName)
        {
            var texture = new Texture2D(width, height, TextureFormat.Alpha8, false)
            {
                name = shapeName + " (soft)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            texture.SetPixelData(bytes, 0);
            texture.Apply(false, true);
            return texture;
        }

        // Среднее по отрезку длиной box вдоль строк (rows) или столбцов; за краем картинки - её крайний пиксель.
        private static void Blur(float[] alpha, int width, int height, int box, bool rows)
        {
            int length = rows ? width : height;
            int lines = rows ? height : width;
            int before = box / 2;
            var sums = new float[length + box + 1];

            for (int line = 0; line < lines; line++)
            {
                sums[0] = 0f;

                for (int k = 0; k < length + box; k++)
                {
                    int at = Mathf.Clamp(k - before, 0, length - 1);
                    sums[k + 1] = sums[k] + alpha[Index(line, at, width, rows)];
                }

                for (int k = 0; k < length; k++)
                {
                    alpha[Index(line, k, width, rows)] = (sums[k + box] - sums[k]) / box;
                }
            }
        }

        private static int Index(int line, int at, int width, bool rows)
        {
            return rows ? line * width + at : at * width + line;
        }
    }
}
