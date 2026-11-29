namespace DoorsExpanded
{
    public static class DoorFootprint
    {
        // A footprint of sizeX by sizeZ cells keeps its shape when turned by a half turn or not at all, or when it is square.
        // Rotations are the game's Rot4.AsInt: 0 north, 1 east, 2 south, 3 west.
        public static bool KeepsShape(int sizeX, int sizeZ, int fromRotation, int toRotation) =>
            sizeX == sizeZ || fromRotation % 2 == toRotation % 2;
    }
}
