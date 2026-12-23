namespace CEGACompany
{
    internal static class DoorwayChancePolicy
    {
        // Halve the probability of leaving an eligible overlapping doorway pair closed.
        // DunGen's per-tile overrides and geometric eligibility checks remain in control.
        internal static float IncreaseConnections(float chance)
        {
            if (float.IsNaN(chance) || float.IsInfinity(chance) || chance < 0f || chance > 1f)
                return chance;
            return chance + (1f - chance) * 0.5f;
        }
    }
}