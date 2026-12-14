namespace CEGACompany
{
    public static class PlayerMotion
    {
        public const float WalkSpeed = 5f;
        public const float SprintMultiplier = 2.25f;
        public const float CrouchDivisor = 1.5f;
        public const float TurnDegreesPerSecond = 720f;
        public const float GlanceSeconds = 0.75f;
        public const float AttackPace = 1.15f;

        public static float Speed(bool crouching, bool running, float walkSpeed)
        {
            float walk = walkSpeed > 0.1f ? walkSpeed : WalkSpeed;
            if (crouching) return walk / CrouchDivisor;
            if (running) return walk * SprintMultiplier;
            return walk;
        }

        public static int Gait(float agentSpeed, bool crouching, bool running)
        {
            if (agentSpeed < 0.05f) return 0;
            if (crouching) return 1;
            if (running) return 2;
            return 3;
        }

        public static float AppliedSpeed(int gait, float walkSpeed)
        {
            switch (gait)
            {
                case 0: return 0f;
                case 1: return Speed(true, false, walkSpeed);
                case 2: return Speed(false, true, walkSpeed);
                case 3: return Speed(false, false, walkSpeed);
                default: return Speed(false, false, walkSpeed);
            }
        }

        public static float Pace(float speed, bool charging)
        {
            if (speed <= 0f || !charging) return speed;
            return speed * AttackPace;
        }

        public static bool FaceTravel(float speedSqr, bool specialAnimation)
        {
            return !specialAnimation && speedSqr >= 0.16f;
        }

        public static bool FreshStare(float timer)
        {
            return timer >= 2f && timer <= 5.05f;
        }
    }
}
