using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Menü:  Metroidvania > 3 - Gece Atmosferi Uygula
// Açık sahneye gece görünümü ekler (sahneyi baştan kurmaz):
//  - Gökyüzü, yıldızlar, ay ve iki katman parallax dağ
//  - Ateş böcekleri
//  - Karanlık mavi genel ışık, karakterde fener, bank ve yeteneklerde parıltı
//  - Bloom (ışıma) ve vignette (kenar kararması)
// Tekrar çalıştırmak güvenlidir: önce eskisini siler.
public static class NightAtmosphere
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string NightDir = Root + "/Night";
    const string BackgroundName = "NightBackground";
    const string SkyLayersName = "NightSkyLayers";
    const string VolumeName = "NightVolume";
    const string LightName = "NightLight";

    [MenuItem("Metroidvania/3 - Gece Atmosferi Uygula")]
    public static void ApplyMenu()
    {
        if (Camera.main == null)
        {
            EditorUtility.DisplayDialog("Gece Atmosferi",
                "Açık sahnede Main Camera bulunamadı. Önce HKDraft sahnesini açın.", "Tamam");
            return;
        }

        if (!Apply()) return;

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Gece atmosferi uygulandı! Play'e bas.");
    }

    public static bool Apply()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        if (!AssetDatabase.IsValidFolder(NightDir)) AssetDatabase.CreateFolder(Root, "Night");

        Sprite sky = ImportSprite("NightSky.png", FilterMode.Bilinear, false);
        Sprite stars = ImportSprite("Stars.png", FilterMode.Point, true);
        Sprite moon = ImportSprite("Moon.png", FilterMode.Point, false);
        Sprite far = ImportSprite("MountainsFar.png", FilterMode.Point, true);
        Sprite near = ImportSprite("MountainsNear.png", FilterMode.Point, true);
        Sprite firefly = ImportSprite("Firefly.png", FilterMode.Bilinear, false);
        if (sky == null || stars == null || moon == null || far == null || near == null || firefly == null)
        {
            Debug.LogError("Gece atmosferi: Sprite dosyaları bulunamadı (" + SpriteDir + "). Ctrl+R ile yenileyip tekrar dene.");
            return false;
        }

        Material unlit = GetUnlitMaterial();
        RemoveOld(cam);

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.09f, 1f);

        // ---- 1) Kamerayla birlikte giden katmanlar: gökyüzü, yıldızlar, ay ----
        var skyLayers = new GameObject(SkyLayersName).transform;
        skyLayers.SetParent(cam.transform, false);
        skyLayers.localPosition = new Vector3(0f, 0f, 20f);

        SpriteRenderer skySr = CreateSprite("Sky", skyLayers, sky, -100, unlit);
        // Sprite 1x64 piksel = 0.0625 x 4 birim → ekranı kaplayacak kadar büyüt
        skySr.transform.localScale = new Vector3(40f / 0.0625f, 16f / 4f, 1f);

        SpriteRenderer starsSr = CreateSprite("Stars", skyLayers, stars, -95, unlit);
        starsSr.drawMode = SpriteDrawMode.Tiled;
        starsSr.size = new Vector2(40f, 16f);

        SpriteRenderer moonSr = CreateSprite("Moon", skyLayers, moon, -92, unlit);
        moonSr.transform.localPosition = new Vector3(6.5f, 3.2f, 0f);

        // ---- 2) Parallax dağlar ----
        var bgRoot = new GameObject(BackgroundName).transform;
        Vector3 camPos = cam.transform.position;

        CreateMountainLayer("MountainsFar", bgRoot, far, unlit, -80,
            new Vector3(camPos.x, camPos.y - 2f, 0f), new Vector2(0.85f, 0.9f), cam.transform);
        CreateMountainLayer("MountainsNear", bgRoot, near, unlit, -70,
            new Vector3(camPos.x, camPos.y - 3.5f, 0f), new Vector2(0.7f, 0.85f), cam.transform);

        // ---- 3) Ateş böcekleri ----
        var flies = new GameObject("Fireflies").AddComponent<Fireflies>();
        flies.transform.SetParent(bgRoot, false);
        flies.sprite = firefly;
        flies.material = unlit;

        // ---- 4) Işıklar ----
        SetupGlobalLight();

        GameObject player = GameObject.Find("Player");
        if (player != null)
            AddPointLight(player.transform, new Color(1f, 0.88f, 0.7f), 6.5f, 0.85f);

        foreach (GameObject rootGO in SceneRoots())
        {
            foreach (Bench bench in rootGO.GetComponentsInChildren<Bench>(true))
                AddPointLight(bench.transform, new Color(1f, 0.75f, 0.4f), 4f, 1.1f);

            foreach (AbilityPickup pickup in rootGO.GetComponentsInChildren<AbilityPickup>(true))
            {
                SpriteRenderer psr = pickup.GetComponent<SpriteRenderer>();
                Color c = psr != null ? psr.color : Color.white;
                AddPointLight(pickup.transform, c, 2.5f, 1.3f);
            }
        }

        // ---- 5) Bloom ve vignette ----
        SetupVolume(cam);
        return true;
    }

    // ---------------- Yardımcılar ----------------

    static SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, int order, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        return sr;
    }

    static void CreateMountainLayer(string name, Transform parent, Sprite sprite, Material mat, int order,
        Vector3 position, Vector2 factor, Transform cam)
    {
        SpriteRenderer sr = CreateSprite(name, parent, sprite, order, mat);
        sr.transform.position = position;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(400f, sprite.bounds.size.y); // yatayda uzun şerit
        var parallax = sr.gameObject.AddComponent<ParallaxLayer>();
        parallax.cam = cam;
        parallax.factor = factor;
    }

    static void SetupGlobalLight()
    {
        Light2D global = null;
        GameObject existing = GameObject.Find("Global Light 2D");
        if (existing != null) global = existing.GetComponent<Light2D>();
        if (global == null)
        {
            global = new GameObject("Global Light 2D").AddComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
        }
        global.intensity = 0.45f;
        global.color = new Color(0.55f, 0.65f, 1f);
        EditorUtility.SetDirty(global);
    }

    static void AddPointLight(Transform parent, Color color, float radius, float intensity)
    {
        var go = new GameObject(LightName);
        go.transform.SetParent(parent, false);
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.pointLightInnerRadius = 0.3f;
        light.pointLightOuterRadius = radius;
        light.intensity = intensity;
        light.color = color;
    }

    static void SetupVolume(Camera cam)
    {
        string path = NightDir + "/NightProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.active = true;
        bloom.threshold.Override(0.85f);
        bloom.intensity.Override(1.1f);
        bloom.scatter.Override(0.7f);

        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(true);
            AssetDatabase.AddObjectToAsset(vignette, profile);
        }
        vignette.active = true;
        vignette.color.Override(Color.black);
        vignette.intensity.Override(0.38f);
        vignette.smoothness.Override(0.45f);

        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(vignette);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volume = new GameObject(VolumeName).AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;

        // Kamerada post-processing açık olmalı
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }
    }

    static Material GetUnlitMaterial()
    {
        string path = NightDir + "/SpriteUnlit.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) return null; // bulunamazsa varsayılan (ışıklı) malzeme kullanılır

        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void RemoveOld(Camera cam)
    {
        var toDelete = new List<GameObject>();

        Transform oldSky = cam.transform.Find(SkyLayersName);
        if (oldSky != null) toDelete.Add(oldSky.gameObject);

        foreach (GameObject rootGO in SceneRoots())
        {
            if (rootGO.name == BackgroundName || rootGO.name == VolumeName)
            {
                toDelete.Add(rootGO);
                continue;
            }
            foreach (Transform t in rootGO.GetComponentsInChildren<Transform>(true))
                if (t.name == LightName) toDelete.Add(t.gameObject);
        }

        foreach (GameObject go in toDelete)
            if (go != null) Object.DestroyImmediate(go);
    }

    static GameObject[] SceneRoots()
    {
        return UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
    }

    static Sprite ImportSprite(string fileName, FilterMode filter, bool fullRectMesh)
    {
        string path = SpriteDir + "/" + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;

        if (fullRectMesh)
        {
            // Döşeme (Tiled) çizim için gerekli
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        importer.spritePixelsPerUnit = 16f;
        importer.filterMode = filter;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
