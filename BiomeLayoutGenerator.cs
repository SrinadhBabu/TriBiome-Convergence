using System;

namespace TriBiomeConvergence
{
    public enum Biome { Snow = 0, Grass = 1, Desert = 2 }

    public struct BiomeWeights
    {
        public readonly float Snow, Grass, Desert;
        public BiomeWeights(float snow, float grass, float desert)
        { Snow = snow; Grass = grass; Desert = desert; }
    }

    /// <summary>
    /// Deterministic left-to-right three-biome layout.
    /// Returns blend weights for the terrain overlay and map generator.
    /// It does not itself modify the Cities: Skylines II world.
    /// </summary>
    public sealed class BiomeLayoutGenerator
    {
        public float SnowRegionEnd = 0.32f;
        public float DesertRegionStart = 0.68f;
        public float TransitionWidth = 0.10f;
        public float BoundaryWarp = 0.055f;
        public int Seed = 20261226;

        public float SnowMargin(float x, float y)
        {
            return SnowRegionEnd + (Noise(x*5f,y*4f)-.5f)*2f*BoundaryWarp - x;
        }

        public BiomeWeights Sample(float x, float y)
        {
            x = Clamp01(x); y = Clamp01(y);
            float warp = (Noise(x * 5.0f, y * 4.0f) - 0.5f) * 2.0f * BoundaryWarp;
            float snowEdge = SnowRegionEnd + warp;
            float desertEdge = DesertRegionStart + warp * 0.75f;

            float snow = 1f - SmoothStep(snowEdge - TransitionWidth * 0.5f,
                                         snowEdge + TransitionWidth * 0.5f, x);
            float desert = SmoothStep(desertEdge - TransitionWidth * 0.5f,
                                      desertEdge + TransitionWidth * 0.5f, x);
            float grass = Math.Max(0f, 1f - snow - desert);

            float total = snow + grass + desert;
            if (total <= 0.0001f) return new BiomeWeights(0, 1, 0);
            return new BiomeWeights(snow / total, grass / total, desert / total);
        }

        public Biome DominantBiome(float x, float y)
        {
            BiomeWeights w = Sample(x, y);
            if (w.Snow > 0.5f) return Biome.Snow;
            return w.Desert > w.Grass ? Biome.Desert : Biome.Grass;
        }

        private float Noise(float x, float y)
        {
            // Smooth value noise, deterministic and dependency-free.
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float tx = Fade(x - x0), ty = Fade(y - y0);
            float a = Hash(x0, y0), b = Hash(x0 + 1, y0);
            float c = Hash(x0, y0 + 1), d = Hash(x0 + 1, y0 + 1);
            return Lerp(Lerp(a, b, tx), Lerp(c, d, tx), ty);
        }

        private float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)Seed;
                h ^= (uint)x * 0x8DA6B343u;
                h ^= (uint)y * 0xD8163841u;
                h ^= h >> 13; h *= 0x85EBCA6Bu;
                h ^= h >> 16; h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Clamp01((x - a) / Math.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }
        private static float Fade(float t) { return t * t * (3f - 2f * t); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float Clamp01(float v) { return Math.Max(0f, Math.Min(1f, v)); }
    }
}
