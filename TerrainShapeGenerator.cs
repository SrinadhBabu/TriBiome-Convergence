using System;
namespace TriBiomeConvergence
{
    public sealed class TerrainShapeGenerator
    {
        private readonly BiomeLayoutGenerator layout;
        private readonly int seed;
        public TerrainShapeGenerator(BiomeLayoutGenerator layout)
        {
            this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
            seed = layout.Seed;
        }

        public float Sample(float x, float z)
        {
            x = Clamp01(x);
            z = Clamp01(z);
            BiomeWeights weights = layout.Sample(x, z);
            float broad = Noise(x * 3.5f, z * 3.5f, 11);
            float detail = Noise(x * 15f, z * 15f, 23);
            float ridge = 1f - Math.Abs(2f * Noise(x * 6f, z * 6f, 37) - 1f);
            ridge *= ridge;
            float alpine = 0.10f + 0.19f * ridge + 0.045f * broad + 0.012f * detail;
            float grass = 0.095f + 0.025f * broad + 0.008f * detail;
            float plateau = Smooth(0.48f, 0.62f, Noise(x * 7f, z * 7f, 53));
            float desert = 0.09f + 0.10f * plateau + 0.025f * broad + 0.007f * detail;
            float height = weights.Snow * alpine + weights.Grass * grass + weights.Desert * desert;
            float phase = (seed & 1023) * (float)(2.0 * Math.PI / 1024.0);
            float riverX = 0.50f + 0.045f * (float)Math.Sin(z * 6.283185f + phase)
            + 0.018f * (2f * Noise(0.7f, z * 3f, 71) - 1f);
            float valley = 1f - Smooth(0.008f, 0.045f, Math.Abs(x - riverX));
            height = height * (1f - valley) + 0.065f * valley;
            return Clamp01(height);
        }

        public ushort[] Generate(int resolution)
        {
            if (resolution < 2 || resolution > 4096)
                throw new ArgumentOutOfRangeException(nameof(resolution));
            var result = new ushort[checked(resolution * resolution)];
            float scale = 1f / (resolution - 1);
            for (int z = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                    result[z * resolution + x] = (ushort)Math.Round(Sample(x * scale, z * scale) * 65535f);
            return result;
        }

        private float Noise(float x, float z, int salt)
        {
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float tx = Fade(x - ix), tz = Fade(z - iz);
            float a = Lerp(Hash(ix, iz, salt), Hash(ix + 1, iz, salt), tx);
            float b = Lerp(Hash(ix, iz + 1, salt), Hash(ix + 1, iz + 1, salt), tx);
            return Lerp(a, b, tz);
        }
        private float Hash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)seed ^ (uint)(x * 374761393) ^ (uint)(z * 668265263) ^ (uint)(salt * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00ffffffu) / 16777215f;
            }
        }

        private static float Clamp01(float v) { return Math.Max(0f, Math.Min(1f, v)); }
        private static float Fade(float v) { return v * v * (3f - 2f * v); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float Smooth(float a, float b, float v) { return Fade(Clamp01((v - a) / (b - a))); }
    }
}