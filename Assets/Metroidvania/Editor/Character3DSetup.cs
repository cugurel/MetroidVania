using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü:  Metroidvania > 4 - 3D Karakteri Uygula
// Characters klasöründeki 3D modeli (Mixamo) oyuncuya takar ve
// Animator klasöründeki animasyonlarla bir Animator Controller kurar.
//
// Animator klasöründeki FBX'ler adlarına göre tanınır:
//   "idle"                          → bekleme (döngü)
//   "run", "walk"                   → koşma (döngü)
//   "jump", "fall"                  → zıplama
//   "sword", "attack", "slash", "combo" → saldırı
//   "death", "dead", "die"          → ölüm (adında "fall" geçse bile)
// Bekleme/koşma/zıplama yoksa saldırının ilk karesindeki duruş kullanılır.
public static class Character3DSetup
{
    const string Root = "Assets/Metroidvania";
    const string CharDir = Root + "/Characters";
    const string AnimDir = Root + "/Animator";
    const string ControllerPath = AnimDir + "/PlayerAnimator.controller";
    const string MaterialPath = CharDir + "/CharacterUnlit.mat";
    const string ModelChildName = "Model3D";
    const float DeathSpeed = 1.3f;
    public const string JumpTimeParam = "JumpTime"; // zıplama karesini PlayerModel3D dikey hıza göre seçer      // ölüm animasyonunun oynatma hızı (2.6 sn → 2 sn)
    const float TargetHeight = 1.6f;   // modelin oyundaki boyu (birim)
    const float FeetOffset = -0.725f;  // kapsül collider'ın alt noktası

    [MenuItem("Metroidvania/4 - 3D Karakteri Uygula")]
    public static void ApplyMenu()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("3D Karakter", "Açık sahnede 'Player' bulunamadı. Önce HKDraft sahnesini açın.", "Tamam");
            return;
        }

        if (!Apply(player, true)) return;

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // verbose = false ise karakter dosyası yoksa sessizce çıkar (sahne kurulumunda kullanılır)
    public static bool Apply(GameObject player, bool verbose)
    {
        string modelPath = FindFile(CharDir, ".fbx", null);
        if (modelPath == null)
        {
            if (verbose) Debug.LogError("3D Karakter: " + CharDir + " içinde .fbx model bulunamadı.");
            return false;
        }

        EditorUtility.DisplayProgressBar("3D Karakter", "Model içe aktarılıyor (Humanoid)...", 0.1f);
        try
        {
            // 1) Modeli Humanoid yap
            var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (modelImporter == null) return false;
            if (modelImporter.animationType != ModelImporterAnimationType.Human ||
                modelImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                modelImporter.animationType = ModelImporterAnimationType.Human;
                modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImporter.SaveAndReimport();
            }
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman)
                Debug.LogWarning("3D Karakter: Model için Humanoid avatar oluşturulamadı. Modelin içe aktarma ayarlarında Rig sekmesini kontrol et.");

            // 2) Animasyonları hazırla
            AnimationClip idle = null, run = null, jump = null, attack = null, death = null;
            string[] animFiles = AssetDatabase.IsValidFolder(AnimDir)
                ? Directory.GetFiles(AnimDir, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray()
                : new string[0];

            string jumpPath = FindJumpPath(animFiles);
            for (int i = 0; i < animFiles.Length; i++)
            {
                string path = animFiles[i];
                if (IsJumpPath(path) && path != jumpPath) continue; // birden çok zıplama klibi varsa yalnızca seçileni kullan
                string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                EditorUtility.DisplayProgressBar("3D Karakter", "Animasyon: " + n, 0.3f + 0.5f * i / Mathf.Max(1, animFiles.Length));

                bool isDeath = IsDeathName(n);
                bool isIdle = n.Contains("idle");
                bool isRun = n.Contains("run") || n.Contains("walk");
                bool isJump = path == jumpPath;
                bool isAttack = n.Contains("sword") || n.Contains("attack") || n.Contains("slash") || n.Contains("combo");

                AnimationClip clip = PrepareClip(path, isIdle || isRun, avatar, !isJump);
                if (clip == null) continue;

                if (isDeath && death == null) death = clip;
                else if (isIdle && idle == null) idle = clip;
                else if (isRun && run == null) run = clip;
                else if (isJump && jump == null) jump = clip;
                else if (isAttack && attack == null) attack = clip;
            }

            if (attack == null)
                Debug.LogWarning("3D Karakter: Animator klasöründe saldırı animasyonu bulunamadı (adında sword/attack/slash/combo geçmeli).");

            // 3) Animator Controller
            EditorUtility.DisplayProgressBar("3D Karakter", "Animator Controller kuruluyor...", 0.85f);
            AnimatorController controller = BuildController(idle, run, jump, attack, death);

            // 4) Malzeme
            Material material = GetMaterial();

            // 5) Modeli oyuncuya tak
            Transform old = player.transform.Find(ModelChildName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            instance.name = ModelChildName;
            instance.transform.SetParent(player.transform, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                float scale = b.size.y > 0.01f ? TargetHeight / b.size.y : 1f;
                instance.transform.localScale = Vector3.one * scale;
            }
            instance.transform.localPosition = new Vector3(0f, FeetOffset, 0f);
            instance.transform.localRotation = Quaternion.Euler(0f, 110f, 0f);

            foreach (Renderer r in renderers)
            {
                r.sortingOrder = 5;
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
            if (avatar != null) animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // 6) Eski 2D sprite'ı gizle, 3D modeli bağla
            SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;

            PlayerModel3D link = player.GetComponent<PlayerModel3D>();
            if (link == null) link = player.AddComponent<PlayerModel3D>();
            link.model = instance.transform;
            link.animator = animator;

            AssetDatabase.SaveAssets();
            Debug.Log("3D karakter uygulandı! Saldırı: J. " +
                      (idle == null ? "İpucu: Animator klasörüne Mixamo'dan Idle / Running / Jump animasyonları eklersen karakter daha canlı görünür." : ""));
            return true;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // Animasyon FBX'ini Humanoid yapar, kök hareketini yerinde tutar ve klibi döndürür
    // bakeHeight = false: klipteki yukarı-aşağı gövde hareketi atılır (zıplamayı fizik yapar)
    static AnimationClip PrepareClip(string path, bool loop, Avatar sourceAvatar, bool bakeHeight = true)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return null;

        importer.animationType = ModelImporterAnimationType.Human;
        if (sourceAvatar != null && sourceAvatar.isHuman)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
        }
        else
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        importer.SaveAndReimport();

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return null;

        foreach (ModelImporterClipAnimation c in clips)
        {
            // Mixamo klipleri "mixamo.com" adıyla gelir; oyun içinde tanınsın diye dosya adını ver
            if (clips.Length == 1) c.name = Path.GetFileNameWithoutExtension(path);
            c.loopTime = loop;
            // Karakter animasyon sırasında yerinden kaymasın (Bake Into Pose)
            c.lockRootRotation = true;
            c.lockRootHeightY = bakeHeight;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    static AnimatorController BuildController(AnimationClip idle, AnimationClip run, AnimationClip jump, AnimationClip attack, AnimationClip death)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Bekleme animasyonu yoksa: saldırının ilk karesi donmuş duruş olarak kullanılır
        Motion pose = idle != null ? (Motion)idle : attack;
        float poseSpeed = idle != null ? 1f : 0f;

        AnimatorState idleState = AddState(sm, "Idle", pose, poseSpeed);
        AddState(sm, "Run", run != null ? run : pose, run != null ? 1f : poseSpeed);
        AnimatorState jumpState = AddState(sm, "Jump", jump != null ? jump : pose, jump != null ? 1f : poseSpeed);
        if (jump != null) UseJumpTime(controller, jumpState);
        AddState(sm, "Attack", attack != null ? attack : pose, 1f); // hızı PlayerModel3D ayarlar
        if (death != null) AddState(sm, "Death", death, DeathSpeed);
        sm.defaultState = idleState;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static bool IsDeathName(string lowerName)
    {
        return lowerName.Contains("death") || lowerName.Contains("dead") || lowerName.Contains("die");
    }

    // Kurulmuş karakterin Animator'ünde ölüm durumu yoksa, Animator klasöründeki ölüm animasyonunu ekler.
    // Karakteri baştan kurmaz (SceneAutoUpgrade çağırır). Bir şey eklediyse true döner.
    public static bool EnsureDeathState()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null || !AssetDatabase.IsValidFolder(AnimDir)) return false;
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        if (sm.states.Any(s => s.state.name == "Death")) return false;

        string deathPath = Directory.GetFiles(AnimDir, "*.fbx").Select(p => p.Replace('\\', '/'))
            .FirstOrDefault(p => IsDeathName(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()));
        string modelPath = FindFile(CharDir, ".fbx", null);
        if (deathPath == null || modelPath == null) return false;

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        AnimationClip clip = PrepareClip(deathPath, false, avatar);
        if (clip == null) return false;

        AddState(sm, "Death", clip, DeathSpeed);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("3D Karakter: Ölüm animasyonu eklendi (" + Path.GetFileName(deathPath) + ").");
        return true;
    }

    static bool IsJumpPath(string path)
    {
        string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        return !IsDeathName(n) && (n.Contains("jump") || n.Contains("fall"));
    }

    // Birden çok zıplama klibi varsa yukarı zıplamayı (ör. JumpingUp) tercih eder
    static string FindJumpPath(string[] files)
    {
        string[] jumps = files.Where(IsJumpPath).ToArray();
        return jumps.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains("up"))
               ?? jumps.FirstOrDefault(p => !Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains("down"))
               ?? jumps.FirstOrDefault();
    }

    // Zıplama durumu klibi kendi hızında oynatmaz; JumpTime parametresi hangi karenin görüneceğini seçer
    static void UseJumpTime(AnimatorController controller, AnimatorState state)
    {
        if (!controller.parameters.Any(p => p.name == JumpTimeParam))
            controller.AddParameter(JumpTimeParam, AnimatorControllerParameterType.Float);
        state.timeParameterActive = true;
        state.timeParameter = JumpTimeParam;
        state.speed = 1f;
    }

    // Animator klasöründe zıplama animasyonu (ör. JumpingDown) varsa Jump durumuna bağlar.
    // Karakteri baştan kurmaz (SceneAutoUpgrade çağırır). Bir şey değiştirdiyse true döner.
    public static bool EnsureJumpState()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null || !AssetDatabase.IsValidFolder(AnimDir)) return false;
        AnimatorState state = controller.layers[0].stateMachine.states
            .Select(s => s.state).FirstOrDefault(s => s.name == "Jump");
        if (state == null) return false;

        string jumpPath = FindJumpPath(Directory.GetFiles(AnimDir, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray());
        if (jumpPath == null) return false;
        var current = state.motion as AnimationClip;
        if (current != null && AssetDatabase.GetAssetPath(current) == jumpPath && state.timeParameterActive) return false;

        string modelPath = FindFile(CharDir, ".fbx", null);
        if (modelPath == null) return false;
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        AnimationClip clip = PrepareClip(jumpPath, false, avatar, false);
        if (clip == null) return false;

        state.motion = clip;
        UseJumpTime(controller, state);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("3D Karakter: Zıplama animasyonu eklendi (" + Path.GetFileName(jumpPath) + ").");
        return true;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, float speed)
    {
        AnimatorState state = sm.AddState(name);
        state.motion = motion;
        state.speed = speed;
        return state;
    }

    // 2D sahnede düzgün görünmesi için dokulu, ışıktan etkilenmeyen malzeme
    static Material GetMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        mat = new Material(shader);
        string texPath = FindFile(CharDir, ".png", "diffuse") ?? FindFile(CharDir, ".png", "albedo") ?? FindFile(CharDir, ".png", "basecolor");
        Texture2D tex = texPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
        }
        // Geceye uyması için hafif mavi ton
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.85f, 0.88f, 1f, 1f));

        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }

    static string FindFile(string dir, string extension, string nameContains)
    {
        if (!AssetDatabase.IsValidFolder(dir)) return null;
        foreach (string file in Directory.GetFiles(dir))
        {
            string f = file.Replace('\\', '/');
            if (!f.EndsWith(extension, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (BossModelSetup.IsBossAsset(f)) continue; // boss modeli (Warrok) ve dokuları oyuncuya karışmasın
            if (nameContains != null &&
                Path.GetFileName(f).IndexOf(nameContains, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            return f;
        }
        return null;
    }
}
