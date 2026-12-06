using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Warrok 3D modelini Kabuk Muhafız boss'una takar.
// Modelin kendi animasyonu yok: oyuncunun Mixamo animasyonları (kılıç kombosu, zıplama, ölüm)
// Humanoid olduğu için Warrok'a da uygulanır.
public static class BossModelSetup
{
    const string Root = "Assets/Metroidvania";
    const string CharDir = Root + "/Characters";
    const string AnimDir = Root + "/Animator";
    const string ControllerPath = AnimDir + "/WarrokAnimator.controller";
    const string MaterialPath = CharDir + "/WarrokUnlit.mat";
    const string ModelChildName = "Model3D";

    // Modelin dünyadaki boyu (birim). Boss'un çarpışma kutusu ~2.8 birim.
    const float TargetHeight = 3.6f;

    // Boss modeline ait dosyalar (oyuncu kurulumu bunları atlar)
    public static bool IsBossAsset(string path)
    {
        string n = Path.GetFileName(path).ToLowerInvariant();
        return n.Contains("warrok") || n.StartsWith("bear_");
    }

    static string ModelPath
    {
        get
        {
            if (!AssetDatabase.IsValidFolder(CharDir)) return null;
            return Directory.GetFiles(CharDir, "*.fbx").Select(p => p.Replace('\\', '/'))
                .FirstOrDefault(p => Path.GetFileName(p).ToLowerInvariant().Contains("warrok"));
        }
    }

    [MenuItem("Metroidvania/8 - Boss'a Warrok Modelini Uygula")]
    static void ApplyMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Warrok", "Oyun çalışırken uygulanamaz. Önce Play'i durdur.", "Tamam");
            return;
        }
        GuardianBoss boss = Object.FindAnyObjectByType<GuardianBoss>(FindObjectsInactive.Include);
        if (boss != null)
        {
            BossModel3D old = boss.GetComponent<BossModel3D>();
            if (old != null) Object.DestroyImmediate(old);
            Transform child = boss.transform.Find(ModelChildName);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }
        if (Apply())
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }
    }

    // Boss'ta model yoksa takar. Bir şey yaptıysa true döner.
    public static bool Apply()
    {
        string modelPath = ModelPath;
        if (modelPath == null) return false;
        GuardianBoss boss = Object.FindAnyObjectByType<GuardianBoss>(FindObjectsInactive.Include);
        if (boss == null || boss.GetComponent<BossModel3D>() != null) return false;

        // 1) Modeli Humanoid yap (kendi iskeletinden avatar)
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null) return false;
        if (importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            Debug.LogError("Warrok: Humanoid avatar oluşturulamadı. Warrok.fbx'in Rig ayarını kontrol et.");
            return false;
        }

        // 2) Oyuncunun animasyonlarından boss'un Animator'ü
        AnimatorController controller = BuildController();
        if (controller == null)
        {
            Debug.LogError("Warrok: Animator klasöründe kılıç kombosu animasyonu bulunamadı.");
            return false;
        }

        // 3) Modeli boss'a tak
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.name = ModelChildName;
        instance.transform.position = Vector3.zero;
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        float worldScale = b.size.y > 0.01f ? TargetHeight / b.size.y : 1f;
        float feetFromPivot = b.min.y * worldScale; // modelin pivotu ile ayak tabanı arası

        Transform bossT = boss.transform;
        float parentScale = Mathf.Max(0.0001f, bossT.lossyScale.y);
        BoxCollider2D box = boss.GetComponent<BoxCollider2D>();
        float boxBottom = box != null ? box.offset.y - box.size.y * 0.5f : -0.5f; // boss'un yerel biriminde

        instance.transform.SetParent(bossT, false);
        instance.transform.localScale = Vector3.one * (worldScale / parentScale);
        instance.transform.localPosition = new Vector3(0f, boxBottom - feetFromPivot / parentScale, 0f);
        instance.transform.localRotation = Quaternion.Euler(0f, -110f, 0f);

        Material material = GetMaterial();
        foreach (Renderer r in renderers)
        {
            r.sortingOrder = 4;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (material != null)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = material;
                r.sharedMaterials = mats;
            }
            if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }

        Animator animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = avatar;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        SpriteRenderer sr = boss.GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = false;

        var link = boss.gameObject.AddComponent<BossModel3D>();
        link.model = instance.transform;
        link.animator = animator;

        Undo.RegisterCreatedObjectUndo(instance, "Warrok");
        AssetDatabase.SaveAssets();
        Debug.Log("Warrok modeli Kabuk Muhafız boss'una uygulandı.");
        return true;
    }

    static AnimationClip LoadClip(System.Func<string, bool> match)
    {
        if (!AssetDatabase.IsValidFolder(AnimDir)) return null;
        string path = Directory.GetFiles(AnimDir, "*.fbx").Select(p => p.Replace('\\', '/'))
            .FirstOrDefault(p => match(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()));
        if (path == null) return null;
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    static AnimatorController BuildController()
    {
        AnimationClip attack = LoadClip(n => n.Contains("sword") || n.Contains("combo") || n.Contains("attack") || n.Contains("slash"));
        if (attack == null) return null;
        AnimationClip jump = LoadClip(n => n.Contains("jump") && n.Contains("up")) ?? LoadClip(n => n.Contains("jump"));
        AnimationClip death = LoadClip(n => n.Contains("death") || n.Contains("dead") || n.Contains("die"));

        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("JumpTime", AnimatorControllerParameterType.Float);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Bekleme ve kükreme: kombo klibinin donmuş kareleri (zamanı BossModel3D seçer)
        AnimatorState idle = AddState(sm, "Idle", attack, 0f);
        AddState(sm, "Roar", attack, 0f);
        AddState(sm, "Attack", attack, 1f);
        if (jump != null)
        {
            AnimatorState j = AddState(sm, "Jump", jump, 1f);
            j.timeParameterActive = true;
            j.timeParameter = "JumpTime";
        }
        if (death != null) AddState(sm, "Death", death, 1.3f);
        sm.defaultState = idle;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, float speed)
    {
        AnimatorState s = sm.AddState(name);
        s.motion = motion;
        s.speed = speed;
        return s;
    }

    // 2D ışıklı sahnede 3D model kararmasın diye ışıksız (Unlit) malzeme
    static Material GetMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        mat = new Material(shader);
        string tex = Directory.GetFiles(CharDir, "*.png").Select(p => p.Replace('\\', '/'))
            .FirstOrDefault(p => IsBossAsset(p) && p.ToLowerInvariant().Contains("diffuse"));
        Texture2D t = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null;
        if (t != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", t);
            mat.mainTexture = t;
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.95f, 1f));
        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }
}
