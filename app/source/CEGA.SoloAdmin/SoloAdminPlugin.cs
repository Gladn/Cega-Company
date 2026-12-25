using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cega.SoloAdmin
{
    [BepInPlugin("cega.company.soloadmin", "CEGA Solo Admin", "1.0.1")]
    public sealed class SoloAdminPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private static SoloAdminPlugin instance;
        private ConfigEntry<Key> panelKey;
        private ConfigEntry<float> flySpeed;
        private Harmony harmony;
        private readonly SpawnCatalog catalog = new SpawnCatalog();
        private readonly SoloSurvey survey = new SoloSurvey();
        private readonly List<Item> items = new List<Item>();
        private readonly List<EnemyType> enemies = new List<EnemyType>();
        private readonly List<SurveyEntry> observed = new List<SurveyEntry>();
        private SpawnTarget target;
        private Item selectedItem;
        private EnemyType selectedEnemy;
        private int tab;
        private int page;
        private const int PageSize = 40;
        private bool wasAllowed;
        private bool lastLanded;
        private SelectableLevel lastLevel;
        private bool enemyMode;
        private string query = "";
        private string status = "";
        private Vector2 scroll;
        private Rect window = new Rect(24, 50, 500, 485);
        private float nextSurvey;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private bool ownsCursor;
        private Font font;

        private void Awake()
        {
            instance = this;
            Log = Logger;
            panelKey = Config.Bind("Controls", "Panel key", Key.F8, "Open or close the solo host panel.");
            flySpeed = Config.Bind("Controls", "Noclip speed", 7f,
                new ConfigDescription("Flight speed in metres per second. Shift doubles it.",
                    new AcceptableValueRange<float>(2f, 30f)));
            try
            {
                harmony = new Harmony("cega.company.soloadmin");
                SoloPatches.Install(harmony);
                if (!SoloMovement.Available)
                    Log.LogWarning("Noclip unavailable: PlayerControllerB.Update no longer contains one recognized Move call.");
            }
            catch (Exception ex)
            {
                Log.LogError("Solo Admin patches failed: " + ex);
                if (harmony != null) harmony.UnpatchSelf();
                enabled = false;
                return;
            }
            try { font = Font.CreateDynamicFontFromOSFont("Arial", 16); }
            catch (Exception) { font = null; }
            Log.LogInfo("Solo Admin ready. Controls are available only to a living host with no other connected players.");
        }

        private static bool CanOpen()
        {
            PlayerControllerB p = SoloAuthority.LocalPlayer;
            return SoloAuthority.Allowed && p != null && !p.isTypingChat && !p.inTerminalMenu &&
                !p.inSpecialMenu && !p.inSpecialInteractAnimation && !p.isClimbingLadder &&
                (p.quickMenuManager == null || !p.quickMenuManager.isMenuOpen);
        }

        private void Update()
        {
            if (!SoloAuthority.Allowed)
            {
                ResetState("solo_ended", true);
                if (wasAllowed) { survey.Clear(); lastLevel = null; wasAllowed = false; }
                return;
            }
            StartOfRound round = StartOfRound.Instance;
            if (!wasAllowed || lastLevel != round.currentLevel || lastLanded != round.shipHasLanded)
            {
                if (wasAllowed) ResetState("level_changed", false);
                survey.Clear();
                lastLevel = round.currentLevel;
                lastLanded = round.shipHasLanded;
                wasAllowed = true;
            }
            if (SoloMovement.PanelOpen && !CanOpen()) ClosePanel();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && panelKey.Value != Key.None && keyboard[panelKey.Value].wasPressedThisFrame)
            {
                if (SoloMovement.PanelOpen) ClosePanel();
                else if (CanOpen()) OpenPanel();
            }
            if (SoloMovement.PanelOpen)
            {
                // The game can change the cursor lock during its own Update.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (tab == 1 && Time.unscaledTime >= nextSurvey) RefreshSurvey();
            }
            SoloMovement.Speed = flySpeed.Value;
        }

        private void OpenPanel()
        {
            if (!CanOpen()) return;
            target = SpawnTarget.Capture();
            catalog.Refresh();
            query = "";
            page = 0;
            scroll = Vector2.zero;
            status = "";
            tab = 0;
            Refilter();
            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
            ownsCursor = true;
            SoloMovement.PanelOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        internal static void CloseFromGame()
        {
            if (instance != null) instance.ClosePanel();
        }

        private void ClosePanel()
        {
            SoloMovement.PanelOpen = false;
            if (!ownsCursor) return;
            ownsCursor = false;
            if (Cursor.lockState == CursorLockMode.None)
            {
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisible;
            }
        }

        private void ResetState(string reason, bool recover)
        {
            if (SoloMovement.PanelOpen || ownsCursor) ClosePanel();
            if (SoloMovement.Enabled || SoloPatches.GodMode)
                Log.LogInfo("Solo Admin modes disabled: " + reason);
            if (SoloMovement.Enabled) SoloTelemetry.Result("ModeResult", "applied", "noclip", reason);
            if (SoloPatches.GodMode) SoloTelemetry.Result("ModeResult", "applied", "god", reason);
            SoloMovement.SetEnabled(false, recover);
            SoloPatches.GodMode = false;
            survey.Selected = null;
        }

        private void OnDestroy()
        {
            ResetState("plugin_disabled", true);
            if (harmony != null) harmony.UnpatchSelf();
            if (font != null) UnityEngine.Object.Destroy(font);
            if (instance == this) instance = null;
        }

        private void RefreshSurvey()
        {
            survey.Refresh();
            nextSurvey = Time.unscaledTime + 3f;
            Refilter();
        }

        private void Refilter()
        {
            items.Clear(); enemies.Clear(); observed.Clear();
            string search = (query ?? "").Trim();
            foreach (Item item in catalog.Items)
                if (item != null && Matches(item.itemName, search)) items.Add(item);
            foreach (EnemyType enemy in catalog.Enemies)
                if (enemy != null && Matches(enemy.enemyName, search)) enemies.Add(enemy);
            foreach (SurveyEntry entry in survey.Entries)
                if (entry.Object != null && Matches(entry.Name, search)) observed.Add(entry);
        }

        private static bool Matches(string name, string search)
        {
            return name != null && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnGUI()
        {
            if (!SoloAuthority.Allowed) return;
            Font previousFont = GUI.skin.font;
            try
            {
                if (font != null) GUI.skin.font = font;
                survey.DrawMarker();
                if (!SoloMovement.PanelOpen) return;
                window.width = Mathf.Min(500f, Screen.width - 12f);
                window.height = Mathf.Min(485f, Screen.height - 12f);
                window.x = Mathf.Clamp(window.x, 0f, Mathf.Max(0f, Screen.width - window.width));
                window.y = Mathf.Clamp(window.y, 0f, Mathf.Max(0f, Screen.height - window.height));
                window = GUILayout.Window(739142, window, DrawWindow, "CEGA · Админка хоста");
            }
            finally { GUI.skin.font = previousFont; }
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            bool god = GUILayout.Toggle(SoloPatches.GodMode, "Бессмертие");
            if (god != SoloPatches.GodMode && SoloAuthority.Allowed)
            {
                SoloPatches.GodMode = god;
                SoloTelemetry.Result("ModeResult", "applied", "god", god ? "enabled" : "disabled");
            }
            GUI.enabled = SoloMovement.Available;
            bool fly = GUILayout.Toggle(SoloMovement.Enabled, "Ноклип");
            GUI.enabled = true;
            if (fly != SoloMovement.Enabled && SoloMovement.Available && SoloAuthority.Allowed)
            {
                bool previous = SoloMovement.Enabled;
                SoloMovement.SetEnabled(fly);
                if (previous != SoloMovement.Enabled)
                    SoloTelemetry.Result("ModeResult", "applied", "noclip", fly ? "enabled" : "disabled");
            }
            if (GUILayout.Button("Закрыть", GUILayout.Width(80))) ClosePanel();
            GUILayout.EndHorizontal();
            GUILayout.Label("Полёт: WASD, пробел вверх, Ctrl вниз, Shift быстрее.");
            if (!SoloMovement.Available) GUILayout.Label("Ноклип недоступен. См. LogOutput.log.");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
                if (GUILayout.Toggle(tab == i, new string[] { "Создание", "На карте", "Размер" }[i], "button") && tab != i)
                {
                    tab = i; query = ""; page = 0; scroll = Vector2.zero; status = "";
                    if (tab == 1) RefreshSurvey(); else Refilter();
                }
            GUILayout.EndHorizontal();
            if (tab == 0) DrawSpawn();
            else if (tab == 1) DrawSurvey();
            else DrawMap();
            GUILayout.FlexibleSpace();
            if (!String.IsNullOrEmpty(status)) GUILayout.Label(status);
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        private void SearchField()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Поиск", GUILayout.Width(48));
            string next = GUILayout.TextField(query ?? "");
            if (next != query) { query = next; page = 0; scroll = Vector2.zero; Refilter(); }
            GUILayout.EndHorizontal();
        }

        private void Pages(int count)
        {
            int pages = Math.Max(1, (count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            GUILayout.BeginHorizontal();
            GUI.enabled = page > 0;
            if (GUILayout.Button("◀", GUILayout.Width(35))) { page--; scroll = Vector2.zero; }
            GUI.enabled = true;
            GUILayout.Label(String.Format("{0} / {1} · {2}", page + 1, pages, count));
            GUI.enabled = page + 1 < pages;
            if (GUILayout.Button("▶", GUILayout.Width(35))) { page++; scroll = Vector2.zero; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawSpawn()
        {
            GUILayout.BeginHorizontal();
            bool nextEnemy = GUILayout.Toggle(enemyMode, "Мобы", "button");
            bool nextItem = GUILayout.Toggle(!enemyMode, "Лут", "button");
            if (nextEnemy && !enemyMode) { enemyMode = true; page = 0; scroll = Vector2.zero; }
            if (nextItem && enemyMode) { enemyMode = false; page = 0; scroll = Vector2.zero; }
            if (GUILayout.Button("Обновить список", GUILayout.Width(120))) { catalog.Refresh(); Refilter(); }
            GUILayout.EndHorizontal();
            SearchField();
            Pages(enemyMode ? enemies.Count : items.Count);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(155));
            if (enemyMode)
            {
                for (int i = page * PageSize; i < Math.Min(enemies.Count, (page + 1) * PageSize); i++)
                {
                    EnemyType enemy = enemies[i];
                    if (enemy != null && GUILayout.Toggle(selectedEnemy == enemy, enemy.enemyName, "button"))
                        selectedEnemy = enemy;
                }
            }
            else
            {
                for (int i = page * PageSize; i < Math.Min(items.Count, (page + 1) * PageSize); i++)
                {
                    Item item = items[i];
                    if (item != null && GUILayout.Toggle(selectedItem == item, item.itemName, "button"))
                        selectedItem = item;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            GUILayout.Label(target.Valid ? String.Format("Точка: {0:F1} м", target.Distance) : "Нет точки на полу");
            if (GUILayout.Button("Обновить точку", GUILayout.Width(125))) target = SpawnTarget.Capture();
            GUILayout.EndHorizontal();
            GUILayout.Label("Наведитесь на пол перед открытием панели.");
            string selected = enemyMode ? (selectedEnemy == null ? "—" : selectedEnemy.enemyName) :
                (selectedItem == null ? "—" : selectedItem.itemName);
            GUILayout.Label("Выбрано: " + selected);
            GUILayout.BeginHorizontal();
            GUI.enabled = target.Valid && (enemyMode ? selectedEnemy != null : selectedItem != null);
            if (GUILayout.Button("Создать") && SoloAuthority.Allowed)
                status = enemyMode ? SoloSpawning.Spawn(selectedEnemy, target) : SoloSpawning.Spawn(selectedItem, target);
            GUI.enabled = target.Valid;
            if (catalog.ShlyopokBase != null && GUILayout.Button("Создать Шлёпка") && SoloAuthority.Allowed)
                status = SoloSpawning.Spawn(catalog.ShlyopokBase, target, true);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawSurvey()
        {
            SearchField();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Объектов: " + observed.Count);
            if (GUILayout.Button("Обновить")) RefreshSurvey();
            if (GUILayout.Button("Снять метку")) survey.Selected = null;
            GUILayout.EndHorizontal();
            Pages(observed.Count);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(215));
            PlayerControllerB player = SoloAuthority.LocalPlayer;
            for (int i = page * PageSize; i < Math.Min(observed.Count, (page + 1) * PageSize); i++)
            {
                SurveyEntry entry = observed[i];
                if (entry.Object == null || player == null) continue;
                float distance = Vector3.Distance(player.transform.position, entry.Object.transform.position);
                string label = String.Format("{0} · {1} · {2:F0} м", entry.Kind, entry.Name, distance);
                if (GUILayout.Toggle(survey.Selected == entry.Object, label, "button")) survey.Selected = entry.Object;
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Выберите объект для метки в поле зрения.");
        }

        private void DrawMap()
        {
            GUILayout.Label(survey.MapInfo);
            if (GUILayout.Button("Измерить NavMesh")) survey.Measure();
            GUILayout.Label("Для комплекса используются границы плиток DunGen. Если они недоступны, показывается NavMesh всей сцены, включая улицу.");
        }
    }
}
