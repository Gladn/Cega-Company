using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CEGACompany
{
    internal static class SessionReportProjection
    {
        static readonly Regex Label = new Regex(@"\A[\p{L}\p{N} _.,'()+-]{1,100}\z");
        static readonly Regex Personal = new Regex(@"\d{15,}|\b(?:\d{1,3}\.){3}\d{1,3}\b");
        static JObject Fields(JObject input, params string[] keys)
        {
            var output = new JObject();
            if (input == null) return output;
            foreach (string key in keys)
            {
                JToken item = input[key];
                if (item == null) continue;
                if (item.Type == JTokenType.Null || item.Type == JTokenType.Boolean)
                    output[key] = item.DeepClone();
                else if (item.Type == JTokenType.Integer || item.Type == JTokenType.Float)
                {
                    double number;
                    if (double.TryParse(item.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                        && Math.Abs(number) < 1e15) output[key] = item.DeepClone();
                }
                else if (key == "Position" || key == "SpawnPosition" || key == "DespawnPosition" || key == "EndPosition")
                {
                    var coordinates = item as JArray;
                    if (coordinates == null) output[key] = Fields(item as JObject, "x","y","z","X","Y","Z");
                    else if (coordinates.Count == 3 && IsCoordinate(coordinates[0]) && IsCoordinate(coordinates[1]) && IsCoordinate(coordinates[2]))
                        output[key] = coordinates.DeepClone();
                }
                else if ((key == "SpawnTime" || key == "TimeOfDeath") && item.Type == JTokenType.String
                    && Regex.IsMatch((string)item, @"\A(?:\d{1,2}:\d{2}(?::\d{2})?(?: [AP]M)?)?\z")) output[key] = item.DeepClone();
                else if (item.Type == JTokenType.String && (key == "Name" || key == "Interior" || key == "Weather"
                    || key == "ItemType" || key == "Enemy" || key == "CauseOfDeath"))
                {
                    string value = (string)item;
                    if (value.Length == 0 || (Label.IsMatch(value) && !Personal.IsMatch(value))) output[key] = value;
                }
            }
            return output;
        }

        static bool IsCoordinate(JToken token)
        {
            if (token.Type != JTokenType.Float && token.Type != JTokenType.Integer) return false;
            double number;
            return double.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                && Math.Abs(number) < 1e15;
        }

        static void Rows(JObject source, JObject output, string key, params string[] fields)
        {
            JArray rows = source[key] as JArray;
            if (rows == null) return;
            var result = new JArray();
            foreach (JToken row in rows) result.Add(Fields(row as JObject, fields));
            output[key] = result;
        }

        internal static string Build(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = 32;
                JObject source = JObject.Load(reader);
                if (reader.Read()) throw new JsonReaderException("Unexpected data after stats report.");
                JObject output = Fields(source, "Seed","Version","CollectedTotal","InitialAvailableValue","TotalAvailableValue","ProfitQuota","QuotaFulfilled","DaysUntilDeadline");
                if (source["MoonInfo"] != null) output["MoonInfo"] = Fields(source["MoonInfo"] as JObject, "Name","Weather");
                if (source["DungeonInfo"] != null) output["DungeonInfo"] = Fields(source["DungeonInfo"] as JObject, "Interior","ItemCount");
                if (source["PerformanceInfo"] != null) output["PerformanceInfo"] = Fields(source["PerformanceInfo"] as JObject, "CollectedNoExtra","CollectedTotal","InitialAvailableValue","TotalAvailableValue","ExtraFromOldGift");
                if (source["QuotaInfo"] != null) output["QuotaInfo"] = Fields(source["QuotaInfo"] as JObject, "ValueSold","NewQuota");
                JObject players = source["Players"] as JObject;
                if (players != null)
                {
                    var anonymous = new JObject();
                    int index = 0;
                    foreach (JProperty player in players.Properties())
                        anonymous["player-" + (++index).ToString(CultureInfo.InvariantCulture)] = Fields(player.Value as JObject, "Alive","Disconnected","TimeOfDeath","CauseOfDeath");
                    output["Players"] = anonymous;
                }
                foreach (string key in new[] { "SpawnedItems","MissedItems" })
                    Rows(source, output, key, "ItemType","Value","SpawnPosition","DespawnPosition","ScrapInsideGiftValue","CollectedOnPreviousDay");
                foreach (string key in new[] { "IndoorSpawns","DayTimeSpawns","NightTimeSpawns" })
                    Rows(source, output, key, "Enemy","SpawnTime","TimeOfDeath","SpawnPosition","EndPosition");
                return output.ToString(Formatting.None);
            }
        }
    }
}
