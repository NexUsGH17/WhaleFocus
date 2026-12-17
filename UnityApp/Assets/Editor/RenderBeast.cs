using System.IO;
using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhaleFocus;

public static class RenderBeast
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var built = SceneFactory.Build(new SceneFactory.Config {
            characterPrefab = Layout.EnsurePrefab(), buildHud = false,
            store = new PomodoroStore(Path.Combine(Layout.PreviewDir, "_beast_state"))
        });
        var beast = built.root.GetComponent<BeastScene>();
        var position = built.camera.transform.position;
        var source = built.character.GetComponentsInChildren<Renderer>(true)
            .SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
        var colors = source.Select(m => m.HasProperty("_Color") ? m.GetColor("_Color") : Color.clear).ToArray();
        beast.Enter();
        if (beast.Characters.Count != 8 || beast.Session.workers.Any(w => w.state != WorkerState.Thinking))
            throw new Exception("Eight clones / seven Thinking workers required");
        var first = beast.Characters[0].GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToArray();
        var second = beast.Characters[1].GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToArray();
        if (first.Intersect(second).Any() || first.Intersect(source).Any()) throw new Exception("Shared character materials");
        var rest = beast.Characters[0].transform.position;
        beast.Whip(0); beast.Pose(.075f);
        if (beast.Characters[0].transform.position.y <= rest.y) throw new Exception("Missing whip reaction");
        beast.Pose(.20f);
        if (beast.Characters[0].transform.position != rest || beast.Lash.positionCount != 8) throw new Exception("Whip reset");
        beast.Exit();
        if (!built.character.activeSelf || built.camera.transform.position != position || beast.Stage != null)
            throw new Exception("Toggle restoration failed");
        for (int i=0;i<source.Length;i++)
            if (source[i].HasProperty("_Color") && source[i].GetColor("_Color") != colors[i]) throw new Exception("Source tint changed");
        beast.Enter();
        Canvas.ForceUpdateCanvases();
        beast.Pose(0);
        ShotUtil.Render(built.camera, 2400, 1350, Path.Combine(Layout.PreviewDir, "L_beast.png"));
        Debug.Log("BEAST RENDER characters=" + beast.Characters.Count);
        Debug.Log("BEAST SCENE CHECKS PASS: clones, material isolation, whip timing, restore, re-entry");
    }
}
