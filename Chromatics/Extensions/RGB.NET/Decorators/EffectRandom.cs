using System;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    /// <summary>
    /// Random numbers for effects, repeatable when a seed is set.
    /// </summary>
    public static class EffectRandom
    {
        // Tests set this so two runs of an effect can be compared.
        public static int? Seed { get; set; }

        public static Random Create() => Seed is int seed ? new Random(seed) : new Random();

        public static bool CoinFlip() => Create().Next(2) == 0;
    }
}
