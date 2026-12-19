namespace SpaceMMO
{
    // One sequence per simulation. Zero is reserved for an empty reference.
    internal sealed class SectorIdentity
    {
        private uint last;
        public uint Allocate() => checked(++last);
    }
}
