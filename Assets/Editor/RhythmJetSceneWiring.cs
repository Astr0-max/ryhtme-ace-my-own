#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fills in the empty inspector fields of the scene so everything is connected.
/// Only ever writes into fields that are currently empty, so anything you set by hand is kept.
/// Runs once per editor session on load, and any time from the menu:  Rhythm Jet -> Wire Scene.
/// It never saves the scene - press Ctrl+S after checking it.
/// </summary>
public static class RhythmJetSceneWiring
{
    const string MenuPath = "Rhythm Jet/Wire Scene (fill empty fields)";
    const string SessionKey = "RhythmJet.AutoWired";

    [MenuItem(MenuPath)]
    public static void WireFromMenu()
    {
        var sb = Wire();
        Debug.Log("[Rhythm Jet] " + sb.ToString());
        EditorUtility.DisplayDialog("Rhythm Jet", sb.ToString(), "OK");
    }

    [InitializeOnLoadMethod]
    static void AutoWireOnce()
    {
        if (SessionState.GetBool(SessionKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool(SessionKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            if (scene.rootCount < 2) return;   // empty scene, nothing to wire yet

            SessionState.SetBool(SessionKey, true);
            var sb = Wire();
            Debug.Log("[Rhythm Jet] Auto-wired the scene. " + sb.ToString());
        };
    }

    // ------------------------------------------------------------------ main
    static StringBuilder Wire()
    {
        var log = new StringBuilder();
        Scene scene = SceneManager.GetActiveScene();

        // ---- camera / ChaseCamera -------------------------------------------
        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
        ChaseCamera chase = cam != null ? cam.GetComponent<ChaseCamera>() : null;
        if (cam != null && chase == null)
        {
            chase = Undo.AddComponent<ChaseCamera>(cam.gameObject);
            log.AppendLine("Added ChaseCamera to " + cam.name + ".");
        }
        if (cam == null) log.AppendLine("!! No Camera in the scene - add a Main Camera.");

        // ---- Jet ------------------------------------------------------------
        JetController jet = Object.FindAnyObjectByType<JetController>();
        if (jet == null)
        {
            GameObject jetGo = FindByName("jet", "plane", "aircraft", "airplane");
            if (jetGo != null)
            {
                jet = Undo.AddComponent<JetController>(jetGo.gameObject);
                log.AppendLine("Added JetController to " + jetGo.name + ".");
            }
            else
            {
                GameObject created = new GameObject("Jet");
                Undo.RegisterCreatedObjectUndo(created, "Create Jet");
                jet = Undo.AddComponent<JetController>(created);
                log.AppendLine("!! No jet found - created an empty 'Jet' object. Parent your fbx under it named 'Model'.");
            }
        }
        else log.AppendLine("Jet: " + jet.name + ".");

        // ---- World / TrackSpawner -------------------------------------------
        TrackSpawner spawner = Object.FindAnyObjectByType<TrackSpawner>();
        if (spawner == null)
        {
            GameObject worldGo = FindByName("world", "track", "spawn", "level");
            if (worldGo == null)
            {
                worldGo = new GameObject("World");
                Undo.RegisterCreatedObjectUndo(worldGo, "Create World");
            }
            spawner = Undo.AddComponent<TrackSpawner>(worldGo);
            log.AppendLine("TrackSpawner on " + worldGo.name + ".");
        }
        else log.AppendLine("World: " + spawner.name + ".");

        // ---- GameManager ----------------------------------------------------
        GameManager gm = Object.FindAnyObjectByType<GameManager>();
        if (gm == null)
        {
            GameObject gmGo = FindByName("gamemanager", "game manager", "manager");
            if (gmGo == null)
            {
                gmGo = new GameObject("GameManager");
                Undo.RegisterCreatedObjectUndo(gmGo, "Create GameManager");
            }
            gm = Undo.AddComponent<GameManager>(gmGo);
            log.AppendLine("Added GameManager to " + gmGo.name + ".");
        }
        else log.AppendLine("GameManager: " + gm.name + ".");

        AudioSource music = gm.GetComponent<AudioSource>();
        if (music == null)
        {
            music = Undo.AddComponent<AudioSource>(gm.gameObject);
            log.AppendLine("Added AudioSource to GameManager.");
        }
        music.playOnAwake = false;
        music.loop = false;
        music.spatialBlend = 0f;

        // ---- wire them together (empty fields only) --------------------------
        bool changed = false;

        changed |= SetIfEmpty(() => jet.model, v => jet.model = v,
            FindModelChild(jet.gameObject), "Jet.Model");

        if (chase != null)
        {
            changed |= SetIfEmpty(() => chase.jet, v => chase.jet = v, jet, "ChaseCamera.Jet");
            changed |= SetIfEmpty(() => chase.game, v => chase.game = v, gm, "ChaseCamera.Game");
            EditorUtility.SetDirty(chase);
        }

        changed |= SetIfEmpty(() => gm.jet, v => gm.jet = v, jet, "GameManager.Jet");
        changed |= SetIfEmpty(() => gm.chaseCamera, v => gm.chaseCamera = v, chase, "GameManager.ChaseCamera");
        changed |= SetIfEmpty(() => gm.spawner, v => gm.spawner = v, spawner, "GameManager.Spawner");
        changed |= SetIfEmpty(() => gm.music, v => gm.music = v, music, "GameManager.Music");

        // ---- HUD texts ------------------------------------------------------
        Text scoreText = FindText("score", "points");
        Text comboText = FindText("combo", "multiplier", "streak");
        Text hitsText = FindText("hits", "hit", "tiles", "accuracy");
        Text statusText = FindText("status", "message", "center", "countdown", "go");

        changed |= SetIfEmpty(() => gm.scoreText, v => gm.scoreText = v, scoreText, "GameManager.Score Text");
        changed |= SetIfEmpty(() => gm.comboText, v => gm.comboText = v, comboText, "GameManager.Combo Text");
        changed |= SetIfEmpty(() => gm.hitsText, v => gm.hitsText = v, hitsText, "GameManager.Hits Text");
        changed |= SetIfEmpty(() => gm.statusText, v => gm.statusText = v, statusText, "GameManager.Status Text");

        if (scoreText == null && comboText == null && hitsText == null && statusText == null)
            log.AppendLine("!! No TextMeshPro texts matched (score / combo / hits / status) - HUD will be empty.");

        EditorUtility.SetDirty(gm);
        EditorUtility.SetDirty(jet);
        EditorUtility.SetDirty(spawner);

        if (changed) EditorSceneManager.MarkSceneDirty(scene);

        // ---- what still needs your hands ------------------------------------
        if (jet.model == null)
            log.AppendLine("!! Jet.Model is empty: drag your fbx child (nose pointing +Z) into it.");
        if (!AnyMaterial(spawner))
            log.AppendLine("!! TrackSpawner materials are empty (tiles will be magenta).");

        if (spawner.effect == null)
        {
            var ef = new GameObject("Effect Settings", typeof(EffectSettings)).GetComponent<EffectSettings>();
            ef.transform.SetParent(spawner.gameObject.transform, false);
            spawner.effect = ef;
        }
        if (gm.testClip == null && !FileExistsSong())
            log.AppendLine("!! No song: assign Test Clip, or put an mp3 at Assets/StreamingAssets/song.mp3.");

        log.AppendLine(changed ? "Done - press Ctrl+S to save the scene." : "Nothing was empty; scene untouched.");
        return log;
    }

    // ------------------------------------------------------------------ helpers
    static bool SetIfEmpty<T>(System.Func<T> get, System.Action<T> set, T value, string label)
        where T : class
    {
        if (value == null) return false;
        if (get() != null) return false;
        set(value);
        Debug.Log("[Rhythm Jet] " + label + " <- " + (value is Object o ? o.name : value.ToString()));
        return true;
    }

    static GameObject FindModelChild(GameObject jet)
    {
        Transform best = null;
        foreach (Transform t in jet.GetComponentsInChildren<Transform>(true))
        {
            if (t == jet.transform) continue;
            bool hasMesh = t.GetComponentInChildren<MeshRenderer>(true) != null;
            if (!hasMesh) continue;
            string n = t.name.ToLowerInvariant();
            if (n.Contains("model")) return t.gameObject;
            if (best == null) best = t;
        }
        return best != null ? best.gameObject : null;
    }

    static GameObject FindByName(params string[] keys)
    {
        GameObject rootMatch = null;
        GameObject childMatch = null;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                bool hit = false;
                foreach (string k in keys) if (n.Contains(k)) { hit = true; break; }
                if (!hit) continue;
                if (t.parent == null) { if (rootMatch == null) rootMatch = t.gameObject; }
                else if (childMatch == null) childMatch = t.gameObject;
            }
        }
        return rootMatch != null ? rootMatch : childMatch;
    }

    static Text FindText(params string[] keys)
    {
        Text best = null;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                string n = t.name.ToLowerInvariant();
                string content = (t.text ?? "").ToLowerInvariant();
                bool hit = false;
                foreach (string k in keys) if (n.Contains(k) || content.Contains(k)) { hit = true; break; }
                if (hit && best == null) best = t;
            }
        }
        return best;
    }

    static bool AnyMaterial(TrackSpawner s)
    {
        return s.tileMaterial != null || s.NoteLongTilePipeMaterial != null || s.floorMaterial != null;
    }

    static bool FileExistsSong()
    {
        return System.IO.File.Exists(System.IO.Path.Combine(Application.streamingAssetsPath, "song.mp3"));
    }
}
#endif
