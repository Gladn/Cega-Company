using System;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class CreatureVoiceState
    {
        internal static VoicePolicy.Gate Read(EnemyAI enemy)
        {
            VoicePolicy.Gate gate = new VoicePolicy.Gate();
            if (enemy == null) return gate;
            string name = enemy.GetType().Name;
            try
            {
                gate = VoicePolicy.Read(name,
                    Flag(enemy, "isInAngerMode"),
                    Flag(enemy, "inKillAnimation") || Flag(enemy, "inEatingPlayerAnimation"),
                    Flag(enemy, "carryingPlayerBody"),
                    Number(enemy, "angerMeter"),
                    Field(enemy, "hauntingPlayer") != null,
                    Flag(enemy, "playerApproachedThisTime"),
                    Field(enemy, "clingingToPlayer") != null,
                    Flag(enemy, "inDroppingOffPlayerAnim"),
                    enemy.movingTowardsTargetPlayer || Field(enemy, "chasingPlayer") != null);
            }
            catch (Exception)
            {
                return new VoicePolicy.Gate();
            }
            return gate;
        }

        static bool Flag(object enemy, string field)
        {
            object value = Field(enemy, field);
            return value is bool && (bool)value;
        }

        static float Number(object enemy, string field)
        {
            object value = Field(enemy, field);
            return value is float ? (float)value : 0f;
        }

        static object Field(object enemy, string field)
        {
            FieldInfo info = enemy.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return info == null ? null : info.GetValue(enemy);
        }
    }
}
