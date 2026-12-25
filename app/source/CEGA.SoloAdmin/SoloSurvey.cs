using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace Cega.SoloAdmin
{
    internal sealed class SurveyEntry
    {
        internal Component Object;
        internal string Name;
        internal string Kind;
        internal float DistanceSquared;
    }

    internal sealed class SoloSurvey
    {
        internal readonly List<SurveyEntry> Entries = new List<SurveyEntry>();
        internal Component Selected;
        internal string MapInfo = "Измерение ещё не выполнено.";

        internal void Refresh()
        {
            Entries.Clear();
            if (!SoloAuthority.Allowed) return;
            Vector3 origin = SoloAuthority.LocalPlayer.transform.position;
            foreach (GrabbableObject item in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
                if (item != null && item.itemProperties != null)
                    Entries.Add(new SurveyEntry { Object = item, Name = item.itemProperties.itemName, Kind = "Лут",
                        DistanceSquared = (item.transform.position - origin).sqrMagnitude });
            foreach (EnemyAI enemy in UnityEngine.Object.FindObjectsOfType<EnemyAI>())
                if (enemy != null)
                    Entries.Add(new SurveyEntry { Object = enemy, Name = enemy.enemyType != null ? enemy.enemyType.enemyName : enemy.name, Kind = "Моб",
                        DistanceSquared = (enemy.transform.position - origin).sqrMagnitude });
            Entries.Sort(delegate(SurveyEntry a, SurveyEntry b) { return a.DistanceSquared.CompareTo(b.DistanceSquared); });
        }

        internal void Measure()
        {
            if (!SoloAuthority.Allowed) return;
            // DunGen's bounds describe the generated interior, including all its floors.
            try
            {
                RoundManager round = RoundManager.Instance;
                FieldInfo dungeonField = AccessTools.Field(typeof(RoundManager), "dungeonGenerator");
                object runtime = round == null || dungeonField == null ? null : dungeonField.GetValue(round);
                FieldInfo generatorField = runtime == null ? null : AccessTools.Field(runtime.GetType(), "Generator");
                object generator = generatorField == null ? null : generatorField.GetValue(runtime);
                PropertyInfo dungeonProperty = generator == null ? null : AccessTools.Property(generator.GetType(), "CurrentDungeon");
                object dungeon = dungeonProperty == null ? null : dungeonProperty.GetValue(generator, null);
                PropertyInfo boundsProperty = dungeon == null ? null : AccessTools.Property(dungeon.GetType(), "Bounds");
                PropertyInfo tilesProperty = dungeon == null ? null : AccessTools.Property(dungeon.GetType(), "AllTiles");
                ICollection tiles = tilesProperty == null ? null : tilesProperty.GetValue(dungeon, null) as ICollection;
                if (boundsProperty != null && tiles != null && tiles.Count > 0)
                {
                    Bounds dungeonBounds = (Bounds)boundsProperty.GetValue(dungeon, null);
                    Vector3 size = dungeonBounds.size;
                    if (size.x > 0f && size.z > 0f)
                    {
                        MapInfo = String.Format("Комплекс: {0:F0} × {1:F0} м, высота {2:F0} м. Плиток: {3}.",
                            size.x, size.z, size.y, tiles.Count);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                SoloAdminPlugin.Log.LogWarning("DunGen bounds unavailable: " + ex.GetType().Name);
            }
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            if (mesh.vertices == null || mesh.vertices.Length == 0)
            {
                MapInfo = "NavMesh ещё не готова.";
                return;
            }
            Bounds bounds = new Bounds(mesh.vertices[0], Vector3.zero);
            foreach (Vector3 vertex in mesh.vertices) bounds.Encapsulate(vertex);
            Vector3 navSize = bounds.size;
            MapInfo = String.Format("NavMesh сцены: {0:F0} × {1:F0} м, высота {2:F0} м. Точек: {3}.",
                navSize.x, navSize.z, navSize.y, mesh.vertices.Length);
        }

        internal void Clear()
        {
            Entries.Clear();
            Selected = null;
            MapInfo = "Измерение ещё не выполнено.";
        }

        internal void DrawMarker()
        {
            if (Selected == null || !SoloAuthority.Allowed) return;
            var player = SoloAuthority.LocalPlayer;
            if (player == null || player.gameplayCamera == null) return;
            Vector3 screen = player.gameplayCamera.WorldToScreenPoint(Selected.transform.position);
            float width = Screen.width, height = Screen.height;
            if (width <= 0f || height <= 0f) return;
            float distance = Vector3.Distance(player.transform.position, Selected.transform.position);
            bool offscreen = screen.z <= 0f || screen.x < 80f || screen.x > width - 80f ||
                screen.y < 25f || screen.y > height - 25f;
            string arrow = "▼";
            if (offscreen)
            {
                if (screen.z <= 0f) { screen.x = width - screen.x; screen.y = height - screen.y; }
                float dx = (screen.x - width * .5f) / (width * .5f);
                float dy = (screen.y - height * .5f) / (height * .5f);
                if (Mathf.Abs(dx) + Mathf.Abs(dy) < .001f) dx = -1f;
                arrow = Mathf.Abs(dx) >= Mathf.Abs(dy) ? (dx < 0f ? "←" : "→") : (dy < 0f ? "↓" : "↑");
                float scale = 1f / Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                screen.x = Mathf.Clamp(width * .5f + dx * scale * width * .5f, 80f, Mathf.Max(80f, width - 80f));
                screen.y = Mathf.Clamp(height * .5f + dy * scale * height * .5f, 25f, Mathf.Max(25f, height - 25f));
            }
            GUI.Label(new Rect(screen.x - 75f, height - screen.y - 12f, 150f, 24f),
                String.Format("{0} {1:F1} м", arrow, distance), GUI.skin.box);
        }
    }
}
