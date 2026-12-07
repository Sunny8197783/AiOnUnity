using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Game;
using AiOn.Game.Packs;
using AiOn.Story.Packs;
using AiOn.UI;
using Newtonsoft.Json;
using UnityEngine;

namespace AiOn.Story
{
    /// <summary>
    /// Starts the game on the Boot scene: the StoryDirector (the original app.js: title screen, chapters with retries,
    /// saves, keys) running the ported chapters on the UnityStoryHost. Saves, the gallery and the run records are kept
    /// in one JSON file under the persistent data folder (the original kept them in localStorage).
    /// </summary>
    [RequireComponent(typeof(UnityStoryHost))]
    public class StoryRunner : MonoBehaviour
    {
        public StoryDirector Director { get; private set; }

        async void Start()
        {
            var host = GetComponent<UnityStoryHost>();
            var session = FindFirstObjectByType<GameSession>();
            if (!session || !host.overlay) { Debug.LogError("[StoryRunner] the Boot scene needs a GameSession and a StoryOverlay"); return; }
            var facts = session.FactsData; // facts.json + facts-ext.json (Facts.Empty when the session has none)
            LoadScenarioPacks(facts); // before the director boots (contract §6)
            StoryScreens.Register(host, session);

            // The host-side visuals the story drives: blasts, fires, rubble, debris (danger layer) and cutscene letterbox, titles, missiles.
            var dangerFx = new UnityDangerFx(host);
            var parts = DirectorParts.Default(dangerFx: dangerFx, cineFx: new UnityCineFx(host));
            Director = new StoryDirector(session.Rules, facts, host, host.overlay, host, host, new FileStoryStore(), parts: parts, reduceMotion: host.settings.ReduceMotion);
            Director.NowMs = () => Time.realtimeSinceStartupAsDouble * 1000.0;
            var rng = new System.Random();
            Director.Random = () => rng.NextDouble();
            host.getState = () => Director.G;
            // The Director itself listens to host.Key / host.Blocked (its engine is this host); subscribing here as well ran every key twice.
            Director.Log = (what, e) => Debug.LogError($"[StoryRunner] {what}: {e}");
            // 장면 바로가기 / 교사용 30분 모드: the prepared states shipped in Resources/Demo/<id>.json
            Director.PreparedSave = id =>
            {
                var asset = Resources.Load<TextAsset>(SceneSelect.ResourceFolder + "/" + id);
                return asset != null ? asset.text : null;
            };
            // The hands (engine/actions.js): picking up and setting down loose things (no punch, nothing thrown at people).
            if (!TryGetComponent(out PlayerHands hands)) hands = gameObject.AddComponent<PlayerHands>(); // not ??: a missing component is a fake null in the Editor
            hands.host = host; hands.dangerFx = dangerFx;
            hands.Random = () => rng.NextDouble();
            Director.DropHeld = hands.Drop;
            dangerFx.SpawnLoose = hands.Spawn; // blast bricks and rocks become loose things (actions.spawn)

            // The settings the host owns (app.js applySettings): sound, sensitivity, graphics tier and its governor, text
            // scale, reduced motion, the experience profile's body and senses; and the pause menu's way back to the title.
            host.settings = Director.StorySettings; // one settings object: the camera shake and the menus read what the Director wrote
            if (!TryGetComponent(out AiOn.Settings.HostSettings hostSettings)) hostSettings = gameObject.AddComponent<AiOn.Settings.HostSettings>();
            var savedQ = AiOn.Settings.QualityTiers.Saved(Director.Settings["quality"]?.Type == Newtonsoft.Json.Linq.JTokenType.String ? (string)Director.Settings["quality"] : null,
                Director.Settings["qualityAuto"]?.Type == Newtonsoft.Json.Linq.JTokenType.Boolean && (bool)Director.Settings["qualityAuto"]);
            Director.Settings["quality"] = savedQ.quality ?? AiOn.Settings.HostSettings.DetectTier(); // 'auto': detected once and remembered
            Director.Settings["qualityAuto"] = savedQ.auto;
            Director.ApplyHostSettings = hostSettings.Apply;
            Director.Speak = hostSettings.Speak;
            hostSettings.Stepped = (q, label) => Director.OnQualityChange(q, label, true);
            Director.MenuRequested = AiOn.Settings.TitleReturn.ToTitle;
            Director.ApplySettings();

            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            try { await Director.Boot(); }
            // after a title return: the old scene's teardown, not an error; while quitting the HUD is torn down under the
            // title loop, which then trips over destroyed objects: not an error either
            catch (Exception e) { if (!Director.Stale && !_quitting && this) Debug.LogException(e); }
        }

        /// <summary>
        /// Scenario packs (Resources/ScenarioPacks/*.json, Game/Packs): parsed, validated against the facts the game runs on and
        /// registered. A bad pack is skipped with one "[packs] id: reason" warning; nothing here ever stops the game.
        /// </summary>
        static void LoadScenarioPacks(Facts facts)
        {
            PackRunner.OnError = (id, e) => Debug.LogWarning($"[packs] {id}: {e.Message}");
            try
            {
                var files = Resources.LoadAll<TextAsset>(ScenarioPacks.ResourceFolder).Where(a => a != null).Select(a => (a.name, a.text)).ToList();
                var ids = ScenarioPacks.LoadAll(files, facts, m => Debug.LogWarning(m));
                if (ids.Count > 0) Debug.Log($"[packs] registered: {string.Join(", ", ids)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[packs] loading failed: " + e.Message);
                ScenarioPacks.Reset();
            }
        }

        static bool _quitting;
        static void OnQuitting() => _quitting = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _quitting = false;

#if UNITY_EDITOR
        // Packs live in statics and leaving Play mode does not reload the domain: back in Edit mode the game is the original
        // again (contract §1: EditMode tests that do not register a pack see 13 endings and the original deed table).
        // EnteredEditMode comes after the last save of the run, so a seen pack ending is never dropped from the gallery.
        [UnityEditor.InitializeOnLoadMethod]
        static void ResetPacksOnEditMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state != UnityEditor.PlayModeStateChange.EnteredEditMode) return;
            ScenarioPacks.Reset();
            PackRunner.OnError = null;
        }
#endif
    }

    /// <summary>The original's localStorage as a JSON file (save, gallery, records, settings). A player's file from the
    /// folder before the competition build is copied over once at startup (SaveFolderMigration).</summary>
    public sealed class FileStoryStore : IStoryStore
    {
        readonly string _path = Path.Combine(Application.persistentDataPath, SaveFolderMigration.StoreFile);
        Dictionary<string, string> _data;

        Dictionary<string, string> Data
        {
            get
            {
                if (_data != null) return _data;
                // a crash between writing the .tmp and swapping it in leaves only the .tmp: read that rather than start empty
                var src = File.Exists(_path) ? _path : File.Exists(_path + ".tmp") ? _path + ".tmp" : null;
                try { _data = src != null ? JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(src)) : null; }
                catch (Exception e) { Debug.LogWarning($"[Store] unreadable {src}: {e.Message}"); }
                return _data ??= new Dictionary<string, string>();
            }
        }

        public string Get(string key) => Data.TryGetValue(key, out var v) ? v : null;

        public void Set(string key, string value)
        {
            if (value == null) Data.Remove(key); else Data[key] = value;
            var tmp = _path + ".tmp";
            try
            {
                File.WriteAllText(tmp, JsonConvert.SerializeObject(Data)); // write then swap: a crash never leaves half a file
                if (!File.Exists(_path)) File.Move(tmp, _path);
                else
                {
                    try { File.Replace(tmp, _path, null); } // one atomic swap, no moment without a store
                    catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
                    {
                        // a file system without Replace: the old swap (the loader reads the .tmp if a crash falls between)
                        File.Delete(_path);
                        File.Move(tmp, _path);
                    }
                }
            }
            catch (Exception e)
            {
                // IStoryStore: may lose data, never throws (a full disk, a read-only folder, a file held by antivirus or sync)
                Debug.LogWarning($"[Store] could not write {_path}: {e.Message}");
            }
        }
    }
}
