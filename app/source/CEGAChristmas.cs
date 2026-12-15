using System;

namespace CEGACompany
{
    public struct ChristmasChoice
    {
        public bool Active;
        public bool Decorations;
        public bool DecorativeSnow;
        public bool WeatherBoost;
        public bool HolidayDropship;

        public int SnowfallWeight(int baseline)
        {
            if (Active && WeatherBoost) return 40;
            return baseline;
        }

        public int BlizzardWeight(int baseline)
        {
            if (Active && WeatherBoost) return 15;
            return baseline;
        }

        public float DropshipSnowyChance()
        {
            if (Active && HolidayDropship) return 1f;
            return 0f;
        }

        public string ChristmasMode()
        {
            if (Active) return "On";
            return "Off";
        }

        public bool ShowSnow()
        {
            return Active && DecorativeSnow;
        }

        public string FallingSnow()
        {
            if (Active && DecorativeSnow) return "Light";
            return "Off";
        }

        public bool EntranceLights()
        {
            return Active && Decorations;
        }

        public bool ExtraDecor()
        {
            return Active && Decorations;
        }
    }

    public struct ChristmasLatch
    {
        public bool Set;
        public bool Applied;
        public ChristmasChoice Choice;

        public void Begin(string mode, bool decorations, bool decorativeSnow, bool weatherBoost, bool holidayDropship, int month, int day)
        {
            if (Set) return;
            Set = true;
            Applied = false;
            Choice = ChristmasCalendar.Choose(mode, decorations, decorativeSnow, weatherBoost, holidayDropship, month, day);
        }

        public void End()
        {
            Set = false;
            Applied = false;
            Choice = new ChristmasChoice();
        }
    }

    public static class ChristmasCalendar
    {
        public static bool InSeason(int month, int day)
        {
            if (month == 12 && day >= 1 && day <= 31) return true;
            if (month == 1 && day >= 1 && day <= 6) return true;
            return false;
        }

        public static bool ModeActive(string mode, int month, int day)
        {
            if (string.Equals(mode, "On", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase)) return false;
            return InSeason(month, day);
        }

        public static ChristmasChoice Choose(string mode, bool decorations, bool decorativeSnow, bool weatherBoost, bool holidayDropship, int month, int day)
        {
            ChristmasChoice choice = new ChristmasChoice();
            choice.Active = ModeActive(mode, month, day);
            choice.Decorations = decorations;
            choice.DecorativeSnow = decorativeSnow;
            choice.WeatherBoost = weatherBoost;
            choice.HolidayDropship = holidayDropship;
            return choice;
        }

        public static bool NeedsFlakeSuppress(string current)
        {
            return string.IsNullOrWhiteSpace(current);
        }

        public static byte Pack(ChristmasChoice choice)
        {
            byte value = 0;
            if (choice.Active) value |= 1;
            if (choice.Decorations) value |= 2;
            if (choice.DecorativeSnow) value |= 4;
            if (choice.WeatherBoost) value |= 8;
            if (choice.HolidayDropship) value |= 16;
            return value;
        }

        public static ChristmasChoice Unpack(byte value)
        {
            ChristmasChoice choice = new ChristmasChoice();
            choice.Active = (value & 1) != 0;
            choice.Decorations = (value & 2) != 0;
            choice.DecorativeSnow = (value & 4) != 0;
            choice.WeatherBoost = (value & 8) != 0;
            choice.HolidayDropship = (value & 16) != 0;
            return choice;
        }
    }
}
