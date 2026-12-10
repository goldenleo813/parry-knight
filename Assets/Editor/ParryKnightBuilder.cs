using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ParryKnight.EditorTools
{
    // Builds the whole Parry Knight arena (art, attack data, scene, UI) from code.
    // Re-run it any time from the menu: Parry Knight > Rebuild Arena.
    // Attack data assets are created only if missing, so your tuning in the Inspector is kept.
    [NoAutoStaticsCleanup] // editor-only build cache, never used in Play mode
    public static class ParryKnightBuilder
    {
        const string ArtDir = "Assets/Art";
        const string DataDir = "Assets/Data";
        const string ScenePath = "Assets/Scenes/Arena.unity";
        const float Outline = 0.07f;

        static Sprite square, circle, soft, sky, ring;
        static Material spriteMat, particleMat, tmpMat;

        [MenuItem("Parry Knight/Rebuild Arena")]
        public static void BuildMenu() => Build();

        public static string Build()
        {
            EnsureArt();
            var data = EnsureAttackData();
            BuildScene(data);
            ConfigureProject();
            return "Built " + ScenePath;
        }

        // ------------------------------------------------------------------ art
        static void EnsureArt()
        {
            Directory.CreateDirectory(ArtDir);
            square = MakeSprite("Square", 8, 8, (x, y) => Color.white, FilterMode.Point);
            circle = MakeSprite("Circle", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
                return new Color(1, 1, 1, Mathf.Clamp01(64f - d));
            }, FilterMode.Bilinear);
            soft = MakeSprite("SoftCircle", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64)) / 64f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1, 1, 1, a * a);
            }, FilterMode.Bilinear);
            ring = MakeSprite("Ring", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
                float outer = Mathf.Clamp01(63f - d), inner = Mathf.Clamp01(d - 55f);
                return new Color(1, 1, 1, Mathf.Min(outer, inner));
            }, FilterMode.Bilinear);
            sky = MakeSprite("SkyGradient", 64, 64, (x, y) => Color.Lerp(Palette.SkyBottom, Palette.SkyTop, y / 63f), FilterMode.Bilinear);

            spriteMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

            particleMat = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Particles.mat");
            if (particleMat == null)
            {
                particleMat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(particleMat, ArtDir + "/Particles.mat");
            }
            particleMat.mainTexture = square.texture;

            var font = TMP_Settings.defaultFontAsset;
            tmpMat = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/TMP_Outlined.mat");
            if (tmpMat == null)
            {
                tmpMat = new Material(font.material);
                AssetDatabase.CreateAsset(tmpMat, ArtDir + "/TMP_Outlined.mat");
            }
            tmpMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            tmpMat.SetColor(ShaderUtilities.ID_OutlineColor, Palette.Shadow);
            tmpMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
            EditorUtility.SetDirty(tmpMat);
            EditorUtility.SetDirty(particleMat);
            AssetDatabase.SaveAssets();
        }

        static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> px, FilterMode filter)
        {
            string path = $"{ArtDir}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, px(x, y));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = w; // every sprite is 1x1 unit; parts are sized by scale
            imp.filterMode = filter;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ data
        class Attacks { public AttackData k1, k2, slash, lunge, slam; }

        static Attacks EnsureAttackData()
        {
            Directory.CreateDirectory(DataDir);
            return new Attacks
            {
                k1 = Attack("Knight_Slash1", a =>
                {
                    a.startup = 5; a.active = 4; a.recovery = 13; a.cancelFrom = 11;
                    a.hitboxOffset = new Vector2(0.95f, 0.95f); a.hitboxSize = new Vector2(1.3f, 1.1f);
                    a.damage = 3; a.postureDamage = 4f; a.lungeSpeed = 4f; a.hitstop = 4;
                }),
                k2 = Attack("Knight_Slash2", a =>
                {
                    a.startup = 4; a.active = 5; a.recovery = 18; a.cancelFrom = -1;
                    a.hitboxOffset = new Vector2(1.05f, 0.9f); a.hitboxSize = new Vector2(1.5f, 1.2f);
                    a.damage = 4; a.postureDamage = 6f; a.lungeSpeed = 6f; a.hitstop = 5;
                }),
                slash = Attack("Warden_Slash", a =>
                {
                    a.startup = 26; a.active = 6; a.recovery = 28;
                    a.hitboxOffset = new Vector2(1.9f, 1.3f); a.hitboxSize = new Vector2(2.6f, 2.2f);
                    a.damage = 1; a.parryable = true; a.postureOnParry = 24f; a.knockback = 7f; a.lungeSpeed = 2f;
                }),
                lunge = Attack("Warden_Lunge", a =>
                {
                    a.startup = 32; a.active = 14; a.recovery = 32;
                    a.hitboxOffset = new Vector2(1.6f, 1.2f); a.hitboxSize = new Vector2(1.6f, 1.4f);
                    a.damage = 1; a.parryable = true; a.postureOnParry = 30f; a.knockback = 9f; a.lungeSpeed = 16f;
                }),
                slam = Attack("Warden_Slam", a =>
                {
                    a.startup = 42; a.active = 4; a.recovery = 40;
                    a.hitboxOffset = new Vector2(1.2f, 0.6f); a.hitboxSize = new Vector2(2.2f, 1.2f);
                    a.damage = 1; a.parryable = false; a.postureOnParry = 0f; a.knockback = 8f;
                }),
            };
        }

        static AttackData Attack(string name, System.Action<AttackData> defaults)
        {
            string path = $"{DataDir}/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<AttackData>(path);
            if (a != null) return a; // keep the designer's tuning
            a = ScriptableObject.CreateInstance<AttackData>();
            defaults(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // ------------------------------------------------------------------ scene
        static void BuildScene(Attacks data)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera rig
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.SkyTop;
            camGo.transform.position = new Vector3(0, 3, -10);
            camGo.AddComponent<CinemachineBrain>();
            camGo.AddComponent<AudioListener>();

            var game = new GameObject("Game");
            var loop = game.AddComponent<GameLoop>();
            var combat = game.AddComponent<CombatDirector>();
            var feel = game.AddComponent<FeelDirector>();
            var audio = game.AddComponent<AudioDirector>();
            var input = game.AddComponent<PlayerInputBridge>();
            var rig = game.AddComponent<CameraRig>();
            var touch = game.AddComponent<TouchControls>();
            var impulse = game.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.18f;
            impulse.DefaultVelocity = new Vector3(0.35f, -1f, 0f);

            // World
            var world = new GameObject("World").transform;
            BuildBackground(world, camGo.transform);
            var knight = BuildKnight(world, data);
            var boss = BuildWarden(world, data, knight);

            // Cinemachine: frame both fighters, floor in the lower third.
            var group = new GameObject("Fight Framing").AddComponent<CinemachineTargetGroup>();
            group.AddMember(knight.transform, 1f, 1f);
            group.AddMember(boss.transform, 0.7f, 2f);
            var titleFocus = new GameObject("Title Focus").transform;

            var vcamGo = new GameObject("CM Arena Camera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.OrthographicSize = 6.5f;
            vcam.Lens = lens;
            vcam.Target.TrackingTarget = titleFocus;
            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.8f, 0.4f, 0f);
            composer.TargetOffset = new Vector3(0f, 2.6f, 0f);
            var comp = composer.Composition;
            comp.DeadZone.Enabled = true;
            comp.DeadZone.Size = new Vector2(0.1f, 0.1f);
            composer.Composition = comp;
            vcamGo.AddComponent<CinemachineImpulseListener>();
            vcamGo.transform.position = new Vector3(0, 3, -10);

            // Particles
            var fx = new GameObject("FX").transform;
            var sparks = MakeParticles("Sparks", fx, 0.22f, 0.45f, 5f, 11f, 0.06f, 0.14f, 1.6f, 50);
            var dust = MakeParticles("Dust", fx, 0.3f, 0.55f, 0.8f, 2.4f, 0.1f, 0.22f, -0.05f, 45);
            var motes = MakeParticles("Moon Motes", fx, 6f, 9f, 0.1f, 0.35f, 0.05f, 0.11f, -0.01f, -60);
            motes.transform.position = new Vector3(0f, 5f, 0f);
            var mm = motes.main; mm.playOnAwake = true; mm.loop = true; mm.startColor = Palette.WithAlpha(Palette.Moon, 0.35f);
            var me = motes.emission; me.rateOverTime = 5f;
            var ms = motes.shape; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(34f, 10f, 1f);

            // UI
            var ui = BuildUI(loop, knight, boss, audio, touch, feel);

            // Wiring
            combat.loop = loop; combat.knight = knight; combat.boss = boss; combat.feel = feel;
            feel.loop = loop; feel.combat = combat; feel.knight = knight; feel.boss = boss; feel.audioDirector = audio;
            feel.impulse = impulse; feel.sparks = sparks; feel.dust = dust;
            audio.loop = loop;
            input.knight = knight; input.loop = loop;
            rig.loop = loop; rig.cinemachineCamera = vcam; rig.titleFocus = titleFocus; rig.fightGroup = group.transform;
            touch.loop = loop;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ------------------------------------------------------------------ background
        static void BuildBackground(Transform parent, Transform cam)
        {
            var bg = new GameObject("Background").transform;
            bg.SetParent(parent);

            var skyLayer = Layer("Sky", bg, cam, 1f);
            Rect(skyLayer, "Sky", sky, Color.white, new Vector2(0, 3), new Vector2(70, 26), -100, false);

            var moonLayer = Layer("Moon", bg, cam, 0.92f);
            Rect(moonLayer, "Moon Glow", soft, Palette.WithAlpha(Palette.Moon, 0.25f), new Vector2(6.5f, 3.4f), new Vector2(7f, 7f), -96, false);
            Rect(moonLayer, "Moon", circle, Palette.Moon, new Vector2(6.5f, 3.4f), new Vector2(2.6f, 2.6f), -95, false);

            var far = Layer("Far Keep", bg, cam, 0.7f);
            float[] farX = { -22, -17, -12.5f, -8, -3, 1.5f, 6, 10.5f, 15, 20, 25 };
            float[] farH = { 6, 9, 5, 7.5f, 11, 6.5f, 8, 5.5f, 9.5f, 6, 7 };
            for (int i = 0; i < farX.Length; i++) Tower(far, "Tower", farX[i], -2f, 2.4f + (i % 3) * 0.6f, farH[i], Palette.KeepFar, -80);

            var near = Layer("Near Keep", bg, cam, 0.45f);
            float[] nearX = { -26, -18, -9, 0, 9.5f, 18, 27 };
            float[] nearH = { 5, 7, 4.5f, 6, 5, 7.5f, 5 };
            for (int i = 0; i < nearX.Length; i++) Tower(near, "Tower", nearX[i], -1f, 3.2f, nearH[i], Palette.KeepNear, -70);

            // Rampart floor (fixed to the world)
            var floor = new GameObject("Rampart").transform;
            floor.SetParent(parent);
            Rect(floor, "Floor", square, Palette.Floor, new Vector2(0, -3.5f), new Vector2(80, 7), -12, false);
            Rect(floor, "Floor Depth", square, Palette.WithAlpha(Palette.Shadow, 0.45f), new Vector2(0, -5f), new Vector2(80, 4), -11, false);
            Rect(floor, "Floor Lip", square, Palette.FloorEdge, new Vector2(0, -0.08f), new Vector2(80, 0.16f), -11, false);
            for (int i = -20; i <= 20; i++)
                Rect(floor, "Stone Seam", square, Palette.WithAlpha(Palette.Shadow, 0.35f), new Vector2(i * 2.2f, -0.9f), new Vector2(0.07f, 1.4f), -11, false);
            // Arena bounds: two pillars at the edges of the fight.
            Tower(floor, "Pillar L", Arena.MinX - 0.9f, 0f, 1.6f, 8f, Palette.KeepNear, -5, outline: true);
            Tower(floor, "Pillar R", Arena.MaxX + 0.9f, 0f, 1.6f, 8f, Palette.KeepNear, -5, outline: true);
        }

        static Transform Layer(string name, Transform parent, Transform cam, float factor)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent);
            var p = t.gameObject.AddComponent<ParallaxLayer>();
            p.factor = factor;
            p.cameraTransform = cam;
            return t;
        }

        static void Tower(Transform parent, string name, float x, float baseY, float w, float h, Color c, int order, bool outline = false)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent);
            t.localPosition = new Vector3(x, baseY, 0);
            Rect(t, "Body", square, c, new Vector2(0, h * 0.5f), new Vector2(w, h), order, outline);
            int merlons = Mathf.Max(2, Mathf.RoundToInt(w / 0.8f));
            float mw = w / (merlons * 2 - 1);
            for (int i = 0; i < merlons; i++)
                Rect(t, "Merlon", square, c, new Vector2(-w * 0.5f + mw * 0.5f + i * mw * 2f, h + mw * 0.5f), new Vector2(mw, mw), order, outline);
            // A single lit window: the keep is inhabited.
            if (h > 6f) Rect(t, "Window", square, Palette.WithAlpha(Palette.Accent, 0.55f), new Vector2(0, h * 0.7f), new Vector2(0.22f, 0.4f), order + 1, false);
        }

        // ------------------------------------------------------------------ characters
        static PlayerKnight BuildKnight(Transform parent, Attacks data)
        {
            var go = new GameObject("Knight");
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(-5f, 0f, 0f);
            var k = go.AddComponent<PlayerKnight>();
            k.maxHp = 5;
            k.halfWidth = 0.35f;
            k.hurtboxOffset = new Vector2(0f, 0.8f);
            k.hurtboxSize = new Vector2(0.7f, 1.6f);
            k.combo = new[] { data.k1, data.k2 };

            var view = go.AddComponent<KnightView>();
            var root = new GameObject("Visual").transform;
            root.SetParent(go.transform, false);
            var fills = new List<SpriteRenderer>();
            const int o = 30; // fills 30+, outlines 20+

            var legL = Part(root, "Leg L", Palette.KnightPrimary, new Vector2(-0.13f, 0.22f), new Vector2(0.18f, 0.45f), o, fills);
            var legR = Part(root, "Leg R", Palette.KnightPrimary, new Vector2(0.13f, 0.22f), new Vector2(0.18f, 0.45f), o, fills);
            var capePivot = new GameObject("Cape").transform;
            capePivot.SetParent(root, false);
            capePivot.localPosition = new Vector3(-0.18f, 1.15f, 0);
            Part(capePivot, "Cape Cloth", Palette.KnightCape, new Vector2(-0.08f, -0.4f), new Vector2(0.38f, 0.82f), o - 1, fills);
            var body = Part(root, "Body", Palette.KnightPrimary, new Vector2(0f, 0.82f), new Vector2(0.62f, 0.75f), o + 1, fills);
            Part(body, "Belt", Palette.KnightCape, new Vector2(0f, -0.28f), new Vector2(1.02f, 0.12f), o + 2, fills, outline: false, local: true);
            var head = Part(root, "Head", Palette.KnightPrimary, new Vector2(0f, 1.45f), new Vector2(0.48f, 0.46f), o + 1, fills);
            Part(head, "Visor", Palette.Shadow, new Vector2(0.16f, 0.02f), new Vector2(0.6f, 0.15f), o + 3, null, outline: false, local: true);
            Part(head, "Plume", Palette.KnightCape, new Vector2(-0.1f, 0.65f), new Vector2(0.25f, 0.55f), o, fills, local: true);

            var swordPivot = new GameObject("Sword").transform;
            swordPivot.SetParent(root, false);
            swordPivot.localPosition = new Vector3(0.24f, 0.95f, 0);
            Part(swordPivot, "Blade", Palette.TextLight, new Vector2(0f, 0.6f), new Vector2(0.11f, 1.05f), o + 4, fills);
            Part(swordPivot, "Hilt", Palette.KnightCape, new Vector2(0f, 0.06f), new Vector2(0.34f, 0.09f), o + 4, fills);
            var glint = Sprite(swordPivot, "Parry Glint", soft, Palette.Accent, new Vector2(0f, 0.75f), new Vector2(1.3f, 1.6f), o + 6);
            glint.enabled = false;

            view.knight = k;
            view.visualRoot = root;
            view.body = body;
            view.head = head;
            view.cape = capePivot;
            view.swordPivot = swordPivot;
            view.parryGlint = glint;
            view.fills = fills.ToArray();
            return k;
        }

        static WardenBoss BuildWarden(Transform parent, Attacks data, PlayerKnight knight)
        {
            var go = new GameObject("The Warden");
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(5f, 0f, 0f);
            var b = go.AddComponent<WardenBoss>();
            b.maxHp = 120;
            b.halfWidth = 0.9f;
            b.hurtboxOffset = new Vector2(0f, 1.45f);
            b.hurtboxSize = new Vector2(1.6f, 2.9f);
            b.target = knight;
            b.slash = data.slash; b.lunge = data.lunge; b.slam = data.slam;
            b.Facing = -1;

            var view = go.AddComponent<WardenView>();
            var root = new GameObject("Visual").transform;
            root.SetParent(go.transform, false);
            var fills = new List<SpriteRenderer>();
            const int o = 10; // fills 10+, outlines 0+

            var aura = Sprite(root, "Danger Aura", soft, Palette.Danger, new Vector2(0f, 1.6f), new Vector2(5f, 6f), o - 8);
            aura.enabled = false;
            Part(root, "Leg L", Palette.BossPrimary, new Vector2(-0.38f, 0.38f), new Vector2(0.4f, 0.76f), o, fills);
            Part(root, "Leg R", Palette.BossPrimary, new Vector2(0.38f, 0.38f), new Vector2(0.4f, 0.76f), o, fills);
            var body = Part(root, "Body", Palette.BossPrimary, new Vector2(0f, 1.5f), new Vector2(1.7f, 1.55f), o + 1, fills);
            Part(body, "Trim", Palette.BossSecondary, new Vector2(0f, -0.3f), new Vector2(1.04f, 0.12f), o + 2, fills, outline: false, local: true);
            Part(body, "Pauldron L", Palette.BossSecondary, new Vector2(-0.52f, 0.42f), new Vector2(0.38f, 0.3f), o + 3, fills, local: true);
            Part(body, "Pauldron R", Palette.BossSecondary, new Vector2(0.52f, 0.42f), new Vector2(0.38f, 0.3f), o + 3, fills, local: true);
            var head = Part(root, "Head", Palette.BossPrimary, new Vector2(0f, 2.72f), new Vector2(0.95f, 0.9f), o + 1, fills);
            Part(head, "Eye Slit", Palette.Accent, new Vector2(0.18f, 0.02f), new Vector2(0.55f, 0.1f), o + 3, null, outline: false, local: true);
            var hornL = Part(head, "Horn L", Palette.BossSecondary, new Vector2(-0.45f, 0.62f), new Vector2(0.16f, 0.55f), o, fills, local: true);
            var hornR = Part(head, "Horn R", Palette.BossSecondary, new Vector2(0.45f, 0.62f), new Vector2(0.16f, 0.55f), o, fills, local: true);
            hornL.localRotation = Quaternion.Euler(0, 0, 22f);
            hornR.localRotation = Quaternion.Euler(0, 0, -22f);

            var swordPivot = new GameObject("Greatsword").transform;
            swordPivot.SetParent(root, false);
            swordPivot.localPosition = new Vector3(0.75f, 1.7f, 0);
            Part(swordPivot, "Blade", Palette.Moon, new Vector2(0f, 1.4f), new Vector2(0.24f, 2.6f), o + 5, fills);
            Part(swordPivot, "Guard", Palette.BossSecondary, new Vector2(0f, 0.1f), new Vector2(0.7f, 0.15f), o + 5, fills);
            var glint = Sprite(swordPivot, "Gold Glint", soft, Palette.Accent, new Vector2(0f, 2.4f), new Vector2(1.6f, 1.6f), o + 7);
            glint.enabled = false;

            var stars = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                stars[i] = Part(root, "Dizzy Star", Palette.Accent, new Vector2(0f, 3.6f), new Vector2(0.2f, 0.2f), o + 8, null);
                stars[i].gameObject.SetActive(false);
            }

            var waveRoot = new GameObject("Shockwaves").transform;
            waveRoot.SetParent(parent);
            var waves = new SpriteRenderer[4];
            for (int i = 0; i < waves.Length; i++)
            {
                waves[i] = Sprite(waveRoot, "Shockwave", square, Palette.Danger, Vector2.zero, Vector2.one, 42);
                var core = Sprite(waves[i].transform, "Core", square, Palette.WithAlpha(Palette.TextLight, 0.7f), new Vector2(0f, -0.15f), new Vector2(0.5f, 0.6f), 43);
                core.transform.localPosition = new Vector3(0f, -0.1f, 0f);
                core.transform.localScale = new Vector3(0.45f, 0.6f, 1f);
                waves[i].gameObject.SetActive(false);
            }

            var timingRing = Sprite(parent, "Parry Timing Ring", ring, Palette.Accent, new Vector2(0f, 1.3f), Vector2.one, 48);
            timingRing.enabled = false;

            view.boss = b;
            view.knight = knight;
            view.timingRing = timingRing;
            view.visualRoot = root;
            view.body = body;
            view.head = head;
            view.swordPivot = swordPivot;
            view.swordGlint = glint;
            view.dangerAura = aura;
            view.dizzyStars = stars;
            view.shockwaves = waves;
            view.fills = fills.ToArray();
            return b;
        }

        // A filled rectangle with a dark outline behind it. Outlines sort 10 below fills, so every
        // outline of a character draws under every fill: one clean silhouette edge.
        static Transform Part(Transform parent, string name, Color c, Vector2 pos, Vector2 size, int order,
                              List<SpriteRenderer> fills, bool outline = true, bool local = false)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = new Vector3(size.x, size.y, 1f);
            var sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = c;
            sr.sortingOrder = order;
            sr.sharedMaterial = spriteMat;
            if (fills != null) fills.Add(sr);

            if (outline)
            {
                // Outline thickness in world units regardless of the part's (and its parents') scale.
                var world = t.lossyScale;
                var ot = new GameObject("Outline").transform;
                ot.SetParent(t, false);
                ot.localScale = new Vector3(1f + 2f * Outline / Mathf.Abs(world.x), 1f + 2f * Outline / Mathf.Abs(world.y), 1f);
                var osr = ot.gameObject.AddComponent<SpriteRenderer>();
                osr.sprite = square;
                osr.color = Palette.Shadow;
                osr.sortingOrder = order - 10;
                osr.sharedMaterial = spriteMat;
            }
            return t;
        }

        static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color c, Vector2 pos, Vector2 size, int order)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = new Vector3(size.x, size.y, 1f);
            var sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = c;
            sr.sortingOrder = order;
            sr.sharedMaterial = spriteMat;
            return sr;
        }

        static void Rect(Transform parent, string name, Sprite sprite, Color c, Vector2 pos, Vector2 size, int order, bool outline)
        {
            if (outline) Part(parent, name, c, pos, size, order, null, true);
            else Sprite(parent, name, sprite, c, pos, size, order);
        }

        static ParticleSystem MakeParticles(string name, Transform parent, float lifeMin, float lifeMax, float speedMin, float speedMax,
                                            float sizeMin, float sizeMax, float gravity, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startColor = Palette.Accent;
            var em = ps.emission; em.rateOverTime = 0f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.1f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = particleMat;
            r.sortingOrder = order;
            return ps;
        }

        // ------------------------------------------------------------------ UI
        class UiRefs { }

        static UiRefs BuildUI(GameLoop loop, PlayerKnight knight, WardenBoss boss, AudioDirector audio, TouchControls touch, FeelDirector feel)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var c = canvasGo.transform;

            var shell = canvasGo.AddComponent<ShellView>();
            var hudView = canvasGo.AddComponent<HudView>();

            // ---- HUD
            var hud = Group(c, "HUD");
            var hudSafe = Safe(hud.transform);
            var hearts = new Image[knight.maxHp];
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i] = Img(hudSafe, "Heart", Palette.KnightPrimary, new Vector2(0, 1), new Vector2(60 + i * 54, -60), new Vector2(38, 38));
                AddOutline(hearts[i].gameObject, Palette.Shadow, 4);
            }
            var timer = Text(hudSafe, "Timer", "0:00", 30, Palette.TextLight, new Vector2(0, 1), new Vector2(160, -120), new Vector2(300, 50), TextAlignmentOptions.Left);
            timer.rectTransform.pivot = new Vector2(0, 0.5f);
            timer.rectTransform.anchoredPosition = new Vector2(42, -115);

            Text(hudSafe, "Boss Name", "THE WARDEN", 34, Palette.BossSecondary, new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(800, 50), TextAlignmentOptions.Center);
            var hpBack = Img(hudSafe, "Boss HP Back", Palette.Shadow, new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(820, 30));
            AddOutline(hpBack.gameObject, Palette.FloorEdge, 3);
            var hpTrail = Img(hpBack.transform, "Trail", Palette.WithAlpha(Palette.TextLight, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(808, 20));
            Fill(hpTrail);
            var hpFill = Img(hpBack.transform, "Fill", Palette.BossPrimary, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(808, 20));
            Fill(hpFill);
            var postBack = Img(hudSafe, "Posture Back", Palette.Shadow, new Vector2(0.5f, 1), new Vector2(0, -122), new Vector2(520, 16));
            AddOutline(postBack.gameObject, Palette.FloorEdge, 3);
            var postFill = Img(postBack.transform, "Fill", Palette.Accent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(512, 10));
            Fill(postFill);
            Text(hudSafe, "Posture Label", "GUARD", 18, Palette.WithAlpha(Palette.TextLight, 0.7f), new Vector2(0.5f, 1), new Vector2(-335, -122), new Vector2(120, 30), TextAlignmentOptions.Right);
            var goal = Text(hudSafe, "Goal", "PARRY (K) AS THE <color=#FFD45A>GOLD RING</color> CLOSES TO BREAK HIS GUARD  ·  JUMP THE <color=#FF5A4E>RED</color>",
                            24, Palette.WithAlpha(Palette.TextLight, 0.85f), new Vector2(0.5f, 1), new Vector2(0, -165), new Vector2(1600, 40), TextAlignmentOptions.Center);
            var phase = Text(hudSafe, "Phase Two", "THE WARDEN GROWS FURIOUS", 22, Palette.Danger, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(900, 36), TextAlignmentOptions.Center);
            var pauseBtn = Button(hudSafe, "Pause Button", "II", new Vector2(1, 1), new Vector2(-70, -60), new Vector2(76, 76), 34);

            // ---- Callout + flash (above HUD, below menus)
            var flash = FullImg(c, "Flash", Palette.WithAlpha(Palette.Accent, 0f));
            flash.raycastTarget = false;
            var callout = Text(c, "Callout", "PERFECT", 72, Palette.Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1200, 120), TextAlignmentOptions.Center);
            callout.gameObject.SetActive(false);

            // ---- Touch controls (virtual gamepad)
            var touchRoot = new GameObject("Touch Controls", typeof(RectTransform));
            touchRoot.transform.SetParent(c, false);
            Stretch((RectTransform)touchRoot.transform);
            var touchSafe = Safe(touchRoot.transform);
            var stickBase = Img(touchSafe, "Stick Base", Palette.WithAlpha(Palette.PanelDark, 0.6f), new Vector2(0, 0), new Vector2(220, 220), new Vector2(240, 240), circle);
            var knob = Img(stickBase.transform, "Stick", Palette.WithAlpha(Palette.KnightPrimary, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110), circle);
            var stick = knob.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 80f;
            TouchButton(touchSafe, "Jump", "<Gamepad>/buttonSouth", new Vector2(-150, 140), Palette.KnightCape);
            TouchButton(touchSafe, "Attack", "<Gamepad>/buttonWest", new Vector2(-330, 120), Palette.KnightPrimary);
            TouchButton(touchSafe, "Parry", "<Gamepad>/rightShoulder", new Vector2(-240, 300), Palette.Accent);
            touchRoot.SetActive(false);

            // ---- Title
            var title = Group(c, "Title");
            FullImg(title.transform, "Scrim", Palette.WithAlpha(Palette.Shadow, 0.35f)).raycastTarget = false;
            var startBtnImg = FullImg(title.transform, "Start (tap anywhere)", new Color(1, 1, 1, 0f));
            var startBtn = startBtnImg.gameObject.AddComponent<Button>();
            startBtn.transition = Selectable.Transition.None;
            var titleSafe = Safe(title.transform);
            var name = Text(titleSafe, "Game Name", "PARRY KNIGHT", 150, Palette.Accent, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1600, 200), TextAlignmentOptions.Center);
            name.characterSpacing = 8;
            Text(titleSafe, "Subtitle", "ONE DUEL ON THE MOONLIT RAMPART", 30, Palette.WithAlpha(Palette.TextLight, 0.8f), new Vector2(0.5f, 0.6f), new Vector2(0, -115), new Vector2(1400, 50), TextAlignmentOptions.Center);
            var prompt = Text(titleSafe, "Prompt", "PRESS  J  /  SPACE   OR   CLICK  TO  BEGIN", 30, Palette.WithAlpha(Palette.TextLight, 0.7f), new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(1400, 50), TextAlignmentOptions.Center);
            Text(titleSafe, "Controls", "MOVE  A D / ARROWS     JUMP  SPACE     ATTACK  J     PARRY  K     PAUSE  ESC", 22, Palette.WithAlpha(Palette.TextLight, 0.55f), new Vector2(0.5f, 0.25f), new Vector2(0, -60), new Vector2(1600, 40), TextAlignmentOptions.Center);

            // ---- Pause
            var pause = Group(c, "Pause");
            FullImg(pause.transform, "Dim", Palette.WithAlpha(Palette.PanelDark, 0.75f));
            var pauseSafe = Safe(pause.transform);
            var panel = Img(pauseSafe, "Panel", Palette.PanelDark, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 590));
            AddOutline(panel.gameObject, Palette.FloorEdge, 4);
            Text(panel.transform, "Paused", "PAUSED", 64, Palette.Accent, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(600, 90), TextAlignmentOptions.Center);
            var resume = Button(panel.transform, "Resume", "RESUME", new Vector2(0.5f, 1), new Vector2(0, -175), new Vector2(380, 70), 32);
            var restart = Button(panel.transform, "Restart", "RESTART", new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(380, 70), 32);
            var toTitle = Button(panel.transform, "Title", "TITLE", new Vector2(0.5f, 1), new Vector2(0, -345), new Vector2(380, 70), 32);
            var music = SliderRow(panel.transform, "Music", new Vector2(0, -440));
            var sfx = SliderRow(panel.transform, "SFX", new Vector2(0, -510));

            // ---- End
            var end = Group(c, "End");
            FullImg(end.transform, "Scrim", Palette.WithAlpha(Palette.Shadow, 0.7f));
            var endSafe = Safe(end.transform);
            var banner = Text(endSafe, "Banner", "VICTORY", 160, Palette.Accent, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1600, 210), TextAlignmentOptions.Center);
            banner.characterSpacing = 10;
            var stats = Text(endSafe, "Stats", "", 28, Palette.TextLight, new Vector2(0.5f, 0.62f), new Vector2(0, -140), new Vector2(1600, 50), TextAlignmentOptions.Center);
            var endRestart = Button(endSafe, "Restart", "FIGHT AGAIN", new Vector2(0.5f, 0.3f), new Vector2(-220, 0), new Vector2(380, 76), 32);
            var endTitle = Button(endSafe, "Title", "TITLE", new Vector2(0.5f, 0.3f), new Vector2(220, 0), new Vector2(380, 76), 32);
            Text(endSafe, "Hint", "OR PRESS  J", 22, Palette.WithAlpha(Palette.TextLight, 0.55f), new Vector2(0.5f, 0.3f), new Vector2(0, -80), new Vector2(600, 40), TextAlignmentOptions.Center);

            // ---- Fade (topmost)
            var fade = FullImg(c, "Fade", Palette.WithAlpha(Palette.Shadow, 0f));
            fade.raycastTarget = false;

            // Wiring
            shell.loop = loop; shell.audioDirector = audio;
            shell.hud = hud; shell.title = title; shell.pause = pause; shell.end = end; shell.fade = fade;
            shell.titlePrompt = prompt; shell.startButton = startBtn;
            shell.pauseButton = pauseBtn; shell.resumeButton = resume; shell.pauseRestartButton = restart; shell.pauseTitleButton = toTitle;
            shell.musicSlider = music; shell.sfxSlider = sfx;
            shell.endBanner = banner; shell.endStats = stats; shell.endRestartButton = endRestart; shell.endTitleButton = endTitle;

            hudView.loop = loop; hudView.knight = knight; hudView.boss = boss;
            hudView.hearts = hearts; hudView.bossHpFill = hpFill; hudView.bossHpTrail = hpTrail; hudView.postureFill = postFill;
            hudView.timer = timer; hudView.goal = goal; hudView.phaseLabel = phase;

            touch.root = touchRoot;
            feel.flashOverlay = flash;
            feel.callout = callout;
            return new UiRefs();
        }

        static CanvasGroup Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            return go.GetComponent<CanvasGroup>();
        }

        static Transform Safe(Transform parent)
        {
            var go = new GameObject("Safe Area", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            go.AddComponent<SafeAreaFitter>();
            return go.transform;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image FullImg(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var img = go.GetComponent<Image>();
            img.sprite = square;
            img.color = c;
            return img;
        }

        static Image Img(Transform parent, string name, Color c, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite != null ? sprite : square;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static void Fill(Image img)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
        }

        static void AddOutline(GameObject go, Color c, float d)
        {
            var o = go.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(d, -d);
            var o2 = go.AddComponent<UnityEngine.UI.Outline>();
            o2.effectColor = c;
            o2.effectDistance = new Vector2(-d, d);
        }

        static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = 4;
            t.fontSharedMaterial = tmpMat;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
        {
            var img = Img(parent, name, Color.white, anchor, pos, size);
            img.raycastTarget = true;
            AddOutline(img.gameObject, Palette.FloorEdge, 3);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Palette.PanelDark;
            colors.highlightedColor = Palette.FloorEdge;
            colors.selectedColor = Palette.FloorEdge;
            colors.pressedColor = Palette.Accent;
            colors.disabledColor = Palette.WithAlpha(Palette.PanelDark, 0.5f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            Text(img.transform, "Label", label, fontSize, Palette.TextLight, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center);
            return b;
        }

        static void TouchButton(Transform parent, string label, string controlPath, Vector2 pos, Color c)
        {
            var img = Img(parent, label + " Button", Palette.WithAlpha(c, 0.75f), new Vector2(1, 0), pos, new Vector2(150, 150), circle);
            img.raycastTarget = true;
            var osb = img.gameObject.AddComponent<OnScreenButton>();
            osb.controlPath = controlPath;
            Text(img.transform, "Label", label.ToUpper(), 24, Palette.Shadow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 40), TextAlignmentOptions.Center)
                .fontSharedMaterial = TMP_Settings.defaultFontAsset.material;
        }

        static Slider SliderRow(Transform parent, string label, Vector2 pos)
        {
            Text(parent, label + " Label", label.ToUpper(), 26, Palette.TextLight, new Vector2(0.5f, 1), pos + new Vector2(-190, 0), new Vector2(160, 40), TextAlignmentOptions.Left);
            var root = new GameObject(label + " Slider", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.anchoredPosition = pos + new Vector2(70, 0);
            rt.sizeDelta = new Vector2(320, 30);

            var bg = Img(root.transform, "Background", Palette.Shadow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 14));
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            var fa = (RectTransform)fillArea.transform;
            fa.anchorMin = new Vector2(0, 0.5f); fa.anchorMax = new Vector2(1, 0.5f);
            fa.sizeDelta = new Vector2(0, 14);
            var fill = Img(fillArea.transform, "Fill", Palette.Accent, new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 14));
            var fillRt = fill.rectTransform;
            fillRt.anchorMin = new Vector2(0, 0); fillRt.anchorMax = new Vector2(0, 1); fillRt.sizeDelta = Vector2.zero;

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            var ha = (RectTransform)handleArea.transform;
            ha.anchorMin = Vector2.zero; ha.anchorMax = Vector2.one; ha.offsetMin = new Vector2(14, 0); ha.offsetMax = new Vector2(-14, 0);
            var handle = Img(handleArea.transform, "Handle", Palette.TextLight, new Vector2(0, 0.5f), Vector2.zero, new Vector2(28, 36));
            handle.raycastTarget = true;
            AddOutline(handle.gameObject, Palette.Shadow, 3);
            var hrt = handle.rectTransform;
            hrt.anchorMin = new Vector2(0, 0); hrt.anchorMax = new Vector2(0, 1); hrt.sizeDelta = new Vector2(28, 0);

            var s = root.AddComponent<Slider>();
            s.fillRect = fillRt;
            s.handleRect = hrt;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.8f;
            var colors = s.colors;
            colors.normalColor = Palette.TextLight; colors.highlightedColor = Palette.Accent; colors.pressedColor = Palette.Accent; colors.selectedColor = Palette.Accent;
            s.colors = colors;
            bg.raycastTarget = true;
            return s;
        }

        // ------------------------------------------------------------------ project
        static void ConfigureProject()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Parry Knight";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            AssetDatabase.SaveAssets();
        }
    }
}
