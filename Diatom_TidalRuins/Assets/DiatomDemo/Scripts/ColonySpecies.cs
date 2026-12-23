using System;

namespace DiatomDemo
{
    public enum SpeciesId { Unspecified, Drifter, Sinker, Tolerant }

    [Flags]
    public enum SpeciesMask
    {
        None = 0,
        Unspecified = 1,
        Drifter = 2,
        Sinker = 4,
        Tolerant = 8,
        All = Unspecified | Drifter | Sinker | Tolerant
    }

    public static class SpeciesFilters
    {
        public static bool Includes(this SpeciesMask mask, SpeciesId species)
            => (mask & (SpeciesMask)(1 << (int)species)) != 0;
    }
}
