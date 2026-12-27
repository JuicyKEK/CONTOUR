using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Текстуры для крови при ударе в глаз (EyeHitBloodLayer, шейдер Game/UI/EyeHitBlood). Строятся в коде один раз, пока не
    /// поменялись данные; не сохраняются и ничего не скачивают:
    ///   шум - бесшовный, R сгустки, G разводы, B мелкий, A полосы;
    ///   зона - по форме чёрного (как EyeStabBlackMask): R - форма с мягким краем, G - она же широко размытая (густота у края,
    ///          куда чернеет), B - край вспышки (мягче формы и не дальше неё);
    ///   сосуды - тонкие ветвящиеся линии от края зоны внутрь.
    /// Build - сразу готовая текстура; то же по частям: Compute - только расчёт пикселей, без объектов Unity (можно в
    /// фоновом потоке), Create - текстура из них, ReadShape - пиксели формы (оба - на главном потоке).
    /// </summary>
    public static class EyeHitTextures
    {
        private const int NoiseSize = 256;

        /// <summary>Прочитанная форма чёрного; Pixels = null - формы нет или её нельзя прочитать.</summary>
        public struct Shape
        {
            public Color32[] Pixels;
            public int Width;
            public int Height;
        }

        /// <summary>Посчитанная зона глаза: пиксели текстуры, R-канал (для сосудов), размер, рамка.</summary>
        public struct Zone
        {
            public Color32[] Pixels;
            public float[] Alpha;
            public int Width;
            public int Height;
            public Rect Bounds;
        }

        /// <summary>Пиксели формы чёрного для расчёта.</summary>
        public static Shape ReadShape(Texture2D shape)
        {
            return shape != null && shape.isReadable
                ? new Shape { Pixels = shape.GetPixels32(), Width = shape.width, Height = shape.height }
                : default;
        }

        /// <summary>Бесшовный шум 256x256 с мипами.</summary>
        public static Texture2D BuildNoise() => CreateNoise(ComputeNoise());

        /// <summary>Пиксели шума.</summary>
        public static Color32[] ComputeNoise()
        {
            int n = NoiseSize;
            var pixels = new Color32[n * n];
            var clots = Fbm(n, 4, 4, 101);
            var flow = Fbm(n, 2, 3, 202);
            var fine = Fbm(n, 8, 3, 303);
            var streaks = Fbm(n, 4, 2, 404);

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(ToByte(clots[i]), ToByte(flow[i]), ToByte(fine[i]), ToByte(streaks[i]));
            }

            return pixels;
        }

        /// <summary>Текстура шума из посчитанных пикселей.</summary>
        public static Texture2D CreateNoise(Color32[] pixels)
        {
            var texture = new Texture2D(NoiseSize, NoiseSize, TextureFormat.RGBA32, true, true)
            {
                name = "EyeHit Noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>
        /// Зона глаза по форме чёрного shape (непрозрачное - зона) с мягким краем softness (доля ширины), шириной width
        /// пикселей. Нет формы или её нельзя прочитать - левая половина экрана. alpha - R-канал зоны (для сосудов),
        /// bounds - где зона не пустая, в долях картинки.
        /// </summary>
        public static Texture2D BuildZone(Texture2D shape, float softness, int width, out float[] alpha, out int height,
            out Rect bounds)
        {
            var zone = ComputeZone(ReadShape(shape), softness, width);
            alpha = zone.Alpha;
            height = zone.Height;
            bounds = zone.Bounds;
            return CreateZone(zone, shape);
        }

        /// <summary>Зона глаза по прочитанной форме shape (см. BuildZone).</summary>
        public static Zone ComputeZone(Shape shape, float softness, int width)
        {
            float[] zone;
            int height;

            if (shape.Pixels != null)
            {
                height = Mathf.Max(8, Mathf.RoundToInt(width * (float)shape.Height / shape.Width));
                zone = Downsample(shape, width, height);
            }
            else
            {
                height = Mathf.Max(8, width * 9 / 16);
                zone = new float[width * height];

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width / 2; x++)
                    {
                        zone[y * width + x] = 1f;
                    }
                }
            }

            // мягкий край - как у EyeStabBlackMask (квадрат ширины края по строкам и столбцам, потом SmoothStep)
            int box = Mathf.RoundToInt(Mathf.Clamp01(softness) * width);

            if (box > 1)
            {
                BoxBlur(zone, width, height, box, 1);

                for (int i = 0; i < zone.Length; i++)
                {
                    zone[i] = Mathf.SmoothStep(0f, 1f, zone[i]);
                }
            }

            var wide = (float[])zone.Clone();
            BoxBlur(wide, width, height, Mathf.Max(2, Mathf.RoundToInt(0.16f * height)), 3);
            var flash = (float[])zone.Clone();
            BoxBlur(flash, width, height, Mathf.Max(2, Mathf.RoundToInt(0.07f * width)), 3);

            var pixels = new Color32[zone.Length];
            int minX = width, maxX = -1, minY = height, maxY = -1;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    float f = Mathf.Min(zone[i], flash[i] * 1.15f);
                    pixels[i] = new Color32(ToByte(zone[i]), ToByte(wide[i]), ToByte(f), 255);

                    if (zone[i] > 0.004f)
                    {
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                }
            }

            var bounds = maxX < 0
                ? new Rect(0f, 0f, 0f, 0f)
                : Rect.MinMaxRect(Mathf.Max(0, minX - 2) / (float)width, Mathf.Max(0, minY - 2) / (float)height,
                    Mathf.Min(width, maxX + 3) / (float)width, Mathf.Min(height, maxY + 3) / (float)height);

            return new Zone { Pixels = pixels, Alpha = zone, Width = width, Height = height, Bounds = bounds };
        }

        /// <summary>Текстура посчитанной зоны; shape - форма, по которой она посчитана.</summary>
        public static Texture2D CreateZone(Zone zone, Texture2D shape)
        {
            if (shape != null && !shape.isReadable)
            {
                Debug.LogWarning($"[NPC] Форма чёрного '{shape.name}' не читается: в импорте включите Read/Write. " +
                                 "Кровь в глазу - по левой половине экрана.", shape);
            }

            var texture = new Texture2D(zone.Width, zone.Height, TextureFormat.RGBA32, false, true)
            {
                name = (shape != null ? shape.name : "half") + " (eye hit zone)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(zone.Pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// Сосуды: count ветвящихся деревьев (zone - R зоны размером zoneWidth x zoneHeight) в текстуре шириной width:
        /// три четверти - от края зоны внутрь, четверть - от места удара hit (доли текстуры; x меньше 0 - нет) наружу.
        /// reach - длина ствола до этой доли высоты; толщина разная, ветки короче. Узор задаёт seed.
        /// </summary>
        public static Texture2D BuildVessels(float[] zone, int zoneWidth, int zoneHeight, int width, int count, int seed,
            float reach, Vector2 hit)
        {
            return CreateVessels(ComputeVessels(zone, zoneWidth, zoneHeight, width, count, seed, reach, hit), width, seed);
        }

        /// <summary>Пиксели сосудов (см. BuildVessels), строками по width.</summary>
        public static byte[] ComputeVessels(float[] zone, int zoneWidth, int zoneHeight, int width, int count, int seed,
            float reach, Vector2 hit)
        {
            int height = Mathf.Max(8, Mathf.RoundToInt(width * (float)zoneHeight / zoneWidth));
            var canvas = new float[width * height];
            var random = new System.Random(seed);

            // точки края и направление внутрь зоны (по градиенту размытой зоны)
            var inner = (float[])zone.Clone();
            BoxBlur(inner, zoneWidth, zoneHeight, Mathf.Max(2, Mathf.RoundToInt(0.05f * zoneHeight)), 2);
            var edge = new System.Collections.Generic.List<int>();

            for (int i = 0; i < zone.Length; i++)
            {
                if (zone[i] > 0.35f && zone[i] < 0.65f)
                {
                    edge.Add(i);
                }
            }

            if (edge.Count > 0)
            {
                // размеры прототипа (кадр 960 px) - в пикселях этой текстуры
                float s = width / 960f;
                float sx = (float)width / zoneWidth, sy = (float)height / zoneHeight;
                float trunk = Mathf.Max(60f * s, Mathf.Clamp(reach, 0.05f, 1f) * height);
                int fromHit = hit.x >= 0f ? count / 4 : 0;
                var stack = new System.Collections.Generic.Stack<(float x, float y, float angle, float w, float length)>();

                for (int k = 0; k < count; k++)
                {
                    if (k < fromHit)
                    {
                        // от места удара - во все стороны
                        stack.Push((hit.x * width + Gauss(random, 6f * s), hit.y * height + Gauss(random, 6f * s),
                            Range(random, -Mathf.PI, Mathf.PI), Range(random, 2.4f, 4.4f) * s, Range(random, 0.4f, 0.85f) * trunk));
                    }
                    else
                    {
                        int i = edge[random.Next(edge.Count)];
                        int zx = i % zoneWidth, zy = i / zoneWidth;
                        float gx = inner[zy * zoneWidth + Mathf.Min(zoneWidth - 1, zx + 1)] - inner[zy * zoneWidth + Mathf.Max(0, zx - 1)];
                        float gy = inner[Mathf.Min(zoneHeight - 1, zy + 1) * zoneWidth + zx] - inner[Mathf.Max(0, zy - 1) * zoneWidth + zx];
                        float angle = Mathf.Atan2(gy, gx) + Gauss(random, 0.6f);
                        stack.Push(((zx + 0.5f) * sx, (zy + 0.5f) * sy, angle, Range(random, 1.6f, 4.2f) * s, Range(random, 0.45f, 1f) * trunk));
                    }

                    while (stack.Count > 0)
                    {
                        var (x, y, a, w, length) = stack.Pop();
                        int steps = Mathf.Max(1, (int)(length / (4f * s)));

                        for (int step = 0; step < steps; step++)
                        {
                            a += Gauss(random, 0.25f);
                            float nx = x + 4f * s * Mathf.Cos(a), ny = y + 4f * s * Mathf.Sin(a);
                            float value = (150f + 100f * Mathf.Min(1f, w / (3f * s))) / 255f;
                            Segment(canvas, width, height, x, y, nx, ny, Mathf.Max(0.5f * s, w * 0.5f), value);
                            x = nx;
                            y = ny;
                            w *= 0.985f;

                            if (w > 0.9f * s && random.NextDouble() < 0.06)
                            {
                                float turn = (random.Next(2) == 0 ? -1f : 1f) * Range(random, 0.4f, 0.9f);
                                stack.Push((x, y, a + turn, w * Range(random, 0.55f, 0.8f), length * Range(random, 0.4f, 0.7f)));
                            }
                        }
                    }
                }
            }

            var bytes = new byte[canvas.Length];

            for (int i = 0; i < canvas.Length; i++)
            {
                bytes[i] = ToByte(canvas[i]);
            }

            return bytes;
        }

        /// <summary>Текстура сосудов шириной width из посчитанных пикселей.</summary>
        public static Texture2D CreateVessels(byte[] bytes, int width, int seed)
        {
            var texture = new Texture2D(width, bytes.Length / width, TextureFormat.R8, false, true)
            {
                name = "EyeHit Vessels " + seed,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixelData(bytes, 0);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// Зона «во весь экран» для сосудов: 1 внутри, к краю картинки плавно 0 (по краю экрана сосудам есть откуда расти).
        /// </summary>
        public static float[] FullZoneAlpha(int width, int height)
        {
            var alpha = new float[width * height];
            const int ramp = 4;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y));
                    alpha[y * width + x] = Mathf.Clamp01(d / (float)ramp);
                }
            }

            return alpha;
        }

        // Отрезок толщиной 2*radius со сглаженным краем: в каждой точке - наибольшее из того, что было, и value.
        private static void Segment(float[] canvas, int width, int height, float x0, float y0, float x1, float y1,
            float radius, float value)
        {
            float reach = radius + 1f;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - reach));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + reach));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - reach));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + reach));
            float dx = x1 - x0, dy = y1 - y0;
            float lengthSq = Mathf.Max(1e-6f, dx * dx + dy * dy);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f - x0, py = y + 0.5f - y0;
                    float t = Mathf.Clamp01((px * dx + py * dy) / lengthSq);
                    float ex = px - dx * t, ey = py - dy * t;
                    float d = Mathf.Sqrt(ex * ex + ey * ey);
                    float cover = Mathf.Clamp01(radius + 0.7f - d) * value;
                    int i = y * width + x;

                    if (cover > canvas[i])
                    {
                        canvas[i] = cover;
                    }
                }
            }
        }

        // Прозрачность формы, уменьшенная до width x height (среднее по клеткам).
        private static float[] Downsample(Shape shape, int width, int height)
        {
            var source = shape.Pixels;
            int sw = shape.Width, sh = shape.Height;
            var sum = new float[width * height];
            var count = new int[width * height];

            for (int y = 0; y < sh; y++)
            {
                int ty = Mathf.Min(height - 1, y * height / sh);

                for (int x = 0; x < sw; x++)
                {
                    int i = ty * width + Mathf.Min(width - 1, x * width / sw);
                    sum[i] += source[y * sw + x].a / 255f;
                    count[i]++;
                }
            }

            for (int i = 0; i < sum.Length; i++)
            {
                sum[i] = count[i] > 0 ? sum[i] / count[i] : 0f;
            }

            return sum;
        }

        // Среднее по отрезку box вдоль строк, потом столбцов, passes раз (3 прохода - почти как гаусс). За краем - крайний пиксель.
        private static void BoxBlur(float[] values, int width, int height, int box, int passes)
        {
            var sums = new float[Mathf.Max(width, height) + box + 1];

            for (int pass = 0; pass < passes; pass++)
            {
                BoxLines(values, width, height, box, true, sums);
                BoxLines(values, width, height, box, false, sums);
            }
        }

        private static void BoxLines(float[] values, int width, int height, int box, bool rows, float[] sums)
        {
            int length = rows ? width : height;
            int lines = rows ? height : width;
            int before = box / 2;

            for (int line = 0; line < lines; line++)
            {
                sums[0] = 0f;

                for (int k = 0; k < length + box; k++)
                {
                    int at = Mathf.Clamp(k - before, 0, length - 1);
                    sums[k + 1] = sums[k] + values[rows ? line * width + at : at * width + line];
                }

                for (int k = 0; k < length; k++)
                {
                    values[rows ? line * width + k : k * width + line] = (sums[k + box] - sums[k]) / box;
                }
            }
        }

        // Бесшовный фрактальный шум n x n: octaves слоёв, в первом cells клеток на сторону, дальше вдвое мельче.
        private static float[] Fbm(int n, int cells, int octaves, int seed)
        {
            var result = new float[n * n];
            float amplitude = 0.5f, total = 0f;

            for (int octave = 0; octave < octaves; octave++)
            {
                int c = cells << octave;
                var lattice = new float[c * c];
                var random = new System.Random(seed * 31 + octave);

                for (int i = 0; i < lattice.Length; i++)
                {
                    lattice[i] = (float)random.NextDouble();
                }

                for (int y = 0; y < n; y++)
                {
                    float fy = (float)y * c / n;
                    int y0 = (int)fy;
                    float ty = Smooth(fy - y0);
                    int y1 = (y0 + 1) % c;

                    for (int x = 0; x < n; x++)
                    {
                        float fx = (float)x * c / n;
                        int x0 = (int)fx;
                        float tx = Smooth(fx - x0);
                        int x1 = (x0 + 1) % c;
                        float a = Mathf.Lerp(lattice[y0 * c + x0], lattice[y0 * c + x1], tx);
                        float b = Mathf.Lerp(lattice[y1 * c + x0], lattice[y1 * c + x1], tx);
                        result[y * n + x] += amplitude * Mathf.Lerp(a, b, ty);
                    }
                }

                total += amplitude;
                amplitude *= 0.5f;
            }

            for (int i = 0; i < result.Length; i++)
            {
                result[i] /= total;
            }

            return result;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        // Нормальное распределение (Бокс - Мюллер).
        private static float Gauss(System.Random random, float sigma)
        {
            double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble();
            return sigma * (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        private static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
    }
}
