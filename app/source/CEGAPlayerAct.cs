using System;

namespace CEGACompany
{
    public static class PlayerAct
    {
        public const float NoticeDistance = 12f;
        public const float WatchDistance = 16f;
        public const float LookDot = 0.45f;

        public enum Kind
        {
            Patient,
            Stealthy,
            Impatient
        }

        public static Kind Temper(string personality)
        {
            if (personality == "Stealthy") return Kind.Stealthy;
            if (personality == "Aggressive" || personality == "Insane") return Kind.Impatient;
            return Kind.Patient;
        }

        public static float FollowDistance(Kind kind)
        {
            if (kind == Kind.Stealthy) return 8f;
            return 5f;
        }

        public static float CloseDistance(Kind kind)
        {
            if (kind == Kind.Stealthy) return 6.5f;
            return 3.5f;
        }

        public static float Grace(Kind kind)
        {
            if (kind == Kind.Impatient) return 4f;
            if (kind == Kind.Stealthy) return 5f;
            return 6f;
        }

        // Limit is how long the mimic stays patient, not a maximum scene length.
        // While the player is watching, Release stays false even after this time.
        public static float Limit(Kind kind)
        {
            if (kind == Kind.Impatient) return 8f;
            if (kind == Kind.Stealthy) return 40f;
            return 60f;
        }

        public static float Commit(Kind kind)
        {
            if (kind == Kind.Impatient) return 1.2f;
            if (kind == Kind.Stealthy) return 1.5f;
            return 2.5f;
        }

        public static bool Noticed(float horizontalSquare, float vertical, float range, bool blocked, bool living)
        {
            if (!living || blocked || range < 0f) return false;
            float verticalSquare = vertical * vertical;
            return horizontalSquare + verticalSquare <= range * range;
        }

        public static bool Looking(float dot, float distance, bool blocked)
        {
            if (blocked || distance > WatchDistance) return false;
            return dot >= LookDot;
        }

        public static bool Charge(Kind kind, bool committed, bool livingTarget)
        {
            return kind == Kind.Impatient && committed && livingTarget;
        }

        public static bool Release(Kind kind, float elapsed, bool watched, float unseenFor)
        {
            if (elapsed < Grace(kind) || watched) return false;
            float need = Commit(kind);
            if (elapsed >= Limit(kind) && need > 1.2f) need = 1.2f;
            return unseenFor >= need;
        }
    }
}
