/// <summary>
/// Fired by MapGenerator once a biome has been deterministically chosen for the current seed,
/// before terrain is built. Lets audio/UI/ambience react to the world theme without referencing
/// the generator. Carries the biome id and the seed it was derived from.
/// </summary>
using System;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct BiomeSelectedEvent
    {
        public string BiomeId;
        public int Seed;
    }
}
