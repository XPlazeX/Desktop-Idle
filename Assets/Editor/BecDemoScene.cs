using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates an isolated, fully wired example without replacing the user's scene or assets.</summary>
public static class BecDemoScene
{
    [MenuItem("Tools/BEC/Create Demo Scene")]
    public static void CreateDemoScene()
    {
        SoulData soul = AssetDatabase.LoadAssetAtPath<SoulData>("Assets/Content/Souls/Worm SoulData.asset");
        StatsProfile profile = AssetDatabase.LoadAssetAtPath<StatsProfile>("Assets/Content/StatsProfile v1.asset");
        if (soul == null || profile == null)
        {
            throw new InvalidOperationException("BEC demo requires Worm SoulData.asset and StatsProfile v1.asset in Assets/Content.");
        }

        if (!AssetDatabase.IsValidFolder("Assets/BEC"))
        {
            AssetDatabase.CreateFolder("Assets", "BEC");
        }

        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/BEC/BecDemo.unity");
        Scene previousActiveScene = SceneManager.GetActiveScene();
        NewSceneMode mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
        Scene demo = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
        try
        {
            SceneManager.SetActiveScene(demo);
            BuildDemo(soul, profile);
            if (!EditorSceneManager.SaveScene(demo, path))
            {
                throw new InvalidOperationException("Could not save BEC demo scene: " + path);
            }
        }
        finally
        {
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }

            EditorSceneManager.CloseScene(demo, true);
        }

        SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        Selection.activeObject = sceneAsset;
        EditorGUIUtility.PingObject(sceneAsset);
        Debug.Log("BEC demo saved to " + path + ". Open that scene by itself and press Play. Hold LMB or Space, then release to collide.");
    }

    private static void BuildDemo(SoulData soul, StatsProfile profile)
    {
        GameObject root = new GameObject("BEC Demo");
        Upgrades upgrades = root.AddComponent<Upgrades>();
        upgrades.Configure(profile);
        EctoplasmWallet wallet = root.AddComponent<EctoplasmWallet>();
        CollisionProcessor collision = root.AddComponent<CollisionProcessor>();
        collision.Configure(upgrades, wallet);

        SoulReactor reactor = CreateChild("Reactor", root.transform, new Vector3(-5f, 0f, 0f)).AddComponent<SoulReactor>();
        reactor.Configure(soul, soul);
        root.AddComponent<SoulCreationAnimationEvents>().Configure(reactor);
        EtherPreaccelerator preaccelerator = CreateChild("Preaccelerator", root.transform, new Vector3(-1f, 0f, 0f)).AddComponent<EtherPreaccelerator>();
        preaccelerator.Configure(upgrades, reactor);
        BigEtherCollider collider = CreateChild("Big Ether Collider", root.transform, new Vector3(4f, 0f, 0f)).AddComponent<BigEtherCollider>();
        collider.Configure(upgrades, preaccelerator, collision);

        SoulSelection selection = root.AddComponent<SoulSelection>();
        selection.Configure(reactor, soul, soul);
        InputManager input = root.AddComponent<InputManager>();
        input.Configure(collider);

        Color preColor = new Color(0.25f, 0.7f, 0.85f, 0.8f);
        RingOrbit preRing = preaccelerator.gameObject.AddComponent<RingOrbit>();
        preRing.Configure(1.15f, preColor);
        Transform upperExit = Marker("Preaccelerator Upper Exit", preaccelerator.transform, new Vector3(0f, 1.15f, 0f));
        Transform lowerExit = Marker("Preaccelerator Lower Exit", preaccelerator.transform, new Vector3(0f, -1.15f, 0f));
        PreacceleratorVisual preVisual = preaccelerator.gameObject.AddComponent<PreacceleratorVisual>();
        preVisual.Configure(preaccelerator, preRing, upperExit, lowerExit);

        RingOrbit colliderRing = collider.gameObject.AddComponent<RingOrbit>();
        colliderRing.Configure(2f, new Color(0.45f, 0.4f, 0.95f, 0.8f));
        Transform upperBecPoint = Marker("BEC Upper Point", collider.transform, new Vector3(0f, 2f, 0f));
        Transform lowerBecPoint = Marker("BEC Lower Point", collider.transform, new Vector3(0f, -2f, 0f));
        BigEtherColliderVisual colliderVisual = collider.gameObject.AddComponent<BigEtherColliderVisual>();
        colliderVisual.Configure(collider, colliderRing, upperBecPoint, lowerBecPoint);

        Transform clockwiseTrap = Marker("Clockwise Trap", reactor.transform, new Vector3(0f, 0.65f, 0f));
        Transform counterClockwiseTrap = Marker("Counterclockwise Trap", reactor.transform, new Vector3(0f, -0.65f, 0f));
        clockwiseTrap.gameObject.AddComponent<SoulTrap>();
        counterClockwiseTrap.gameObject.AddComponent<SoulTrap>();
        Transform clockwiseExit = Marker("Clockwise Entry", preaccelerator.transform, new Vector3(-1.15f, 0f, 0f));
        Transform counterClockwiseExit = Marker("Counterclockwise Entry", preaccelerator.transform, new Vector3(1.15f, 0f, 0f));
        reactor.gameObject.AddComponent<SoulReactorVisual>().Configure(reactor,
            clockwiseTrap, counterClockwiseTrap, clockwiseExit, counterClockwiseExit, preVisual);
        collider.gameObject.AddComponent<CollisionVisual>().Configure(collision, upperBecPoint, colliderVisual);

        GameObject cameraObject = CreateChild("BEC Camera", root.transform, new Vector3(0f, 0f, -10f));
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 4.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.018f, 0.025f, 0.055f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;

        root.AddComponent<BecDemoHud>().Configure(reactor, preaccelerator, collider, wallet, camera);
    }

    private static GameObject CreateChild(string name, Transform parent, Vector3 localPosition)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPosition;
        return child;
    }

    private static Transform Marker(string name, Transform parent, Vector3 localPosition)
    {
        return CreateChild(name, parent, localPosition).transform;
    }
}
