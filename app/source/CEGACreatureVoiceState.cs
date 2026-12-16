using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class CreatureVoiceState
    {
        static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();

        internal static VoicePolicy.Gate Read(EnemyAI enemy)
        {
            if (enemy == null) return new VoicePolicy.Gate();
            Type type = enemy.GetType();
            int present = 0;
            int flags = 0;
            float meter = 0f;
            try
            {
                present |= Take(type, enemy, "isInAngerMode", VoicePolicy.AngerMode, ref flags);
                present |= Take(type, enemy, "inKillAnimation", VoicePolicy.Kill, ref flags);
                present |= Take(type, enemy, "inEatingPlayerAnimation", VoicePolicy.Kill, ref flags);
                present |= Take(type, enemy, "carryingPlayerBody", VoicePolicy.Carry, ref flags);
                FieldInfo anger = Member(type, "angerMeter");
                if (anger != null && anger.FieldType == typeof(float))
                {
                    present |= VoicePolicy.Meter;
                    object value = anger.GetValue(enemy);
                    if (value is float)
                    {
                        float number = (float)value;
                        if (!float.IsNaN(number) && !float.IsInfinity(number)) meter = number;
                        else present &= ~VoicePolicy.Meter;
                    }
                }
                present |= Take(type, enemy, "hauntingPlayer", VoicePolicy.Haunting, ref flags);
                present |= Take(type, enemy, "playerApproachedThisTime", VoicePolicy.Approached, ref flags);
                present |= Take(type, enemy, "clingingToPlayer", VoicePolicy.Cling, ref flags);
                present |= Take(type, enemy, "inDroppingOffPlayerAnim", VoicePolicy.Dropping, ref flags);
                present |= Take(type, enemy, "movingTowardsTargetPlayer", VoicePolicy.Chasing, ref flags);
                if (enemy.movingTowardsTargetPlayer) flags |= VoicePolicy.Chasing;
                FieldInfo chase = Member(type, "chasingPlayer");
                if (chase != null && typeof(UnityEngine.Object).IsAssignableFrom(chase.FieldType))
                {
                    present |= VoicePolicy.Chasing;
                    UnityEngine.Object chased = chase.GetValue(enemy) as UnityEngine.Object;
                    if (chased != null) flags |= VoicePolicy.Chasing;
                }
            }
            catch (Exception)
            {
                return new VoicePolicy.Gate();
            }
            return VoicePolicy.Read(type.Name, present, flags, meter);
        }

        static int Take(Type type, object enemy, string name, int bit, ref int flags)
        {
            FieldInfo info = Member(type, name);
            if (info == null) return 0;
            if (info.FieldType != typeof(bool)) return 0;
            object value = info.GetValue(enemy);
            if (value is bool && (bool)value) flags |= bit;
            return bit;
        }

        static FieldInfo Member(Type type, string name)
        {
            string key = type.FullName + "." + name;
            FieldInfo info;
            if (fields.TryGetValue(key, out info)) return info;
            info = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            fields[key] = info;
            return info;
        }
    }
}
