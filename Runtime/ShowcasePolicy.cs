using UnityEngine;

namespace Kare.BV
{
    // One ticket per loaded showcase. An additive UI scene cannot reopen a ticket.
    internal sealed class ShowcasePolicy
    {
        internal const string Scene = "TR01_showcase";
        internal bool Loaded
        {
            get; private set;
        }
        internal int Generation
        {
            get; private set;
        }
        bool issued;

        internal bool Enter(string name)
        {
            if (Loaded || name != Scene)
                return false;
            Generation++;
            Loaded = true;
            issued = false;
            return true;
        }

        internal bool Leave(string name)
        {
            if (!Loaded || name != Scene)
                return false;
            Loaded = false;
            return true;
        }

        internal bool Current(int generation, string loadedScene) =>
            Loaded && generation == Generation && loadedScene == Scene;

        internal bool Claim(int generation, string loadedScene, bool alreadyPresent)
        {
            if (!Current(generation, loadedScene) || issued)
                return false;
            // Mark even a failed native request as issued. A native exception can occur
            // after Instantiate and retrying then would create a second vehicle.
            issued = true;
            return !alreadyPresent;
        }

        internal const float Heading = 256.8f;
    }
}
