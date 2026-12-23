namespace CEGACompany
{
    internal static class DoorwayChancePolicy
    {
        // Connect all eligible overlapping doorway pairs.
        // DunGen's per-tile overrides and geometric eligibility checks remain in control.
        internal static float IncreaseConnections(float chance)
        {
            if (float.IsNaN(chance) || float.IsInfinity(chance) || chance < 0f || chance > 1f)
                return chance;
            return 1f;
        }
    }
}