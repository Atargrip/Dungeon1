using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Создаёт сцену Assets/Scenes/PlayerScene.unity с управляемым персонажем.
// Запуск: меню Tools > Create Player Scene (или batch-режим через PlayerSceneBuilder.Run).
public static class PlayerSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/PlayerScene.unity";

    [MenuItem("Tools/Create Player Scene")]
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Пол
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(4f, 1f, 4f);

        // Несколько препятствий, чтобы было по чему прыгать
        CreateBox("Platform_1", new Vector3(3f, 0.5f, 2f), new Vector3(3f, 1f, 3f));
        CreateBox("Platform_2", new Vector3(-4f, 1f, -1f), new Vector3(2f, 2f, 2f));
        CreateBox("Platform_3", new Vector3(0f, 1.5f, 6f), new Vector3(4f, 3f, 1f));

        // Персонаж
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        player.transform.position = new Vector3(0f, 1f, 0f);
        var rb = player.AddComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        player.AddComponent<PlayerController>();
        player.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.2f, 0.6f, 1f));

        // Камера следует за персонажем
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 6f, -10f);
            var follow = cam.gameObject.AddComponent<CameraFollow>();
            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = player.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log("PlayerScene создана: " + ScenePath);
    }

    private static void CreateBox(string name, Vector3 position, Vector3 scale)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.position = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.6f, 0.6f, 0.6f));
    }

    private static Material MakeMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { color = color };
        return mat;
    }
}
